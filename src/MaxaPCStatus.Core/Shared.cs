using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaxaPCStatus.Core;

public sealed record SharedDrive(string Name, long Total, long Free)
{
    public double Percent => Total <= 0 ? 0 : Math.Clamp(100.0 * (Total - Free) / Total, 0, 100);
}

/// <summary>Какво казва един компютър на другите. Без имена на програми, файлове и потребители.</summary>
public sealed record SharedStatus(string Id, string Name, long At, string State, string App, double? Cpu, double? Memory, double? CpuTemp, double? GpuTemp, int? DiskTemp,
    IReadOnlyList<SharedDrive> Drives, IReadOnlyList<Problem> Problems)
{
    public const string On = "on", Off = "off", Sleep = "sleep";

    public static SharedStatus From(string id, string name, string app, DateTimeOffset now, Readings r, double? cpu, double? memory, IReadOnlyList<Problem> problems) =>
        new(id, name, now.ToUnixTimeSeconds(), On, app, Round(cpu), Round(memory), Round(r.CpuTemp), Round(r.GpuTemp), r.DiskTemps.Max(t => (int?)t.Celsius),
            [.. r.Drives.Where(d => !d.Virtual && d.Total > 0).Select(d => new SharedDrive(d.Name, d.Total, d.Free))], [.. problems.Where(p => !p.Notice)]);

    static double? Round(double? v) => v is { } x ? Math.Round(x) : null;
}

/// <summary>Компютър на екрана. Silent – трябваше да се обажда, но мълчи.</summary>
public sealed record SharedComputer(SharedStatus Status, bool Mine, bool Silent);

public enum ShareHealth { Ok, NoFolder, ReadOnly }

public sealed record ShareState(ShareHealth Health, IReadOnlyList<SharedComputer> Computers)
{
    /// <summary>По-нови вести за същите компютри. Кой е замлъкнал решава само SharedBoard; който се е обадил, не мълчи.</summary>
    public ShareState With(IReadOnlyList<SharedStatus> all) => this with
    {
        Computers = [.. Computers.Select(c => all.FirstOrDefault(s => s.Id == c.Status.Id) is { } s && s.At > c.Status.At ? c with { Status = s, Silent = false } : c)],
    };
}

/// <summary>
/// Общата папка: всеки компютър пише само своя файл и чете останалите. Чуждите файлове не са доверени –
/// големината, броят и съдържанието им се ограничават, а повреден или недописан файл се пропуска.
/// </summary>
public sealed partial class SharedFolder(string folder, string id, string name, Func<string, bool> knownProblem)
{
    public const int WriteSeconds = 120, MaxFiles = 64, MaxBytes = 64 * 1024;
    const string Prefix = "MaxaPCStatus_";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    [GeneratedRegex("^p\\.[A-Za-z]{1,40}$")] private static partial Regex ProblemKey();
    [GeneratedRegex("^[0-9A-F]{8}$")] private static partial Regex IdText();

    readonly Lock _lock = new();
    readonly Dictionary<string, SharedStatus> _good = [];
    SharedStatus? _written;
    bool _closed;

    public string Folder => folder;
    string Mine => Path.Combine(folder, $"{Prefix}{name}_{id}.json");

