using System.Management;
using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

public sealed record GpuProgram(string Name, double Load, string Exe = "");

/// <summary>Една видеокарта. Load е null, когато не може да се измери; Advice казва какво да се направи тогава.</summary>
public sealed record GpuCard(string Id, string Name, string Vendor, bool Integrated, double? Load, double? Temp, long? MemUsed, long MemTotal, bool Asleep, string? DriverDate, string? Advice)
{
    public IReadOnlyList<GpuProgram> Programs { get; init; } = [];
    [System.Text.Json.Serialization.JsonIgnore] public IReadOnlyDictionary<int, double> Pids { get; init; } = new Dictionary<int, double>();
}

/// <summary>Картата, както Windows я описва. Luid е номерът ѝ до следващия рестарт.</summary>
public sealed record GpuAdapter(long Luid, string Name, uint Vendor, uint Device, long Memory, string? Pnp = null, DateTime? Driver = null)
{
    public bool Integrated => Vendor == 0x8086 && Memory < 1L << 30 || Memory < 600L << 20;
}

public static class GpuCards
{
    /// <summary>Intel графика до 2012 г. (Ivy Bridge и по-стари): за нея няма драйвер, който дава натоварването на Windows.</summary>
    public static bool TooOld(uint vendor, uint device) => vendor == 0x8086 && (device >> 8) is 0x00 or 0x01 or 0x0F or 0x25 or 0x27 or 0x29 or 0x2A or 0x2E or 0x81 or 0xA0;

    public static string? Advice(GpuAdapter a, bool measured, bool asleep, int? service) =>
        measured || asleep ? null
        : a.Vendor == 0x1414 ? "basic"
        : service is null or < 3 ? "service"
        : TooOld(a.Vendor, a.Device) ? "old"
        : a.Driver < new DateTime(2015, 8, 1) ? "update" : "check";

    public static List<GpuCard> Build(IEnumerable<GpuAdapter> adapters, IReadOnlyDictionary<long, GpuUse> windows, IReadOnlyDictionary<long, GpuUse>? trace, HardwareReading? hw, Func<GpuAdapter, bool> asleep)
    {
        var temps = (hw?.Gpus ?? []).ToList();
        var list = new List<GpuCard>();
        foreach (var a in adapters)
        {
            var use = windows.GetValueOrDefault(a.Luid) ?? trace?.GetValueOrDefault(a.Luid);
            bool sleeps = use is not { Load: > 0 } && asleep(a);
            int t = temps.FindIndex(t => t.Name.Contains(a.Name, StringComparison.OrdinalIgnoreCase) || a.Name.Contains(t.Name, StringComparison.OrdinalIgnoreCase));
            double? temp = t < 0 ? null : temps[t].Celsius;
            if (t >= 0) temps.RemoveAt(t); // две еднакви карти: всяка със своята
            list.Add(new(a.Luid.ToString("X"), a.Name, a.Vendor switch { 0x8086 => "intel", 0x10DE => "nvidia", 0x1002 or 0x1022 => "amd", _ => "" }, a.Integrated,
                sleeps ? 0 : use?.Load, temp, use?.Memory, a.Memory, sleeps, a.Driver?.ToString("yyyy-MM-dd"), Advice(a, use is not null, sleeps, hw?.Service)) { Pids = use?.Processes ?? new Dictionary<int, double>() });
        }
        return list;
    }

    /// <summary>Най-натоварената карта. Ако някоя не може да се измери, общото число не се знае.</summary>
    public static double? Load(IReadOnlyList<GpuCard> cards) => cards.Count == 0 || cards.Any(c => c.Load is null) ? null : cards.Max(c => c.Load);

    /// <summary>За всеки процес – картата, която ползва най-много.</summary>
    public static Dictionary<int, double> ByProcess(IReadOnlyList<GpuCard> cards) =>
        cards.SelectMany(c => c.Pids).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Max(p => p.Value));

    /// <summary>Програмите на всяка карта с имената им, първите осем.</summary>
    public static Readings WithPrograms(Readings r, IReadOnlyList<ProcessRow> rows)
    {
        if (r.Gpus.All(c => c.Pids.Count == 0)) return r;
        var names = rows.GroupBy(p => p.Pid).ToDictionary(g => g.Key, g => (g.First().Name, g.First().Exe));
        return r with
        {
            Gpus = [.. r.Gpus.Select(c => c with
            {
                Programs = [.. c.Pids.Where(p => names.ContainsKey(p.Key)).GroupBy(p => names[p.Key]).Select(g => new GpuProgram(g.Key.Name, Math.Min(100, g.Sum(p => p.Value)), g.Key.Exe)).Where(p => p.Load >= .05).OrderByDescending(p => p.Load).Take(8)],
            })],
        };
    }
}

