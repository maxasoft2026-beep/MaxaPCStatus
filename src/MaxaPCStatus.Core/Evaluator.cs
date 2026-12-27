namespace MaxaPCStatus.Core;

/// <summary>Превръща измерванията в елементи за екрана и списък с проблеми.</summary>
public static class Evaluator
{
    public const double HotPercent = 90;
    public const double FullPercent = 97;
    public const double NasTempHot = 60;
    /// <summary>От колко процента оставащ ресурс надолу дискът се смята за износен.</summary>
    public const int WornPercent = 10;
    public const double CpuTempCritical = 95;

    /// <summary>Температурата на същата карта, чието натоварване е в пръстена, а не на някоя друга.</summary>
    static double? CardTemp(Readings r) => r.Gpus.Count == 0 ? r.GpuTemp : (r.Gpu is null ? r.Gpus.First(c => c.Load is null) : r.Gpus.MaxBy(c => c.Load)!).Temp;

    public static Snapshot Build(Readings r, IReadOnlyList<ProcessRow> processes, string? scenario = null)
    {
        var problems = FindProblems(r);
        var broken = problems.Where(p => !p.Notice).Select(p => p.Ring).ToHashSet();
        var unknown = new List<string>();
        if (r.Gpu is null && r.Gpus.Count == 0) unknown.Add("gpu");
        bool someDiskTemp = r.Disks is null || r.Disks.Any(d => d.Internal && r.DiskTemps.All(t => t.Number != d.Number));
        if (r.CpuTemp is null) unknown.Add(someDiskTemp ? "temps" : "cpuTemp");
        else if (someDiskTemp) unknown.Add("diskTemps");
        if (r.CpuFanStopped is null && r.Fans.Count == 0) unknown.Add("fans");
        if (r.RaidFailedDisks is null && r.Raids.Count + r.SplitMirrors.Count + r.LostMirrors.Count == 0) unknown.Add("raid");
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
            // Картата е намерена, но натоварването ѝ не се дава: казва се точно това, а температурата остава на екрана.
            Make("gpu", r.Gpu, r.Gpu >= 97, CardTemp(r) is { } gt ? new Msg("sub.temp", A(("t", Math.Round(gt)))) : new Msg(r.Gpu is null ? "sub.gpuNoLoad" : "sub.gpu"), r.Gpu is not null || r.Gpus.Count > 0),
            Make("disk", worst?.UsedPercent, worst?.UsedPercent >= HotPercent,
                hottest is { } dt && worst is not null ? new Msg("sub.diskTemp", A(("d", worst.Name), ("t", dt))) : new Msg("sub.disk", A(("d", worst?.Name ?? ""), ("p", Math.Round(worst?.UsedPercent ?? 0)))), worst is not null, BadgeOf("disk")),
            Make("raid", r.Raids.Count > 0 ? 100 : null, false, r.Raids.Count > 0 ? new Msg("sub.raidOk", A(("d", string.Join(", ", r.Raids.Select(x => x.Name))))) : new Msg("sub.raid"),
                r.RaidFailedDisks is not null || r.Raids.Count > 0, BadgeOf("raid") ?? (r.Raids.Count > 0 ? new Msg("raid.ok") : null)),
            Make("net", r.NetConnected == false ? 0 : net, false,
                r.NetConnected == false ? new Msg("sub.offline") : new Msg("sub.net", A(("bps", r.NetBitsPerSecond ?? 0))),
                r.NetConnected == false || net is not null),
        };
        return new Snapshot(rings, problems, unknown, processes, Cards(r, problems), r, scenario);
    }

    /// <summary>По една карта за всеки истински диск, в реда на Windows.</summary>
    public static List<DiskCard> Cards(Readings r, IReadOnlyList<Problem> problems) => [.. (r.Disks ?? []).Where(d => d.Size > 10_000_000_000 || r.Drives.Any(v => v.Disks?.Contains(d.Number) == true)).OrderBy(d => d.Number).Select(d =>
    {
        var on = r.Drives.Where(v => !v.Virtual && d.Number >= 0 && v.Disks?.Contains(d.Number) == true).ToList();
        long total = on.Sum(v => v.Total), free = on.Sum(v => v.Free);
        double? full = total > 0 ? 100.0 * (total - free) / total : null;
        bool broken = problems.Any(p => !p.Notice && (p.Disk >= 0 ? p.Disk == d.Number : p.Key is "p.raidSplit" or "p.raidLost" or "p.diskFull" && on.Any(v => Equals(p.Args?.GetValueOrDefault("d"), v.Name))));
        return new DiskCard(d.Number, d.Name, d.Kind, d.Size, [.. on.Select(v => v.Name)], full, free, r.DiskTemps.FirstOrDefault(t => t.Number == d.Number)?.Celsius, d.Health,
            broken ? RingState.Broken : d.Health is < 0 or > 2 ? RingState.Unknown : on.Any(v => v.UsedPercent >= HotPercent) ? RingState.Hot : RingState.Ok, d.Internal, r.DiskLives.FirstOrDefault(l => l.Number == d.Number));
    })];

    public static List<Problem> FindProblems(Readings r)
    {
        var list = new List<Problem>();
        if (r.RaidFailedDisks > 0) list.Add(new("raid", 95, "p.raid", A(("n", r.RaidFailedDisks.Value))));
        if (r.CpuFanStopped == true) list.Add(new("cpu", 90, "p.fan"));
        if (r.CpuTemp >= CpuTempCritical && r.CpuTempSustained) list.Add(new("cpu", 85, "p.temp", A(("t", Math.Round(r.CpuTemp.Value)))));
        foreach (var d in r.Disks ?? [])
        {
            if (d.Health == 2) list.Add(new("disk", 100, "p.diskBad", A(("name", d.Name)), Disk: d.Number));
            else if (d.Health == 1) list.Add(new("disk", 80, "p.diskWarn", A(("name", d.Name)), Disk: d.Number));
        }
        foreach (var t in r.DiskTemps.Where(t => t.Hot)) list.Add(new("disk", 82, "p.diskTemp", A(("name", t.Name), ("t", t.Celsius)), Disk: t.Number));
        foreach (var l in r.DiskLives.Where(l => l.Left <= WornPercent))
            list.Add(new("disk", 72, "p.diskWorn", A(("name", r.Disks?.FirstOrDefault(d => d.Number == l.Number)?.Name ?? ""), ("n", l.Left!.Value)), Disk: l.Number));
        foreach (var d in r.SplitMirrors) list.Add(new("raid", 75, "p.raidSplit", A(("d", d))));
        foreach (var d in r.LostMirrors) list.Add(new("raid", 78, "p.raidLost", A(("d", d))));
        foreach (var x in r.Raids.Where(x => x.Health != 0)) list.Add(new("raid", x.Health == 2 ? 95 : 90, "p.raidWeak", A(("d", x.Name))));
        foreach (var d in r.UnusedDisks) list.Add(new("disk", 30, "p.diskUnused", A(("name", d)), Notice: true));
        foreach (var d in r.Drives.Where(d => !d.Virtual && d.Total > 0 && d.UsedPercent >= FullPercent))
            list.Add(new("disk", 60, "p.diskFull", A(("d", d.Name), ("free", d.Free))));
        // Чуждото устройство само обръща внимание: дисковете на този компютър са цели. Изключен NAS не е проблем.
        foreach (var v in NetDisks.Volumes(r.NetDrives).Where(v => v[0].Percent >= FullPercent))
            list.Add(new("disk", 50, "p.netFull", A(("d", string.Join(", ", v.Select(d => d.Name))), ("h", v[0].Host), ("free", v[0].Free)), Notice: true));
        foreach (var n in r.Nas)
        {
            foreach (var d in n.Disks.Where(d => d.Health > 0)) list.Add(new("disk", d.Health == 2 ? 92 : 70, d.Health == 2 ? "p.nasBad" : "p.nasWarn", A(("name", $"{d.Name} {d.Model}".Trim()), ("h", n.Host)), Notice: true));
            foreach (var d in n.Disks.Where(d => d.Temp >= NasTempHot)) list.Add(new("disk", 68, "p.nasTemp", A(("name", d.Name), ("h", n.Host), ("t", d.Temp!.Value)), Notice: true));
            foreach (var x in n.Raids.Where(x => x.Health > 0)) list.Add(new("raid", x.Health == 2 ? 94 : 88, "p.nasRaid", A(("name", x.Name), ("h", n.Host)), Notice: true));
        }
        return [.. list.OrderByDescending(p => p.Severity)];
    }

    static Dictionary<string, object> A(params (string, object)[] p) => p.ToDictionary(x => x.Item1, x => x.Item2);
}