    /// <summary>Един и същ за компютъра и след преинсталиране. От него не може да се познае нищо за компютъра.</summary>
    public static string IdOf(string machine) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("MaxaPCStatus|" + machine)))[..8];

    /// <summary>Записва моето състояние, ако е време или проблемите са други, и чете всички.</summary>
    public (ShareHealth Health, IReadOnlyList<SharedStatus> All) Exchange(SharedStatus? mine)
    {
        lock (_lock)
        {
            if (!Directory.Exists(folder)) return (ShareHealth.NoFolder, []);
            var health = ShareHealth.Ok;
            if (mine is not null && !_closed && (_written is null || mine.At < _written.At || mine.At - _written.At >= WriteSeconds - 5 || !Keys(mine).SetEquals(Keys(_written))))
            {
                if (Write(mine)) _written = mine; else health = ShareHealth.ReadOnly;
            }
            try { return (health, Read()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (ShareHealth.NoFolder, []); }
        }
    }

    static string Looks(string id) => $"{Prefix}gleda_{id}.txt";
    readonly Dictionary<string, (DateTime Stamp, long SeenAt)> _looks = [];
    long _lookAt = long.MinValue;

    /// <summary>
    /// Докато looking е вярно, оставя знак, че някой гледа, и връща всички състояния. Ако друг или този компютър гледа, записва и моето натоварване.
    /// Знакът важи, докато се сменя: останал след срив файл не държи никого буден.
    /// </summary>
    public IReadOnlyList<SharedStatus>? Live(bool looking, Func<(double? Cpu, double? Memory)> load, DateTimeOffset now)
    {
        lock (_lock)
        {
            long tick = now.ToUnixTimeMilliseconds();
            try
            {
                var mark = Path.Combine(folder, Looks(id));
                if (looking && (_lookAt == long.MinValue || Math.Abs(tick - _lookAt) >= 9_000)) { File.WriteAllText(mark, now.ToUnixTimeSeconds().ToString()); _lookAt = tick; }
                else if (!looking && _lookAt != long.MinValue) { _lookAt = long.MinValue; File.Delete(mark); }
                bool watched = looking;
                foreach (var f in new DirectoryInfo(folder).EnumerateFiles(Looks("*")).Take(MaxFiles).Where(f => f.Name != Looks(id)))
                {
                    if (!_looks.TryGetValue(f.Name, out var was) || was.Stamp != f.LastWriteTimeUtc) _looks[f.Name] = was = (f.LastWriteTimeUtc, tick);
                    watched |= Math.Abs(tick - was.SeenAt) < 30_000;
                }
                if (watched && !_closed && _written is { } w)
                {
                    var (cpu, memory) = load();
                    if (cpu is not null) Write(w with { Cpu = Math.Round(cpu.Value), Memory = memory is { } m ? Math.Round(m) : w.Memory, At = now.ToUnixTimeSeconds() });
                }
                return looking ? Read() : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }
    }

    static HashSet<string> Keys(SharedStatus s) => [.. s.Problems.Select(Alerts.KeyOf)];

    bool Write(SharedStatus s)
    {
        try { File.WriteAllText(Mine, JsonSerializer.Serialize(s, Json)); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    List<SharedStatus> Read()
    {
        var seen = new HashSet<string>();
        foreach (var f in new DirectoryInfo(folder).EnumerateFiles(Prefix + "*.json").Take(MaxFiles))
        {
            seen.Add(f.Name);
            // Недописан или зает файл: остава последното, което е прочетено добре.
            try { if (f.Length <= MaxBytes && Parse(File.ReadAllText(f.FullName), knownProblem) is { } s) _good[f.Name] = s; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        foreach (var gone in _good.Keys.Where(k => !seen.Contains(k)).ToList()) _good.Remove(gone);
        // Програмите за синхронизиране понякога правят копия „(1)“; важи най-новото.
        return [.. _good.Values.GroupBy(s => s.Id).Select(g => g.MaxBy(s => s.At)!).OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)];
    }

    public static SharedStatus? Parse(string text, Func<string, bool> knownProblem)
    {
        try
        {
            if (JsonSerializer.Deserialize<SharedStatus>(text, Json) is not { Id: not null, Name: not null, At: > 0 and < 100_000_000_000 } s || !IdText().IsMatch(s.Id)) return null;
            if (s.State is not (SharedStatus.On or SharedStatus.Off or SharedStatus.Sleep)) return null;
            return s with
            {
                Name = Short(s.Name), App = Short(s.App), Cpu = Percent(s.Cpu), Memory = Percent(s.Memory),
                Drives = [.. (s.Drives ?? []).Where(d => d?.Name is not null).Take(26).Select(d => d with { Name = Short(d.Name) })],
                Problems = [.. (s.Problems ?? []).Where(p => p?.Key is not null && ProblemKey().IsMatch(p.Key)).Take(20).Select(p =>
                    knownProblem(p.Key) ? p with { Ring = Short(p.Ring), Args = Plain(p.Args), Notice = false, Computer = null } : new Problem("", Math.Clamp(p.Severity, 0, 100), "p.other"))
                    .OrderByDescending(p => p.Severity)],
            };
        }
        catch (JsonException) { return null; }
    }

    static double? Percent(double? v) => v is { } x ? Math.Clamp(x, 0, 100) : null;

    static string Short(string? s) => new([.. (s ?? "").Where(c => !char.IsControl(c)).Take(64)]);

    /// <summary>След четене от файл стойностите са JsonElement; текстовете очакват числа и думи.</summary>
    static Dictionary<string, object>? Plain(Dictionary<string, object>? args) => args?.Take(8).ToDictionary(a => a.Key, a => a.Value is not JsonElement e ? "" : e.ValueKind switch
    {
        JsonValueKind.Number => e.TryGetInt64(out long n) ? (object)n : e.GetDouble(),
        JsonValueKind.String => Short(e.GetString()),
        _ => (object)"",
    });

    /// <summary>Нормално изключване или заспиване, за да не помислят другите, че е станало нещо лошо. След това не се пише, докато не се извика Back.</summary>
    public void Leave(string state)
    {
        lock (_lock)
        {
            if (_closed) return;
            _closed = true;
            if (_written is { } w && Directory.Exists(folder)) Write(w with { State = state, At = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
        }
    }

    public void Back() { lock (_lock) { _closed = false; _written = null; } }

    /// <summary>Изключено от „Настройки“: моят файл се маха.</summary>
    public void Forget()
    {
        lock (_lock)
        {
            _closed = true;
            try { File.Delete(Mine); File.Delete(Path.Combine(folder, Looks(id))); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>Маха друг компютър от списъка. Трие само файлове на програмата с този номер.</summary>
    public void Remove(string other)
    {
        if (!IdText().IsMatch(other) || other == id) return;
        lock (_lock)
            foreach (var f in _good.Where(g => g.Value.Id == other).Select(g => g.Key).ToList())
                try { File.Delete(Path.Combine(folder, f)); _good.Remove(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Решава кой е замлъкнал. Брои проверките, а не сверява часовници, защото часовниците на компютрите може да се различават.</summary>
public sealed class SharedBoard(string mine)
{
    /// <summary>Проверките са веднъж в минута, а всеки компютър пише на две минути.</summary>
    public const int SilentChecks = 15;
    readonly Dictionary<string, (long At, int Same)> _seen = [];

    public (IReadOnlyList<SharedComputer> Computers, IReadOnlyList<Problem> Problems) Update(IReadOnlyList<SharedStatus> all, DateTimeOffset now)
    {
        var list = new List<SharedComputer>();
        var problems = new List<Problem>();
        foreach (var gone in _seen.Keys.Except(all.Select(s => s.Id)).ToList()) _seen.Remove(gone);
        foreach (var s in all)
        {
            int same = _seen.TryGetValue(s.Id, out var old) && old.At == s.At ? old.Same + 1 : 0;
            _seen[s.Id] = (s.At, same);
            if (s.Id == mine) { list.Add(new(s, true, false)); continue; }
            bool on = s.State == SharedStatus.On, quiet = on && same >= SilentChecks;
            // На екрана – веднага щом е очевидно старо; известие – чак когато и ние сме чакали достатъчно.
            bool silent = quiet || on && same > 0 && now.ToUnixTimeSeconds() - s.At > SilentChecks * 60;
            list.Add(new(s, false, silent));
            if (quiet) problems.Add(new Problem("", 76, "p.silent", new() { ["t"] = DateTimeOffset.FromUnixTimeSeconds(s.At).LocalDateTime.ToString("g") }) { Computer = s.Name });
            else if (on && !silent) problems.AddRange(s.Problems.Select(p => p with { Computer = s.Name }));
        }
        return ([.. list.OrderByDescending(c => c.Mine)], problems);
    }

    /// <summary>След заспиване или прекъсната мрежа броенето започва отначало.</summary>
    public void Reset() => _seen.Clear();
}
