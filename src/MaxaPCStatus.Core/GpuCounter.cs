using System.Globalization;
using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

/// <summary>Натоварване и памет на една видеокарта, както ги дават броячите на Windows.</summary>
public sealed record GpuUse(double Load, IReadOnlyDictionary<int, double> Processes, long? Memory = null);

/// <summary>Натоварване на видеокартите от броячите на Windows. Карта с драйвер отпреди WDDM 2.0 я няма в тях.</summary>
public sealed unsafe class GpuCounter : IDisposable
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? src, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter, uint fmt, ref uint size, out uint count, byte* items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);

    nint _query;
    readonly nint _load, _memory;

    public GpuCounter()
    {
        if (PdhOpenQueryW(null, 0, out _query) != 0) { _query = 0; return; }
        if (PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _load) != 0) _load = 0;
        if (PdhAddEnglishCounterW(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", 0, out _memory) != 0) _memory = 0;
        PdhCollectQueryData(_query);
    }

    /// <summary>По номера на картата (LUID). Карта, която я няма тук, не може да се измери по този начин.</summary>
    public Dictionary<long, GpuUse> Read()
    {
        if (_query == 0 || PdhCollectQueryData(_query) != 0) return [];
        var memory = Items(_memory).GroupBy(x => Luid(x.Name)).Where(g => g.Key is not null).ToDictionary(g => g.Key!.Value, g => (long)g.Sum(x => x.Value));
        return ByCard(Items(_load)).ToDictionary(p => p.Key, p => memory.TryGetValue(p.Key, out long m) ? p.Value with { Memory = m } : p.Value);
    }

    static List<(string Name, double Value)> Items(nint counter)
    {
        var items = new List<(string, double)>();
        uint size = 0;
        if (counter == 0 || PdhGetFormattedCounterArrayW(counter, 0x200, ref size, out _, null) != 0x800007D2 || size == 0) return items;
        var buf = new byte[size];
        fixed (byte* p = buf)
        {
            if (PdhGetFormattedCounterArrayW(counter, 0x200, ref size, out uint n, p) != 0) return items;
            for (uint i = 0; i < n; i++)
            {
                byte* it = p + i * 24; // указател към името, състояние, стойност
                if (*(uint*)(it + 8) <= 1) items.Add((new string(*(char**)it), *(double*)(it + 16)));
            }
        }
        return items;
    }

    public static Dictionary<long, GpuUse> ByCard(IEnumerable<(string Name, double Value)> items) =>
        items.GroupBy(x => Luid(x.Name)).Where(g => g.Key is not null).ToDictionary(g => g.Key!.Value, g => new GpuUse(Busiest(g) ?? 0, ByProcess(g)));

    /// <summary>„…luid_0x00000000_0x0000BB59_phys_0…“ → номерът на картата.</summary>
    public static long? Luid(string name)
    {
        int i = name.IndexOf("luid_0x", StringComparison.Ordinal);
        if (i < 0) return null;
        var p = name[(i + 5)..].Split('_');
        return p.Length >= 2 && Hex(p[0]) is { } hi && Hex(p[1]) is { } lo ? hi << 32 | lo : null;
        static long? Hex(string s) => s.StartsWith("0x", StringComparison.Ordinal) && uint.TryParse(s.AsSpan(2), NumberStyles.HexNumber, null, out uint v) ? v : null;
    }

    /// <summary>Като Task Manager: за всеки процес – най-заетият от него двигател. Името е „pid_1234_luid_…_phys_0_eng_3_engtype_3D“.</summary>
    public static Dictionary<int, double> ByProcess(IEnumerable<(string Name, double Value)> items)
    {
        var r = new Dictionary<int, double>();
        foreach (var g in items.GroupBy(x => x.Name))
            if (g.Key.StartsWith("pid_", StringComparison.Ordinal) && g.Key.IndexOf('_', 4) is > 4 and var end && int.TryParse(g.Key.AsSpan(4, end - 4), out int pid) && g.Sum(x => x.Value) is > 0 and var v)
                r[pid] = Math.Min(100, Math.Max(r.GetValueOrDefault(pid), v));
        return r;
    }

    /// <summary>Като Task Manager: сборът на процесите за всеки двигател, после най-заетият двигател.</summary>
    public static double? Busiest(IEnumerable<(string Name, double Value)> items)
    {
        var groups = items.GroupBy(x => x.Name.IndexOf("luid", StringComparison.Ordinal) is >= 0 and var i ? x.Name[i..] : x.Name)
            .Select(g => g.Sum(x => x.Value)).ToList();
        return groups.Count == 0 ? null : Math.Clamp(groups.Max(), 0, 100);
    }

    public void Dispose()
    {
        if (_query != 0) PdhCloseQuery(_query);
        _query = 0;
    }
}