/// <summary>Изкуствени проблеми. Променят само измерванията – минават през същата оценка като истинските.</summary>
public static class TestScenarios
{
    public static readonly string[] All = ["raid", "mirror", "split", "lost", "unused", "diskBad", "fan", "temp", "diskTemp", "diskWorn", "diskFull", "many", "disks", "netDrives", "gpus", "gpuOld", "load"];

    /// <summary>Измислени компютри за снимките на екрана.</summary>
    public static ShareState Computers(DateTimeOffset now)
    {
        SharedStatus Pc(string id, string name, int minutes, string state, double cpu, double mem, double? temp, int? disk, SharedDrive[] drives, params Problem[] p) =>
            new(id, name, now.AddMinutes(-minutes).ToUnixTimeSeconds(), state, "1.0.0", cpu, mem, temp, null, disk, drives, p);
        return new(ShareHealth.Ok,
        [
            new(Pc("00000001", "DESKTOP", 0, SharedStatus.On, 14, 46, 52, 41, [new("C:", 1_000_000_000_000, 540_000_000_000)]), true, false),
            new(Pc("00000002", "LAPTOP", 95, SharedStatus.Off, 3, 38, 44, 36, [new("C:", 512_000_000_000, 200_000_000_000)]), false, false),
            new(Pc("00000003", "OFFICE", 42, SharedStatus.On, 21, 57, null, null, [new("C:", 256_000_000_000, 90_000_000_000)]), false, true),
            new(Pc("00000004", "SERVER", 1, SharedStatus.On, 32, 71, 66, 45, [new("C:", 500_000_000_000, 310_000_000_000), new("E:", 2_000_000_000_000, 40_000_000_000)],
                new Problem("disk", 60, "p.diskFull", new() { ["d"] = "E:", ["free"] = 40_000_000_000L })), false, false),
        ]);
    }

