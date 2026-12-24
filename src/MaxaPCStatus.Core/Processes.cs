using System.Buffers;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

public readonly record struct RawProcess(int Pid, int Parent, string Image, long Created, long CpuTime, long PrivateWs, long Io, int Priority = 8);

/// <summary>Чете всички процеси с едно извикване към Windows, без администраторски права. Само чете; спирането е в ProcessControl.</summary>
public sealed unsafe class ProcessSampler
{
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int cls, void* buf, int len, out int needed);
    [DllImport("kernel32.dll", SetLastError = true)] static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint h, uint flags, char* buf, ref int size);

    // Без тях Windows спира или остава без защита.
    static readonly HashSet<string> Guarded = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Secure System", "Memory Compression", "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe",
        "services.exe", "lsass.exe", "lsaiso.exe", "svchost.exe", "dwm.exe", "fontdrvhost.exe", "sihost.exe", "ntoskrnl.exe",
        "MsMpEng.exe", "NisSrv.exe", "SecurityHealthService.exe", "MpDefenderCoreService.exe",
        "cmdagent.exe", "cavwp.exe", "cis.exe", "cistray.exe", "audiodg.exe", "conhost.exe",
        "explorer.exe", "ShellHost.exe", "LogonUI.exe", "TrustedInstaller.exe", "TiWorker.exe", "MaxaPCStatus.Service.exe",
        // Виртуалните машини: спиране е като изваден кабел на друг компютър.
        "vmms.exe", "vmcompute.exe", "vmwp.exe", "vmmem", "vmmemWSL", "vmmemWSA",
        "VBoxHeadless.exe", "VirtualBoxVM.exe", "VBoxSVC.exe", "vmware-vmx.exe",
    };

    readonly Dictionary<(int, long), (string Title, long Cpu, long Io)> _seen = [];
    long _stamp;
    int _bufSize = 1 << 20;
    volatile Dictionary<int, (long Created, string Name, bool Protected)> _last = [];

    public static bool IsProtected(string exe) => Guarded.Contains(exe);

    /// <summary>Процесите, които потребителят е посочил, ако още са със същото име като на екрана. null – има защитен.</summary>
    public List<ProcessKey>? Pick(string name, IEnumerable<int> pids)
    {
        var last = _last;
        var list = new List<ProcessKey>();
        foreach (int pid in pids.Distinct())
        {
            if (!last.TryGetValue(pid, out var p) || p.Name != name) continue;
            if (p.Protected) return null;
            list.Add(new(pid, p.Created));
        }
        return list;
    }

    public List<RawProcess> Read()
    {
        while (true)
        {
            var arr = ArrayPool<byte>.Shared.Rent(_bufSize);
            try
            {
                fixed (byte* b = arr)
                {
                    int st = NtQuerySystemInformation(5, b, arr.Length, out int need);
                    if (st == unchecked((int)0xC0000004)) { _bufSize = Math.Max(need, _bufSize) + (1 << 18); continue; }
                    if (st != 0) return [];
                    var list = new List<RawProcess>(256);
                    for (byte* p = b; ; p += *(uint*)p)
                    {
                        int len = *(ushort*)(p + 56) / 2;
                        char* name = *(char**)(p + 64);
                        int pid = (int)*(long*)(p + 80);
                        if (pid != 0)
                            list.Add(new(pid, (int)*(long*)(p + 88), name == null ? "System" : new string(name, 0, len),
                                *(long*)(p + 32), *(long*)(p + 40) + *(long*)(p + 48), *(long*)(p + 8), *(long*)(p + 232) + *(long*)(p + 240), *(int*)(p + 72)));
                        if (*(uint*)p == 0) break;
                    }
                    return list;
                }
            }
            finally { ArrayPool<byte>.Shared.Return(arr); }
        }
    }

    /// <summary>По един ред за всеки процес, с натоварване от предишното извикване насам.</summary>
    public List<ProcessRow> Sample()
    {
        long now = Stopwatch.GetTimestamp();
        double sec = _stamp == 0 ? 0 : (now - _stamp) / (double)Stopwatch.Frequency;
        _stamp = now;
        var rows = new List<ProcessRow>();
        var alive = new HashSet<(int, long)>();
        var all = Read();
        var own = OwnTree(all, Environment.ProcessId);
        var last = new Dictionary<int, (long, string, bool)>();
        foreach (var p in all)
        {
            var key = (p.Pid, p.Created);
            alive.Add(key);
            bool known = _seen.TryGetValue(key, out var old);
            string title = known ? old.Title : Describe(p.Pid, p.Image);
            double cpu = known && sec > 0 ? Math.Max(0, (p.CpuTime - old.Cpu) / 1e7 / sec / Environment.ProcessorCount * 100) : 0;
            double io = known && sec > 0 ? Math.Max(0, (p.Io - old.Io) / sec) : 0;
            _seen[key] = (title, p.CpuTime, p.Io);
            bool mine = own.ContainsKey(p.Pid);
            var row = new ProcessRow(mine ? "MaxaPCStatus" : title, p.Image, p.Pid, 1, Math.Min(100, cpu), p.PrivateWs, io, mine || p.Pid <= 4 || IsProtected(p.Image), Slow: p.Priority is > 0 and < 8);
            rows.Add(row);
            last[p.Pid] = (p.Created, row.Name, row.Protected);
        }
        foreach (var k in _seen.Keys.Where(k => !alive.Contains(k)).ToList()) _seen.Remove(k);
        _last = last;
        return rows;
    }

    /// <summary>Общото време на процесора и паметта на един процес и всички негови наследници.</summary>
    public (long Cpu, long Memory, int Count) Tree(int root)
    {
        var all = Read();
        var ids = OwnTree(all, root);
        var mine = all.Where(p => ids.ContainsKey(p.Pid)).ToList();
        return (mine.Sum(p => p.CpuTime), mine.Sum(p => p.PrivateWs), mine.Count);
    }

    /// <summary>Браузърната част върви в отделни процеси; те се броят към нас.</summary>
    static Dictionary<int, long> OwnTree(List<RawProcess> all, int root)
    {
        var ids = new Dictionary<int, long>();
        foreach (var p in all) if (p.Pid == root) ids[root] = p.Created;
        for (bool more = true; more;)
        {
            more = false;
            foreach (var p in all)
                if (!ids.ContainsKey(p.Pid) && ids.TryGetValue(p.Parent, out var born) && p.Created >= born) { ids[p.Pid] = p.Created; more = true; }
        }
        return ids;
    }

    static string Describe(int pid, string image)
    {
        string fallback = image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? image[..^4] : image;
        nint h = OpenProcess(0x1000, false, pid);
        if (h == 0) return fallback;
        try
        {
            char* buf = stackalloc char[1024];
            int n = 1024;
            if (!QueryFullProcessImageNameW(h, 0, buf, ref n)) return fallback;
            var d = FileVersionInfo.GetVersionInfo(new string(buf, 0, n)).FileDescription?.Trim();
            return string.IsNullOrEmpty(d) || d.Length > 60 ? fallback : d;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return fallback; }
        finally { CloseHandle(h); }
    }
}