/// <summary>Кои видеокарти има. Изброява ги само при старта и когато Windows каже, че са се променили, за да не буди спящата.</summary>
public sealed unsafe class GpuList : IDisposable
{
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(Guid* iid, nint* factory);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint node, PropKey* key, out uint type, byte* data, ref uint size, uint flags);
    struct PropKey { public Guid Set; public uint Id; }

    nint _factory;
    volatile IReadOnlyList<GpuAdapter> _list = [];
    int _busy;
    bool _read;

    static nint Slot(nint o, int i) => (*(nint**)o)[i];
    static void Release(nint o) => ((delegate* unmanaged<nint, uint>)Slot(o, 2))(o);

    public IReadOnlyList<GpuAdapter> Latest
    {
        get
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return _list;
            if (_read && _factory != 0 && ((delegate* unmanaged<nint, int>)Slot(_factory, 13))(_factory) != 0) { Volatile.Write(ref _busy, 0); return _list; }
            _read = true;
            Task.Run(() =>
            {
                try { var d = Adapters(); _list = d; _list = WithDrivers(d); }
                catch (Exception e) when (e is ManagementException or COMException or UnauthorizedAccessException or DllNotFoundException) { }
                finally { if (_factory != 0) Volatile.Write(ref _busy, 0); } // без DXGI втори опит няма смисъл
            });
            return _list;
        }
    }

    List<GpuAdapter> Adapters()
    {
        var list = new List<GpuAdapter>();
        if (_factory != 0) Release(_factory);
        _factory = 0;
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        nint f;
        if (CreateDXGIFactory1(&iid, &f) != 0) return list;
        _factory = f;
        byte* d = stackalloc byte[312]; // DXGI_ADAPTER_DESC1
        for (uint i = 0; i < 16; i++)
        {
            nint a;
            if (((delegate* unmanaged<nint, uint, nint*, int>)Slot(f, 12))(f, i, &a) != 0) break;
            if (((delegate* unmanaged<nint, byte*, int>)Slot(a, 10))(a, d) == 0 && (*(uint*)(d + 304) & 2) == 0 && *(uint*)(d + 256) != 0x1414)
            {
                var g = new GpuAdapter(*(long*)(d + 296), new string((char*)d).Trim(), *(uint*)(d + 256), *(uint*)(d + 260), *(long*)(d + 272));
                if (list.All(x => x.Luid != g.Luid)) list.Add(g);
            }
            Release(a);
        }
        return list;
    }

    /// <summary>Датата на драйвера и името на устройството. Ако няма друга карта, остава тази с базовия драйвер на Windows.</summary>
    static List<GpuAdapter> WithDrivers(List<GpuAdapter> list)
    {
        using var q = new ManagementObjectSearcher("SELECT Name, PNPDeviceID, DriverDate FROM Win32_VideoController");
        using var all = q.Get();
        var left = new List<(string Name, string Pnp, DateTime? Date)>();
        foreach (ManagementBaseObject o in all)
            using (o)
                if (o["PNPDeviceID"] is string pnp && pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                    left.Add((o["Name"] as string ?? "", pnp, o["DriverDate"] is string s ? ManagementDateTimeConverter.ToDateTime(s) : null));
        var r = new List<GpuAdapter>();
        foreach (var a in list)
        {
            int i = left.FindIndex(x => x.Pnp.Contains($"VEN_{a.Vendor:X4}&DEV_{a.Device:X4}", StringComparison.OrdinalIgnoreCase));
            r.Add(i < 0 ? a : a with { Pnp = left[i].Pnp, Driver = left[i].Date });
            if (i >= 0) left.RemoveAt(i);
        }
        if (r.Count == 0) r.AddRange(left.Select((x, i) => new GpuAdapter(-1 - i, x.Name, 0x1414, 0, 0, x.Pnp, x.Date)));
        return r;
    }

    /// <summary>Пита Windows дали захранването ѝ е спряно (D3). Не пипа самата карта.</summary>
    public static bool Asleep(string? pnp)
    {
        if (pnp is null || CM_Locate_DevNodeW(out uint node, pnp, 0) != 0) return false;
        var key = new PropKey { Set = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 32 }; // DEVPKEY_Device_PowerData
        byte* d = stackalloc byte[64];
        uint size = 64;
        return CM_Get_DevNode_PropertyW(node, &key, out _, d, ref size, 0) == 0 && size >= 8 && *(int*)(d + 4) == 4;
    }

    public void Dispose() { if (Interlocked.Exchange(ref _busy, 1) == 0 && _factory != 0) { Release(_factory); _factory = 0; } }
}