    public static Readings Apply(Readings r, string? id) => id switch
    {
        "raid" => r with { RaidFailedDisks = 1 },
        "mirror" => r with { Raids = [new("E:", 0, [0, 1])] },
        "lost" => r with { LostMirrors = ["E:"], Raids = [] },
        "split" => r with { SplitMirrors = ["E:"] },
        "unused" => r with { UnusedDisks = ["TEST HDD 2TB"] },
        "diskBad" => r with { Disks = [new("TEST SSD 1TB", 2, 1_000_000_000_000, "SSD")] },
        "fan" => r with { CpuFanStopped = true, CpuTemp = 88 },
        "temp" => r with { CpuTemp = 99, CpuTempSustained = true, CpuFanStopped = false, Cpu = 97, CpuSustained = true },
        "diskTemp" => r with { DiskTemps = [new(0, "TEST SSD 1TB", 86, [86, 97], 81, true)] },
        "diskWorn" => r with { Disks = [new("TEST SSD 1TB", 0, 1_000_000_000_000, "SSD", 0, true)], DiskLives = [new(0, 6, 41_000, 0)] },
        "diskFull" => r with { Drives = [new("E:", "TEST", 1_000_000_000_000, 9_000_000_000, false)] },
        "disks" => r with
        {
            Disks = [new("TEST SSD 512GB", 0, 512_000_000_000, "SSD", 0, true, Nvme: true), new("TEST HDD 2TB", 0, 2_000_000_000_000, "HDD", 1, true), new("TEST HDD 2TB", 0, 2_000_000_000_000, "HDD", 2, true), new("TEST SSD 1TB", 1, 1_000_000_000_000, "SSD", 3, true)],
            Drives = [new("C:", "", 500_000_000_000, 290_000_000_000, false, [0]), new("E:", "", 1_990_000_000_000, 1_100_000_000_000, false, [1, 2]), new("F:", "", 990_000_000_000, 80_000_000_000, false, [3]),
                new("G:", "Google Drive", 200_000_000_000, 132_000_000_000, true, Kind: "cloud"), new("X:", "TEST", 50_000_000_000, 12_000_000_000, true, Kind: "virtual")],
            DiskTemps = [new(0, "", 40, [40], 80, false), new(1, "", 43, [43], 60, false), new(2, "", 35, [35], 60, false)], DiskLives = [new(0, 97, 4_200, null), new(1, null, 34_197, 0), new(2, null, 34_198, 0), new(3, 8, 20_516, 3)], Raids = [new("E:", 0, [1, 2])], SplitMirrors = [], UnusedDisks = [], LostMirrors = [],
        },
        "netDrives" => r with
        {
            NetDrives = [new(@"\\NAS\Photos", "P:", "NAS", "on", 4_000_000_000_000, 60_000_000_000, 3, false), new(@"\\NAS\Video", "V:", "NAS", "on", 4_000_000_000_000, 60_000_000_000, 3, false),
                new(@"\\OFFICE\Work", "W:", "OFFICE", "off", 0, 0, null, false), new(@"\\ROUTER\usb", "", "ROUTER", "denied", 0, 0, 2, true)],
            Nas = [new("NAS", "on", "Synology", [new("Drive 1", "TEST HDD 4TB", 39, 0), new("Drive 2", "TEST HDD 4TB", 47, 1)], [new("Volume 1", "", 1)])],
        },
        "gpus" => r with
        {
            Gpu = 96, GpuTemp = 61, Gpus = [new("A1", "Intel(R) UHD Graphics 630", "intel", true, 96, null, null, 128L << 20, false, "2024-03-10", null) { Programs = [new("Google Chrome", 71.4, "chrome.exe"), new("Microsoft Teams", 18.2, "ms-teams.exe"), new("Desktop Window Manager", 6.1, "dwm.exe")] },
                new("B2", "NVIDIA GeForce GTX 1650", "nvidia", false, 2, 61, 310L << 20, 4L << 30, false, "2025-11-04", null) { Programs = [new("Photos", 2, "Photos.exe")] }],
        },
        "gpuOld" => r with { Gpu = null, GpuTemp = 54, Gpus = [new("A1", "Intel(R) HD Graphics 3000", "intel", true, null, 54, null, 64L << 20, false, "2016-05-19", "old")] },
        "many" => Apply(Apply(Apply(r, "raid"), "fan"), "diskBad"),
        "load" => r with { Cpu = 98, CpuSustained = true, MemUsed = (long)(r.MemTotal * .95) },
        _ => r,
    };
}
