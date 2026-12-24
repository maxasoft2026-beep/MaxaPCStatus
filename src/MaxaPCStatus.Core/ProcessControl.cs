using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

public enum StopAction { Gentle, Force, Slow, Normal }

/// <summary>Какво стана. Числата са и изход на помощния процес с администраторски права.</summary>
public enum StopResult { Done = 100, StillOpen, Background, NoWindow, NeedsAdmin, Denied, Guarded, Gone, Failed }

/// <summary>Процес, разпознат и по времето на пускане: номерът сам може вече да е на друга програма.</summary>
public readonly record struct ProcessKey(int Pid, long Created);

/// <summary>
/// Спиране на програма – само по изрично нареждане на потребителя. Първо се проверяват всички процеси от групата и чак тогава се пипа;
/// ако един е защитен, не се спира нито един.
/// </summary>
public static unsafe class ProcessControl
{
    const uint Query = 0x1000, Terminate = 1, SetInfo = 0x200, Sync = 0x100000;
    [DllImport("kernel32.dll", SetLastError = true)] static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint h, uint flags, char* buf, ref int size);
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(nint h, out long created, out long exit, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool IsProcessCritical(nint h, out bool critical);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool TerminateProcess(nint h, uint code);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetPriorityClass(nint h, uint cls);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint h, uint ms);
    [DllImport("user32.dll")] static extern bool EnumWindows(delegate* unmanaged<nint, nint, int> f, nint p);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint w);
    [DllImport("user32.dll")] static extern nint GetWindow(nint w, uint cmd);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint w, out int pid);
    [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessageW(nint w, uint msg, nint a, nint b);

    public static StopResult Run(StopAction action, IReadOnlyCollection<ProcessKey> list, int waitMs = 5000)
    {
        uint need = Query | Sync | action switch { StopAction.Force => Terminate, StopAction.Gentle => 0u, _ => SetInfo };
        var open = new Dictionary<int, nint>();
        try
        {
            bool denied = false;
            foreach (var p in list)
            {
                if (p.Pid <= 4 || p.Pid == Environment.ProcessId) return StopResult.Guarded;
                nint h = OpenProcess(need, false, p.Pid);
                if (h == 0 && Marshal.GetLastWin32Error() == 87) continue; // вече го няма
                if (h == 0)
                {
                    denied = true;
                    h = OpenProcess(Query, false, p.Pid);
                    if (h == 0) continue;
                }
                open[p.Pid] = h;
                if (!GetProcessTimes(h, out long born, out _, out _, out _) || born != p.Created || Ended(h)) { open.Remove(p.Pid); CloseHandle(h); continue; }
                if (IsGuarded(h)) return StopResult.Guarded;
            }
            if (denied) return StopResult.NeedsAdmin;
            if (open.Count == 0) return StopResult.Gone;
            return action switch
            {
                StopAction.Gentle => Close(open, waitMs),
                StopAction.Force => Kill(open, waitMs),
                _ => open.Values.All(h => SetPriorityClass(h, action == StopAction.Slow ? 0x4000u : 0x20u) || Ended(h)) ? StopResult.Done : StopResult.Failed,
            };
        }
        finally { foreach (var h in open.Values) CloseHandle(h); }
    }

    static bool Ended(nint h) => WaitForSingleObject(h, 0) == 0;

    static bool IsGuarded(nint h)
    {
        if (IsProcessCritical(h, out bool critical) && critical) return true;
        char* buf = stackalloc char[1024];
        int n = 1024;
        // Без име не се знае какво е; тогава не се пипа.
        return !QueryFullProcessImageNameW(h, 0, buf, ref n) ? !Ended(h) : ProcessSampler.IsProtected(Path.GetFileName(new string(buf, 0, n)));
    }

    static StopResult Close(Dictionary<int, nint> open, int waitMs)
    {
        var windows = Windows(open.Keys);
        if (windows.Count == 0) return StopResult.NoWindow;
        foreach (var w in windows)
            if (!PostMessageW(w, 0x10, 0, 0) && Marshal.GetLastWin32Error() == 5) return StopResult.NeedsAdmin;
        for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < waitMs; Thread.Sleep(100))
            if (open.Values.All(Ended)) return StopResult.Done;
        return Windows(open.Keys).Count > 0 ? StopResult.StillOpen : StopResult.Background;
    }

    static StopResult Kill(Dictionary<int, nint> open, int waitMs)
    {
        foreach (var h in open.Values) if (!Ended(h)) TerminateProcess(h, 1);
        for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < waitMs; Thread.Sleep(50))
            if (open.Values.All(Ended)) return StopResult.Done;
        return StopResult.Failed;
    }

    [ThreadStatic] static List<nint>? _found;
    // Без малките прозорчета на друг видим прозорец. Някои програми имат скрит главен прозорец – тогава се брои видимият.
    [UnmanagedCallersOnly] static int Collect(nint w, nint _)
    {
        if (IsWindowVisible(w) && (GetWindow(w, 4) is var owner && (owner == 0 || !IsWindowVisible(owner)))) _found!.Add(w);
        return 1;
    }

    static List<nint> Windows(ICollection<int> pids)
    {
        _found = [];
        EnumWindows(&Collect, 0);
        return _found.Where(w => { GetWindowThreadProcessId(w, out int pid); return pids.Contains(pid); }).ToList();
    }

}

/// <summary>Спиране с администраторски права: същата програма, пусната за миг само за това.</summary>
public static class ProcessHelper
{
    public static string Arguments(StopAction action, IEnumerable<ProcessKey> list) =>
        $"--spri {action} {string.Join(',', list.Select(p => $"{p.Pid}:{p.Created}"))}";

    public static StopResult RunElevatedPart(string action, string list)
    {
        if (!Enum.TryParse<StopAction>(action, out var a) || !Enum.IsDefined(a)) return StopResult.Failed;
        var keys = new List<ProcessKey>();
        foreach (var s in list.Split(','))
        {
            if (s.Split(':') is not [var p, var c] || !int.TryParse(p, out int pid) || !long.TryParse(c, out long created)) return StopResult.Failed;
            keys.Add(new(pid, created));
        }
        var r = ProcessControl.Run(a, keys);
        return r == StopResult.NeedsAdmin ? StopResult.Failed : r;
    }

    public static async Task<StopResult> AskAdminAsync(StopAction action, IReadOnlyCollection<ProcessKey> list)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, Arguments(action, list)) { UseShellExecute = true, Verb = "runas" });
            if (p is null) return StopResult.Failed;
            await p.WaitForExitAsync();
            return Enum.IsDefined((StopResult)p.ExitCode) ? (StopResult)p.ExitCode : StopResult.Failed;
        }
        catch (Win32Exception e) { return e.NativeErrorCode == 1223 ? StopResult.Denied : StopResult.Failed; }
    }
}
