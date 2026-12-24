namespace MaxaPCStatus.Core;

/// <summary>Превръща измерванията в елементи за екрана и списък с проблеми.</summary>
public static class Evaluator
{
    public const double HotPercent = 90;
    public const double FullPercent = 97;
    public const double CpuTempCritical = 95;

    public static Snapshot Build(Readings r, IReadOnlyList<ProcessRow> processes, string? scenario = null)
    {
        var problems = FindProblems(r);
        var broken = problems.Where(p => !p.Notice).Select(p => p.Ring).ToHashSet();
        var unknown = new List<string>();
        if (r.Gpu is null) unknown.Add("gpu");
        bool someDiskTemp = r.Disks is null || r.Disks.Any(d => d.Internal && r.DiskTemps.All(t => t.Number != d.Number));
        if (r.CpuTemp is null) unknown.Add(someDiskTemp ? "temps" : "cpuTemp");
        else if (someDiskTemp) unknown.Add("diskTemps");
        if (r.CpuFanStopped is null && r.Fans.Count == 0) unknown.Add("fans");
        if (r.RaidFailedDisks is null && r.SplitMirrors.Count == 0) unknown.Add("raid");
        if (r.Disks is null || r.Disks.Any(d => d.Health is < 0 or > 2)) unknown.Add("diskHealth");

        Ring Make(string id, double? value, bool hot, Msg sub, bool known = true, Msg? badge = null) =>
            new(id, value,
                broken.Contains(id) ? RingState.Broken : !known ? RingState.Unknown : hot ? RingState.Hot : RingState.Ok,
                known || broken.Contains(id) ? sub : new Msg("cannotCheck"), badge);

        double? mem = r.MemTotal > 0 ? 100.0 * r.MemUsed / r.MemTotal : null;
        var worst = r.Drives.Where(d => !d.Virtual).OrderByDescending(d => d.UsedPercent).FirstOrDefault();
        int? hottest = r.DiskTemps.Max(t => (int?)t.Celsius);
        double? net = r.NetBitsPerSecond is { } b && r.NetLinkBits > 0 ? Math.Min(100, 100 * b / r.NetLinkBits) : null;

        Msg? BadgeOf(string ring) => problems.FirstOrDefault(p => p.Ring == ring && !p.Notice) is { } p ? new Msg(p.Key + ".badge", p.Args) : null;

        var rings = new List<Ring>
        {
            Make("cpu", r.Cpu, r.CpuSustained,
                r.CpuTemp is { } t ? new Msg("sub.temp", A(("t", Math.Round(t)))) : new Msg("sub.threads", A(("n", r.Threads))),
                r.Cpu is not null, BadgeOf("cpu")),
            Make("mem", mem, mem >= HotPercent, new Msg("sub.mem", A(("used", r.MemUsed), ("total", r.MemTotal))), mem is not null),
            Make("gpu", r.Gpu, r.Gpu >= 97, r.GpuTemp is { } gt ? new Msg("sub.temp", A(("t", Math.Round(gt)))) : new Msg("sub.gpu"), r.Gpu is not null),
            Make("disk", worst?.UsedPercent, worst?.UsedPercent >= HotPercent,
                hottest is { } dt && worst is not null ? new Msg("sub.diskTemp", A(("d", worst.Name), ("t", dt))) : new Msg("sub.disk", A(("d", worst?.Name ?? ""), ("p", Math.Round(worst?.UsedPercent ?? 0)))), worst is not null, BadgeOf("disk")),
            Make("raid", null, false, new Msg("sub.raid"), r.RaidFailedDisks is not null, BadgeOf("raid")),
            Make("net", r.NetConnected == false ? 0 : net, false,
                r.NetConnected == false ? new Msg("sub.offline") : new Msg("sub.net", A(("bps", r.NetBitsPerSecond ?? 0))),
                r.NetConnected == false || net is not null),
        };
        return new Snapshot(rings, problems, unknown, processes, r, scenario);
    }

    public static List<Problem> FindProblems(Readings r)
    {
        var list = new List<Problem>();
        if (r.RaidFailedDisks > 0) list.Add(new("raid", 95, "p.raid", A(("n", r.RaidFailedDisks.Value))));
        if (r.CpuFanStopped == true) list.Add(new("cpu", 90, "p.fan"));
        if (r.CpuTemp >= CpuTempCritical && r.CpuTempSustained) list.Add(new("cpu", 85, "p.temp", A(("t", Math.Round(r.CpuTemp.Value)))));
        foreach (var d in r.Disks ?? [])
        {
            if (d.Health == 2) list.Add(new("disk", 100, "p.diskBad", A(("name", d.Name))));
            else if (d.Health == 1) list.Add(new("disk", 80, "p.diskWarn", A(("name", d.Name))));
        }
        foreach (var t in r.DiskTemps.Where(t => t.Hot)) list.Add(new("disk", 82, "p.diskTemp", A(("name", t.Name), ("t", t.Celsius))));
        foreach (var d in r.SplitMirrors) list.Add(new("raid", 75, "p.raidSplit", A(("d", d))));
        foreach (var d in r.UnusedDisks) list.Add(new("disk", 30, "p.diskUnused", A(("name", d)), Notice: true));
        foreach (var d in r.Drives.Where(d => !d.Virtual && d.Total > 0 && d.UsedPercent >= FullPercent))
            list.Add(new("disk", 60, "p.diskFull", A(("d", d.Name), ("free", d.Free))));
        return [.. list.OrderByDescending(p => p.Severity)];
    }

    static Dictionary<string, object> A(params (string, object)[] p) => p.ToDictionary(x => x.Item1, x => x.Item2);
}

/// <summary>Изкуствени проблеми. Променят само измерванията – минават през същата оценка като истинските.</summary>
public static class TestScenarios
{
    public static readonly string[] All = ["raid", "split", "unused", "diskBad", "fan", "temp", "diskTemp", "diskFull", "many", "load"];

    public static Readings Apply(Readings r, string? id) => id switch
    {
        "raid" => r with { RaidFailedDisks = 1 },
        "split" => r with { SplitMirrors = ["E:"] },
        "unused" => r with { UnusedDisks = ["TEST HDD 2TB"] },
        "diskBad" => r with { Disks = [new("TEST SSD 1TB", 2, 1_000_000_000_000, "SSD")] },
        "fan" => r with { CpuFanStopped = true, CpuTemp = 88 },
        "temp" => r with { CpuTemp = 99, CpuTempSustained = true, CpuFanStopped = false, Cpu = 97, CpuSustained = true },
        "diskTemp" => r with { DiskTemps = [new(0, "TEST SSD 1TB", 86, [86, 97], 81, true)] },
        "diskFull" => r with { Drives = [new("E:", "TEST", 1_000_000_000_000, 9_000_000_000, false)] },
        "many" => Apply(Apply(Apply(r, "raid"), "fan"), "diskBad"),
        "load" => r with { Cpu = 98, CpuSustained = true, MemUsed = (long)(r.MemTotal * .95) },
        _ => r,
    };
}
