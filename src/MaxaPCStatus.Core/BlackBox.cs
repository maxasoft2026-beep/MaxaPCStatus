using System.Buffers.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MaxaPCStatus.Core;

public sealed record BoxProcess([property: JsonPropertyName("n")] string Name, [property: JsonPropertyName("c")] double Cpu, [property: JsonPropertyName("m")] int MemoryMb);

/// <summary>Един миг от черната кутия. Имената в JSON са къси, защото всеки запис трябва да се побере в един сектор.</summary>
public sealed record BoxRecord(
    [property: JsonPropertyName("t")] long Unix,
    [property: JsonPropertyName("c")] double Cpu,
    [property: JsonPropertyName("m")] int MemoryPercent,
    [property: JsonPropertyName("ct")] int? CpuTemp,
    [property: JsonPropertyName("gt")] int? GpuTemp,
    [property: JsonPropertyName("p")] IReadOnlyList<BoxProcess> Top);

/// <param name="Step">Колко секунди обхваща една точка.</param>
public sealed record BoxView(long From, long To, int Step, IReadOnlyList<BoxRecord> Rows);

public sealed record BoxInfo(long First, long Last, int Count, long Size);

/// <summary>
/// Файл с постоянна големина: най-новият запис ляга върху най-стария. Всеки запис е на свое място и се пише направо на диска,
/// затова при внезапно спиране се губи най-много последният.
/// </summary>
public sealed class BoxFile : IDisposable
{
    /// <summary>Slots – цялата седмица; CrashSlots – двата часа преди внезапно спиране, които се пазят отделно.</summary>
    public const int Slot = 512, StepSeconds = 10, Slots = 7 * 24 * 3600 / StepSeconds, CrashSlots = 2 * 3600 / StepSeconds;
    static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    readonly FileStream _file;
    readonly int _slots;

