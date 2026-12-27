using System.Management;
using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

/// <summary>Истинските данни, които Windows дава без драйвер и без администраторски права.</summary>
public sealed class Sensors : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, Ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateFileW(string name, uint access, uint share, nint sec, uint disp, uint flags, nint tmpl);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern int QueryDosDeviceW(string name, [Out] char[] target, int len);
    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(nint h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int ret, nint ov);

    [DllImport("iphlpapi.dll")] static extern int GetBestInterface(uint dest, out int index);
    [DllImport("iphlpapi.dll")] static extern int GetIfEntry2([In, Out] byte[] row);

    /// <summary>Програмата пази тук кои огледала е виждала; null – не ги помни.</summary>
    readonly string? _mirrorFile;
    readonly int _diskEveryMs;
    readonly Lazy<GpuCounter> _gpu = new(() => new());
    /// <summary>Видеокартата по процеси, от последното Read.</summary>
    public IReadOnlyDictionary<int, double> GpuByProcess { get; private set; } = new Dictionary<int, double>();
    readonly GpuList _cards = new();
    readonly Lazy<PipeLink<List<GpuTraceCard>>> _trace = new(() => new(HardwareReading.GpuPipeName));
    readonly HardwareLink _hw = new();
    readonly Dictionary<string, bool> _virtual = [];
    (long Idle, long Total) _cpu;
    (long Bytes, long Ticks, int Index) _net;
    int _hotSeconds, _hotTempSeconds;
    volatile DiskInfo? _disks;
    sealed record DiskInfo(IReadOnlyList<PhysicalDisk> Disks, IReadOnlyList<string> Split, IReadOnlyList<string> Unused, Dictionary<string, IReadOnlyList<int>> DisksOf, IReadOnlyList<RaidState> Raids, IReadOnlyList<string> Lost);
    volatile IReadOnlyList<DiskTemp> _temps = [];
    readonly Dictionary<int, int?> _limits = [];
    long _tempsAt;
    int _tempsBusy;
    long _disksAt = -1;
    int _disksBusy;

    public Sensors(string? mirrorFile = null, int diskEveryMs = 300_000) => (_mirrorFile, _diskEveryMs) = (mirrorFile, diskEveryMs);

    /// <summary>Прочетени ли са вече дисковете: първия път отнема няколко секунди.</summary>
    public bool DisksReady => _disks is not null;

    /// <summary>Само това, от което може да излезе предупреждение. За следене, докато прозорецът е затворен.</summary>
    public Readings ReadHealth()
    {
        RefreshDisks();
        RefreshTemps();
        var hw = _hw.Latest;
        return WithDisks(new Readings { Drives = Drives(), NetDrives = NetDisks.Shared.Latest(600), Nas = NetDisks.Shared.Nas, CpuTemp = hw?.CpuTemp, CpuTempSustained = HotTemp(hw), GpuTemp = hw?.GpuTemp, Fans = hw?.Fans ?? [], Service = hw?.Service, ServiceDriver = hw?.Driver ?? false }, hw);
    }

    /// <summary>Средно натоварване от предишното питане насам и заета памет, в проценти.</summary>
    public (double? Cpu, double? Memory) ReadLoad()
    {
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        return (Cpu().Item1, GlobalMemoryStatusEx(ref m) && m.TotalPhys > 0 ? 100.0 * (m.TotalPhys - m.AvailPhys) / m.TotalPhys : null);
    }

    bool HotTemp(HardwareReading? hw) => (_hotTempSeconds = hw?.CpuTemp >= Evaluator.CpuTempCritical ? _hotTempSeconds + 1 : 0) >= 15;

    Readings WithDisks(Readings r, HardwareReading? hw) => WithTemps(r with { DiskLives = [.. _temps.Select(t => t.Life).OfType<DiskLife>(), .. (hw?.Lives ?? []).Where(l => _temps.All(t => t.Number != l.Number))] }, hw);

    Readings WithTemps(Readings r, HardwareReading? hw) => _disks is not { } i ? r with { DiskTemps = DiskTemperature.Merge(_temps, hw?.Disks ?? [], []) }
        : r with { Disks = i.Disks, SplitMirrors = i.Split, UnusedDisks = i.Unused, Raids = i.Raids, LostMirrors = i.Lost, DiskTemps = DiskTemperature.Merge(_temps, hw?.Disks ?? [], i.Disks) };

    public Readings Read()
    {
        var (cpu, sustained) = Cpu();
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        bool memOk = GlobalMemoryStatusEx(ref m);
        var (bps, link, on) = Net();
        RefreshDisks();
        RefreshTemps();
        var hw = _hw.Latest;
        var cards = Cards(hw);
        return WithDisks(new Readings
        {
            Cpu = cpu, CpuSustained = sustained, Threads = Environment.ProcessorCount,
            MemTotal = memOk ? (long)m.TotalPhys : 0, MemUsed = memOk ? (long)(m.TotalPhys - m.AvailPhys) : 0,
            Gpu = GpuCards.Load(cards), Gpus = cards, Drives = Drives(), NetDrives = NetDisks.Shared.Latest(60), Nas = NetDisks.Shared.Nas,
            CpuTemp = hw?.CpuTemp, CpuTempSustained = HotTemp(hw), GpuTemp = hw?.GpuTemp, Fans = hw?.Fans ?? [], Service = hw?.Service, ServiceDriver = hw?.Driver ?? false,
            NetBitsPerSecond = bps, NetLinkBits = link, NetConnected = on,
        }, hw);
    }

    /// <summary>Броячите на Windows, а за картите, които ги няма в тях – услугата.</summary>
    List<GpuCard> Cards(HardwareReading? hw)
    {
        var list = _cards.Latest;
        var windows = _gpu.Value.Read();
        var trace = hw?.Service >= 3 && list.Any(a => a.Vendor != 0x1414 && !windows.ContainsKey(a.Luid))
            ? _trace.Value.Latest?.ToDictionary(c => c.Luid, c => new GpuUse(c.Load, c.Processes)) : null;
        var cards = GpuCards.Build(list, windows, trace, hw, a => list.Count > 1 && GpuList.Asleep(a.Pnp));
        GpuByProcess = GpuCards.ByProcess(cards);
        return cards;
    }

    (double?, bool) Cpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return (null, false);
        long total = kernel + user; // kernel включва idle
        var old = _cpu;
        _cpu = (idle, total);
        if (old.Total == 0 || total <= old.Total) return (0, false);
        double v = Math.Clamp(100.0 * (1 - (idle - old.Idle) / (double)(total - old.Total)), 0, 100);
        _hotSeconds = v >= Evaluator.HotPercent ? _hotSeconds + 1 : 0;
        return (v, _hotSeconds >= 3);
    }

    /// <summary>Чете само интерфейса към интернет. Изброяването на всички интерфейси тук струваше 440 мс процесорно време.</summary>
    (double?, double, bool?) Net()
    {
        // Само пита таблицата с маршрути; не изпраща нищо по мрежата.
        if (GetBestInterface(0x08080808, out int index) != 0) return (null, 0, false);
        var row = new byte[1352]; // MIB_IF_ROW2
        BitConverter.TryWriteBytes(row.AsSpan(8), index);
        if (GetIfEntry2(row) != 0) return (null, 0, null);
        if (BitConverter.ToInt32(row, 1156) != 1) return (null, 0, false);
        long bytes = BitConverter.ToInt64(row, 1208) + BitConverter.ToInt64(row, 1280), now = Environment.TickCount64;
        double link = BitConverter.ToInt64(row, 1200);
        var old = _net;
        _net = (bytes, now, index);
        double bps = old.Index == index && now > old.Ticks && bytes >= old.Bytes ? (bytes - old.Bytes) * 8000.0 / (now - old.Ticks) : 0;
        return (bps, link, true);
    }

    List<DriveState> Drives()
    {
        var list = new List<DriveState>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                string name = d.Name.TrimEnd('\\');
                if (!_virtual.TryGetValue(name, out bool v)) _virtual[name] = v = IsVirtual(name);
                list.Add(new(name, d.VolumeLabel, d.TotalSize, d.AvailableFreeSpace, v, _disks?.DisksOf.GetValueOrDefault(name), v ? VirtualKind(d.VolumeLabel, Target(name)) : ""));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return list;
    }

    static readonly string[] Clouds = ["google drive", "googledrive", "onedrive", "dropbox", "icloud", "pcloud", "mega", "proton drive", "nextcloud", "owncloud", "yandex", "box", "koofr", "icedrive", "internxt", "jottacloud", "rclone", "cloud"];

    /// <summary>Windows не казва кой диск е облак. Познава се по името, което му дава самата програма; иначе е просто виртуален.</summary>
    public static string VirtualKind(string label, string target) =>
        target.StartsWith(@"\??\", StringComparison.Ordinal) ? "link"
        : Clouds.Any(c => c.Length > 4 ? label.Contains(c, StringComparison.OrdinalIgnoreCase) : label.Split(' ', '-', '_').Contains(c, StringComparer.OrdinalIgnoreCase)) ? "cloud" : "virtual";

    /// <summary>Криптирани контейнери, .vhd и облачни дискове не са истински дискове и не вдигат тревога.</summary>
    static bool IsVirtual(string drive)
    {
        nint h = CreateFileW(@"\\.\" + drive, 0, 3, 0, 3, 0, 0);
        if (h == -1) return true;
        try
        {
            var o = new byte[1024];
            if (!DeviceIoControl(h, 0x2D1400, new byte[12], 12, o, o.Length, out int n, 0) || n < 32) return !IsWindowsVolume(Target(drive));
            return BitConverter.ToInt32(o, 28) is 14 or 15;
        }
        finally { CloseHandle(h); }
    }

    /// <summary>Динамичните дискове (огледала на Windows и том, останал от огледало) не отговарят на въпроса за вида си, но са истински.</summary>
    public static bool IsWindowsVolume(string target) =>
        target.StartsWith(@"\Device\HarddiskVolume", StringComparison.OrdinalIgnoreCase) || target.StartsWith(@"\Device\HarddiskDmVolumes\", StringComparison.OrdinalIgnoreCase);

    static string Target(string drive)
    {
        var t = new char[1024];
        int n = QueryDosDeviceW(drive, t, t.Length);
        return n > 0 ? new string(t, 0, n).Split('\0')[0] : "";
    }

    /// <summary>Здравето на дисковете се чете бавно, затова е на заден план и веднъж на пет минути.</summary>
    void RefreshDisks()
    {
        long now = Environment.TickCount64;
        if (_disksAt >= 0 && now - _disksAt < _diskEveryMs || Interlocked.Exchange(ref _disksBusy, 1) == 1) return;
        _disksAt = now;
        Task.Run(() =>
        {
            try
            {
                var d = ReadDisks();
                var v = DiskLayout.Read();
                var split = DiskLayout.SplitMirrors(v, d);
                var before = Mirrors.Load(_mirrorFile);
                var (lost, known) = Mirrors.Compare(before, v, DateTime.UtcNow);
                if (!known.SequenceEqual(before)) Mirrors.Save(_mirrorFile, known);
                _disks = new(d, split, DiskLayout.Unused(v, d), (v ?? []).Where(x => x.Letter != null).GroupBy(x => x.Letter!).ToDictionary(g => g.Key, g => g.First().Disks),
                    [.. Mirrors.Healthy(v, d), .. Mirrors.Spaces()], [.. lost.Except(split)]);
            }
            catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException) { _disks = null; }
            finally { Volatile.Write(ref _disksBusy, 0); }
        });
    }

    /// <summary>Температурата се чете на заден план веднъж на 10 секунди.</summary>
    void RefreshTemps()
    {
        long now = Environment.TickCount64;
        if (_disks?.Disks is not { } disks || _tempsAt > 0 && now - _tempsAt < 10_000 || Interlocked.Exchange(ref _tempsBusy, 1) == 1) return;
        _tempsAt = now;
        Task.Run(() =>
        {
            try
            {
                var list = new List<DiskTemp>();
                foreach (var d in disks.Where(d => d.Nvme && d.Number >= 0))
                {
                    if (!_limits.TryGetValue(d.Number, out var limit)) _limits[d.Number] = limit = DiskTemperature.ReadLimit(d.Number);
                    if (DiskTemperature.Read(d.Number, d.Name, limit) is { } t) list.Add(t);
                }
                _temps = list;
            }
            finally { Volatile.Write(ref _tempsBusy, 0); }
        });
    }

    public static List<PhysicalDisk> ReadDisks()
    {
        using var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT DeviceId, FriendlyName, HealthStatus, Size, MediaType, BusType, CannotPoolReason FROM MSFT_PhysicalDisk");
        using var res = s.Get();
        var list = new List<PhysicalDisk>();
        foreach (ManagementBaseObject o in res)
            using (o)
            {
                int bus = Convert.ToInt32(o["BusType"]);
                if (bus is 14 or 15) continue;
                string kind = Convert.ToInt32(o["MediaType"]) switch { 3 => "HDD", 4 => "SSD", _ => "" };
                list.Add(new((o["FriendlyName"] as string ?? "").Trim(), Convert.ToInt32(o["HealthStatus"] ?? 5), Convert.ToInt64(o["Size"] ?? 0L), kind,
                    int.TryParse(o["DeviceId"] as string, out int n) ? n : -1,
                    bus is not (0 or 4 or 7 or 9 or 12 or 13), // без неизвестни, FireWire, USB, iSCSI и карти памет
                    o["CannotPoolReason"] is ushort[] why && why.Contains((ushort)2), bus == 17)); // 2 – вече е в общ масив
            }
        return list;
    }

    public void Dispose() { if (_gpu.IsValueCreated) _gpu.Value.Dispose(); if (_trace.IsValueCreated) _trace.Value.Dispose(); _cards.Dispose(); _hw.Dispose(); }
}
