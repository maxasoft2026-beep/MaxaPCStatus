using System.Globalization;

namespace MaxaPCStatus.Core;

/// <summary>Health: 0 наред, 1 внимание, 2 повреден, -1 не се знае.</summary>
public sealed record NasDisk(string Name, string Model, double? Temp, int Health);
public sealed record NasRaid(string Name, string Level, int Health);

/// <summary>Какво казва самият NAS. State: on, silent – не отговаря, unknown – отговаря, но не съобщава дисковете си.</summary>
public sealed record NasInfo(string Host, string State, string Vendor, IReadOnlyList<NasDisk> Disks, IReadOnlyList<NasRaid> Raids);

/// <summary>Synology, QNAP и ASUSTOR съобщават дисковете си по SNMP, всеки в своя таблица.</summary>
public static class Nas
{
    const string Synology = "1.3.6.1.4.1.6574", Qnap = "1.3.6.1.4.1.24681.1.2", Asustor = "1.3.6.1.4.1.44738";

    public static async Task<NasInfo> ReadAsync(string host, string community, CancellationToken stop, int port = 161)
    {
        Task<Dictionary<string, object>?> Ask(string oid) => Snmp.WalkAsync(host, community, oid, stop, port);
        if (await Ask("1.3.6.1.2.1.1") is null) return new(host, "silent", "", [], []);
        if (await Ask(Synology + ".2.1.1") is { Count: > 0 } s) return FromSynology(host, s, await Ask(Synology + ".3.1.1") ?? []);
        if (await Ask(Qnap + ".11.1") is { Count: > 0 } q) return FromQnap(host, q, await Ask(Qnap + ".17.1") ?? []);
        if (await Ask(Asustor + ".4.1.1") is { Count: > 0 } a) return FromAsustor(host, a, await Ask(Asustor + ".5.1.1") ?? []);
        return new(host, "unknown", "", [], []);
    }

    /// <summary>Таблицата „колона.ред“ по редове.</summary>
    static IEnumerable<Func<int, object?>> Rows(Dictionary<string, object> t) =>
        t.Keys.Select(k => k[(k.IndexOf('.') + 1)..]).Distinct().OrderBy(k => k.Length).ThenBy(k => k, StringComparer.Ordinal).Select(row => (Func<int, object?>)(c => t.GetValueOrDefault(c + "." + row)));

    static string Text(object? o) => o as string ?? "";
    static double? Temp(object? o)
    {
        double? v = o is long l ? l : o is string s && double.TryParse(new string([.. s.TakeWhile(char.IsAsciiDigit)]), NumberStyles.None, CultureInfo.InvariantCulture, out double d) ? d : null;
        return v is > 0 and < 120 ? v : null;
    }

    public static NasInfo FromSynology(string host, Dictionary<string, object> disks, Dictionary<string, object> raids) => new(host, "on", "Synology",
        [.. Rows(disks).Select(r => new NasDisk(Text(r(2)), Text(r(3)), Temp(r(6)), r(5) switch { 1L or 2L or 3L => 0, 4L or 6L => 1, 5L => 2, _ => -1 }))],
        [.. Rows(raids).Select(r => new NasRaid(Text(r(2)), "", r(3) switch { 11L => 1, 12L => 2, 21L or null => -1, _ => 0 }))]);

    public static NasInfo FromQnap(string host, Dictionary<string, object> disks, Dictionary<string, object> volumes) => new(host, "on", "QNAP",
        [.. Rows(disks).Where(r => r(4) is not -5L).Select(r => new NasDisk(Text(r(2)), Text(r(5)), Temp(r(3)), r(4) is -9L or -6L ? 2 : Word(Text(r(7))) is var smart and not 0 and not -1 ? smart : r(4) is 0L ? 0 : -1))],
        [.. Rows(volumes).Select(r => new NasRaid(Text(r(2)), "", Word(Text(r(6)))))]);

    /// <summary>Колоните са се разместили с годините: в новите версии пред температурата има още една с думи.</summary>
    public static NasInfo FromAsustor(string host, Dictionary<string, object> disks, Dictionary<string, object> volumes) => new(host, "on", "ASUSTOR",
        [.. Rows(disks).Select(r =>
        {
            bool old = r(6) is long || r(6) is string s && s.Length > 0 && char.IsAsciiDigit(s[0]);
            int smart = Word(Text(r(5))), health = old ? smart : Word(Text(r(6)));
            return new NasDisk(Text(r(2)), Text(r(3)), Temp(old ? r(6) : r(7)), Math.Max(smart, health));
        })],
        [.. Rows(volumes).Select(r => new NasRaid(Text(r(2)), Text(r(3)), Word(Text(r(4)))))]);

    static int Word(string s)
    {
        bool Has(params string[] w) => w.Any(x => s.Contains(x, StringComparison.OrdinalIgnoreCase));
        return Has("bad", "danger", "fail", "crash", "error", "not active", "inactive", "unmounted", "abnormal", "unhealth", "not ready") ? 2
            : Has("degrad", "risk", "warn", "rebuild", "caution") ? 1
            : Has("good", "health", "normal", "ready", "sync", "active", "ok", "passed") ? 0 : -1;
    }
}