    /// <summary>Файл с друга големина е от по-стара версия: записаното в него се пренася.</summary>
    public BoxFile(string path, int slots = Slots)
    {
        _slots = slots;
        var old = File.Exists(path) && new FileInfo(path).Length != (long)Slot * slots ? Read(path) : [];
        _file = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite, 1, FileOptions.WriteThrough);
        if (_file.Length == (long)Slot * slots) return;
        _file.SetLength(0);
        var empty = new byte[Slot * 2048];
        for (long left = (long)Slot * slots; left > 0; left -= empty.Length) _file.Write(empty, 0, (int)Math.Min(left, empty.Length));
        foreach (var r in old) Write(r);
        _file.Flush(true);
    }

    public void Write(BoxRecord r)
    {
        var b = new byte[Slot];
        var top = r.Top;
        byte[] text;
        while ((text = JsonSerializer.SerializeToUtf8Bytes(r with { Top = top }, Json)).Length > Slot && top.Count > 0) top = [.. top.SkipLast(1)];
        text.CopyTo(b, 0);
        _file.Position = r.Unix / StepSeconds % _slots * Slot;
        _file.Write(b);
    }

    /// <summary>По ред на времето; повреден или останал от предишна обиколка запис се пропуска.</summary>
    public static List<BoxRecord> Read(string path, long before = long.MaxValue)
    {
        var list = new List<BoxRecord>();
        long slots = 0;
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            slots = f.Length / Slot;
            var b = new byte[Slot];
            while (f.ReadAtLeast(b, Slot, false) == Slot)
            {
                int n = Array.IndexOf(b, (byte)0);
                if (n == 0) continue;
                try { if (JsonSerializer.Deserialize<BoxRecord>(b.AsSpan(0, n < 0 ? Slot : n), Json) is { Unix: > 0 } r && r.Unix < before) list.Add(r); }
                catch (JsonException) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (list.Count == 0) return list;
        long last = list.Max(r => r.Unix);
        return [.. list.Where(r => last - r.Unix < slots * StepSeconds).OrderBy(r => r.Unix)];
    }

    /// <summary>
    /// Записаното между два момента, сбито до най-много max точки. Всяка точка е най-натовареният миг от своя отрязък,
    /// с програмите му: така и на графика за седмица се вижда кой е товарил. Цял запис се чете само за избраните.
    /// </summary>
    public static BoxView View(string path, long from, long to, int max = 720)
    {
        int step = (int)Math.Max(StepSeconds, (to - from + max - 1) / max);
        var best = new SortedDictionary<long, (double Cpu, byte[] Text)>();
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16);
            long slots = f.Length / Slot;
            if (slots == 0 || to < from) return new(from, to, step, []);
            long count = Math.Min(slots, to / StepSeconds - from / StepSeconds + 1), at = from / StepSeconds % slots;
            f.Position = at * Slot;
            var b = new byte[Slot];
            for (long i = 0; i < count; i++, at++)
            {
                if (at == slots) f.Position = at = 0;
                if (f.ReadAtLeast(b, Slot, false) < Slot) break;
                if (Head(b) is not { } h || h.Unix < from || h.Unix > to) continue;
                long key = (h.Unix - from) / step;
                if (!best.TryGetValue(key, out var was) || h.Cpu > was.Cpu) best[key] = (h.Cpu, b[..Length(b)]);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        var rows = new List<BoxRecord>(best.Count);
        foreach (var (_, text) in best.Values)
            try { if (JsonSerializer.Deserialize<BoxRecord>(text, Json) is { Top: not null } r) rows.Add(r); }
            catch (JsonException) { }
        return new(from, to, step, rows);
    }

    static int Length(byte[] b) => Array.IndexOf(b, (byte)0) is var n and >= 0 ? n : Slot;

    /// <summary>Само времето и процесорът от началото на записа: {"t":1800000000,"c":12.5,…</summary>
    static (long Unix, double Cpu)? Head(byte[] b)
    {
        if (!b.AsSpan().StartsWith("{\"t\":"u8) || !Utf8Parser.TryParse(b.AsSpan(5), out long t, out int n) || !b.AsSpan(5 + n).StartsWith(",\"c\":"u8)) return null;
        return Utf8Parser.TryParse(b.AsSpan(10 + n), out double c, out _) ? (t, c) : null;
    }

    /// <summary>Какво има във файла: от кога, до кога и колко записа. null – не е черна кутия или е празна.</summary>
    public static BoxInfo? Info(string path)
    {
        try
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16);
            if (f.Length is 0 or > Slot * Slots || f.Length % Slot != 0) return null;
            var all = new List<long>();
            var b = new byte[Slot];
            while (f.ReadAtLeast(b, Slot, false) == Slot) if (Head(b) is { Unix: > 0 } h) all.Add(h.Unix);
            if (all.Count == 0) return null;
            long last = all.Max(), start = last - f.Length / Slot * StepSeconds;
            all.RemoveAll(t => t <= start);
            return new(all.Min(), last, all.Count, f.Length);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// Пази отделно записаното преди внезапно спиране, преди новите записи да легнат върху него. Връща времето на последния запис
    /// преди включването; null – нищо не е било записано. Записите след включването не влизат в копието.
    /// </summary>
    public static long? Keep(string path, string copy, DateTimeOffset boot)
    {
        var all = Read(path, boot.ToUnixTimeSeconds());
        if (all.Count > 0) all.RemoveAll(r => r.Unix <= all[^1].Unix - CrashSlots * StepSeconds);
        if (all.Count == 0) return null;
        try
        {
            File.Delete(copy);
            using var f = new BoxFile(copy, CrashSlots);
            foreach (var r in all) f.Write(r);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        return all[^1].Unix;
    }

    public void Dispose() => _file.Dispose();
}

/// <summary>Кой е товарил от предишното питане насам. По-леко от ProcessSampler: не отваря процесите и не чете описанията им.</summary>
public sealed class BoxSampler
{
    [StructLayout(LayoutKind.Sequential)]
    struct MemStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, Ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemStatus m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    readonly ProcessSampler _all = new();
    Dictionary<(int, long), long> _seen = [];
    (long Idle, long Total) _cpu;

    /// <summary>null първия път: още няма с какво да се сравни.</summary>
    public BoxRecord? Next(DateTimeOffset now, double? cpuTemp = null, double? gpuTemp = null)
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return null;
        long total = kernel + user, span = total - _cpu.Total;
        double cpu = span > 0 ? Math.Clamp(100.0 * (span - (idle - _cpu.Idle)) / span, 0, 100) : 0;
        bool first = _cpu.Total == 0;
        _cpu = (idle, total);
        var m = new MemStatus { Length = (uint)Marshal.SizeOf<MemStatus>() };
        GlobalMemoryStatusEx(ref m);
        var (top, seen) = Top(_all.Read(), _seen, span);
        _seen = seen;
        return first ? null : new(now.ToUnixTimeSeconds(), Math.Round(cpu, 1), (int)m.Load, Whole(cpuTemp), Whole(gpuTemp), top);
    }

    static int? Whole(double? t) => t is { } v ? (int)Math.Round(v) : null;

    /// <summary>Трите програми с най-много процесор и двете с най-много памет, събрани по име. span е времето на всички ядра заедно.</summary>
    public static (List<BoxProcess> Top, Dictionary<(int, long), long> Seen) Top(List<RawProcess> all, Dictionary<(int, long), long> before, long span)
    {
        var seen = new Dictionary<(int, long), long>(all.Count);
        var by = new Dictionary<string, (long Cpu, long Memory)>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in all)
        {
            var key = (p.Pid, p.Created);
            seen[key] = p.CpuTime;
            long used = before.TryGetValue(key, out long old) ? p.CpuTime - old : before.Count > 0 ? p.CpuTime : 0; // нов процес: цялото му време е от последните секунди
            var a = by.GetValueOrDefault(p.Image);
            by[p.Image] = (a.Cpu + used, a.Memory + p.PrivateWs);
        }
        var rows = by.Select(x => new BoxProcess(x.Key.Length > 40 ? x.Key[..40] : x.Key, span > 0 ? Math.Round(Math.Clamp(100.0 * x.Value.Cpu / span, 0, 100), 1) : 0, (int)(x.Value.Memory >> 20))).ToList();
        var top = rows.Where(x => x.Cpu > 0).OrderByDescending(x => x.Cpu).Take(3).ToList();
        top.AddRange(rows.OrderByDescending(x => x.MemoryMb).Take(2).Where(x => !top.Contains(x)));
        return (top, seen);
    }
}
