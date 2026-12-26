using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

/// <summary>Натоварване на видеокартата от броячите на Windows. Стари драйвери (преди WDDM 2.0) ги нямат – тогава е null.</summary>
public sealed unsafe class GpuCounter : IDisposable
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? src, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter, uint fmt, ref uint size, out uint count, byte* items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);

    nint _query, _counter;
    bool _ok, _alive;

    /// <summary>Процент за всеки процес от последното четене. Празно, когато видеокартата не може да се провери.</summary>
    public IReadOnlyDictionary<int, double> Processes { get; private set; } = new Dictionary<int, double>();

    public GpuCounter()
    {
        _ok = PdhOpenQueryW(null, 0, out _query) == 0
            && PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _counter) == 0;
        if (_ok) PdhCollectQueryData(_query);
    }

    public double? Read()
    {
        Processes = new Dictionary<int, double>();
        if (!_ok || PdhCollectQueryData(_query) != 0) return null;
        uint size = 0;
        if (PdhGetFormattedCounterArrayW(_counter, 0x200, ref size, out _, null) != 0x800007D2 || size == 0) return null;
        var buf = new byte[size];
        var items = new List<(string, double)>();
        fixed (byte* p = buf)
        {
            if (PdhGetFormattedCounterArrayW(_counter, 0x200, ref size, out uint n, p) != 0) return null;
            for (uint i = 0; i < n; i++)
            {
                byte* it = p + i * 24; // указател към името, състояние, стойност
                if (*(uint*)(it + 8) <= 1) items.Add((new string(*(char**)it), *(double*)(it + 16)));
            }
        }
        var v = Busiest(items);
        // Някои стари драйвери имат брояча, но той винаги е нула. Докато не видим движение, не знаем нищо.
        if (v > 0) _alive = true;
        if (!_alive) return null;
        Processes = ByProcess(items);
        return v;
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
        _query = 0; _ok = false;
    }
}
