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

    public GpuCounter()
    {
        _ok = PdhOpenQueryW(null, 0, out _query) == 0
            && PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", 0, out _counter) == 0;
        if (_ok) PdhCollectQueryData(_query);
    }

    public double? Read()
    {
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
        return _alive ? v : null;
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
