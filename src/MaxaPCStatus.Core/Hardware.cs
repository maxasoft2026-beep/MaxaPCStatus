using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;

namespace MaxaPCStatus.Core;

public sealed record FanReading(string Name, int Rpm);
public sealed record PlainDiskTemp(int Number, int Celsius);
public sealed record GpuTemp(string Name, double Celsius);

/// <summary>Един ред от услугата. Service е версията на услугата, Driver – зареден ли е драйверът за процесора.</summary>
public sealed record HardwareReading(int Service, bool Driver, double? CpuTemp, double? GpuTemp, IReadOnlyList<FanReading> Fans, IReadOnlyList<PlainDiskTemp> Disks, IReadOnlyList<DiskLife>? Lives = null, IReadOnlyList<GpuTemp>? Gpus = null)
{
    /// <summary>Сменя се само когато се промени самата услуга; тогава програмата предлага да я обнови.</summary>
    public const int CurrentService = 3;
    public const string PipeName = "MaxaPCStatus.Sensors";
    /// <summary>Натоварването на старите видеокарти. Мери се само докато някой е свързан тук.</summary>
    public const string GpuPipeName = "MaxaPCStatus.Gpu";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    static readonly string[] Main = ["Core (Tctl/Tdie)", "CPU Package", "Core (Tdie)", "Core (Tctl)"];

    /// <summary>Главният датчик на процесора, а ако го няма – най-горещият. 0 и невъзможни стойности не са температура.</summary>
    public static double? PickCpu(IEnumerable<(string Name, float? Value)> sensors)
    {
        var ok = sensors.Where(s => s.Value is > 0 and < 150).ToList();
        foreach (var m in Main) if (ok.FirstOrDefault(s => s.Name == m) is { Value: { } v }) return v;
        // „Distance to TjMax“ е колко остава до границата, не температура.
        return ok.Where(s => !s.Name.Contains("Distance")).Max(s => (double?)s.Value);
    }
}

/// <summary>Връзката на програмата с услугата. Държи я само докато някой чете, за да не мери услугата напразно.</summary>
public sealed class HardwareLink(string pipe = HardwareReading.PipeName) : PipeLink<HardwareReading>(pipe);

/// <summary>Чете редове от услугата, докато някой ги иска.</summary>
public class PipeLink<T> : IDisposable where T : class
{
    const int IdleMs = 8000;
    readonly CancellationTokenSource _stop = new();
    readonly string _pipe;
    volatile T? _last;
    long _used;

    public PipeLink(string pipe) { _pipe = pipe; _ = Task.Run(LoopAsync); }

    public T? Latest { get { Volatile.Write(ref _used, Environment.TickCount64); return _last; } }
    bool Wanted => Volatile.Read(ref _used) is > 0 and var u && Environment.TickCount64 - u < IdleMs;

    async Task LoopAsync()
    {
        try
        {
            while (true)
            {
                if (Wanted) await ReadAsync();
                _last = null;
                await Task.Delay(1000, _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    async Task ReadAsync()
    {
        try
        {
            await using var p = new NamedPipeClientStream(".", _pipe, PipeDirection.In, PipeOptions.Asynchronous, TokenImpersonationLevel.Anonymous);
            await p.ConnectAsync(500, _stop.Token);
            using var r = new StreamReader(p);
            while (Wanted)
            {
                using var late = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                late.CancelAfter(30_000);
                if (await r.ReadLineAsync(late.Token) is not { } line) return;
                _last = JsonSerializer.Deserialize<T>(line, HardwareReading.Json);
            }
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested) { }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or JsonException) { }
    }

    public void Dispose() { _stop.Cancel(); GC.SuppressFinalize(this); }
}
