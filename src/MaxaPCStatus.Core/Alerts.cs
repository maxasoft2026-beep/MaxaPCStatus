using System.Text.Json;

namespace MaxaPCStatus.Core;

/// <summary>Кога да излезе известие от Windows, докато големият екран е затворен. Нищо не показва само – връща само новото.</summary>
public sealed class Alerts(string? file = null)
{
    /// <summary>За кой проблем кога последно е казано. Пази се и след рестарт, за да не се повтаря при всяко пускане.</summary>
    readonly Dictionary<string, DateTime> _told = Load(file);
    HashSet<string> _before = [];

    /// <summary>Един и същ проблем на един и същ диск. Градусите и свободното място се менят, затова не влизат.</summary>
    public static string KeyOf(Problem p) => $"{p.Key}|{p.Disk}|{p.Args?.GetValueOrDefault("d")}" + (p.Computer is null ? "" : "|" + p.Computer);

    /// <summary>Сериозното се припомня веднъж на ден, останалото – веднъж на седмица.</summary>
    static TimeSpan Quiet(Problem p) => TimeSpan.FromDays(p.Severity >= 75 ? 1 : 7);

    /// <summary>Проблемите, за които сега трябва да се каже. Всеки трябва да е видян при две проверки поред, за да няма лъжлива тревога.</summary>
    public IReadOnlyList<Problem> Next(IReadOnlyList<Problem> problems, DateTime now)
    {
        var real = problems.Where(p => !p.Notice).ToList();
        var due = real.Where(p => _before.Contains(KeyOf(p)) && !(_told.TryGetValue(KeyOf(p), out var t) && t <= now && now - t < Quiet(p))).ToList();
        _before = [.. real.Select(KeyOf)];
        return due;
    }

    /// <summary>Потребителят го е видял – от известие или на отворения екран.</summary>
    public void Told(IEnumerable<Problem> problems, DateTime now)
    {
        bool any = false;
        foreach (var p in problems.Where(p => !p.Notice)) { _told[KeyOf(p)] = now; any = true; }
        if (!any || file is null) return;
        foreach (var old in _told.Where(x => now - x.Value > TimeSpan.FromDays(30)).Select(x => x.Key).ToList()) _told.Remove(old);
        try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, JsonSerializer.Serialize(_told)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static Dictionary<string, DateTime> Load(string? file)
    {
        try { return file is null ? [] : JsonSerializer.Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(file)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }
}
