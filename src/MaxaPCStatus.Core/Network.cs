using System.Buffers.Binary;
using System.ComponentModel;
using System.IO.Pipes;
using System.Text.Json;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace MaxaPCStatus.Core;

public enum NetState { Off, Asking, On, Denied, Failed }

/// <summary>
/// Скоростта по програми. Windows я дава само на администратор, затова мери отделен помощен процес, пуснат с разрешение
/// от потребителя. Той живее, докато е отворена програмата; не е услуга и не остава на компютъра.
/// </summary>
public sealed class NetMeter(Action<string> launch, Action<string>? log = null) : IDisposable
{
    readonly Lock _lock = new();
    Dictionary<int, (double Down, double Up)> _rates = [];
    long _at;
    NamedPipeServerStream? _pipe;
    volatile bool _disposed;
    volatile NetState _state;
    readonly HashSet<string> _viewers = [];

    public NetState State => _state;

    /// <summary>Байтове в секунда за всеки процес; null, когато не се мери.</summary>
    public IReadOnlyDictionary<int, (double Down, double Up)>? Rates
    {
        get
        {
            if (_state != NetState.On) return null;
            lock (_lock) return Environment.TickCount64 - _at < 4000 ? _rates : [];
        }
    }

    public async Task RunAsync(TimeSpan wait)
    {
        if (_disposed || _state is NetState.Asking or NetState.On) return;
        _state = NetState.Asking;
        string name = "MaxaPCStatus-" + Guid.NewGuid().ToString("N");
        try
        {
            await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            await Task.Run(() => launch(name));
            using (var limit = new CancellationTokenSource(wait)) await pipe.WaitForConnectionAsync(limit.Token);
            _pipe = pipe;
            using var reader = new StreamReader(pipe, leaveOpen: true);
            while (await reader.ReadLineAsync() is { } line) Accept(line);
            _state = _disposed ? NetState.Off : NetState.Failed;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { _state = NetState.Denied; }
        catch (Exception e) when (e is Win32Exception or IOException or OperationCanceledException or ObjectDisposedException or JsonException or InvalidOperationException)
        {
            log?.Invoke("NetMeter: " + e.Message);
            _state = _disposed ? NetState.Off : NetState.Failed;
        }
        finally { _pipe = null; }
    }

    void Accept(string line)
    {
        if (line.StartsWith('!')) { log?.Invoke("NetHelper: " + line); return; }
        var d = JsonSerializer.Deserialize<Dictionary<int, double[]>>(line) ?? [];
        lock (_lock)
        {
            _rates = d.Where(p => p.Value.Length == 2).ToDictionary(p => p.Key, p => (p.Value[0], p.Value[1]));
            _at = Environment.TickCount64;
        }
        _state = NetState.On;
    }

    /// <summary>Прозорецът и телефонът казват кога гледат. Когато никой не гледа, помощникът спира да слуша мрежата.</summary>
    public void Watch(string who, bool on)
    {
        lock (_viewers)
        {
            bool before = _viewers.Count > 0;
            if (on) _viewers.Add(who); else _viewers.Remove(who);
            if (_viewers.Count > 0 != before) Pause(before);
        }
    }

    void Pause(bool on)
    {
        if (_pipe is not { IsConnected: true } p) return;
        try { p.WriteAsync(new[] { on ? (byte)'p' : (byte)'r' }).AsTask().ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); }
        catch (Exception e) when (e is IOException or InvalidOperationException) { }
    }

    public void Dispose() { _disposed = true; try { _pipe?.Dispose(); } catch (IOException) { } }
}

/// <summary>Сборът на байтовете от събитията на Microsoft-Windows-Kernel-Network. Чете само броя, никога съдържанието.</summary>
public sealed class NetCounter
{
    readonly Dictionary<int, (long Down, long Up)> _sum = [];

    /// <summary>Събитие: PID (4 байта), размер (4), отсрещен адрес (4 за v4, 16 за v6), нашият адрес…</summary>
    public void Add(int id, ReadOnlySpan<byte> d)
    {
        bool up = id is 10 or 26 or 42 or 58, down = id is 11 or 27 or 43 or 59, v6 = id is 26 or 27 or 58 or 59;
        if (!up && !down || d.Length < (v6 ? 40 : 16)) return;
        // Разговор на програма със себе си или с друга на същия компютър не минава по мрежата.
        if (v6 ? d.Slice(8, 15).IndexOfAnyExcept((byte)0) < 0 && d[23] == 1 : d[8] == 127) return;
        int pid = BinaryPrimitives.ReadInt32LittleEndian(d);
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(d[4..]);
        lock (_sum)
        {
            _sum.TryGetValue(pid, out var s);
            _sum[pid] = up ? (s.Down, s.Up + size) : (s.Down + size, s.Up);
        }
    }

    public Dictionary<int, double[]> Take(double seconds)
    {
        lock (_sum)
        {
            var r = _sum.ToDictionary(p => p.Key, p => new[] { Math.Round(p.Value.Down / seconds), Math.Round(p.Value.Up / seconds) });
            _sum.Clear();
            return r;
        }
    }
}

/// <summary>Помощният процес с администраторски права. Само брои и праща числата обратно; спира, щом програмата се затвори.</summary>
public static class NetHelper
{
    static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");

    public static int Run(string pipeName)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(10_000);
        using var w = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        try
        {
            using var session = new TraceEventSession("MaxaPCStatus-Net") { StopOnDispose = true };
            var counter = new NetCounter();
            session.Source.AllEvents += e => { if (e.ProviderGuid == KernelNetwork) counter.Add((int)e.ID, e.EventData()); };
            void Listen() => session.EnableProvider(KernelNetwork, TraceEventLevel.Informational, 0x30);
            Listen();
            bool paused = false;
            long at = Environment.TickCount64;
            using var timer = new Timer(_ =>
            {
                if (Volatile.Read(ref paused)) return;
                long now = Environment.TickCount64;
                double sec = Math.Max(.2, (now - at) / 1000.0);
                at = now;
                try { w.WriteLine(JsonSerializer.Serialize(counter.Take(sec))); }
                catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { session.Stop(true); }
            }, null, 200, 1000);
            Task.Run(async () =>
            {
                var b = new byte[1];
                try
                {
                    while (await pipe.ReadAsync(b) == 1)
                        if (b[0] == 'p') { Volatile.Write(ref paused, true); session.DisableProvider(KernelNetwork); }
                        else { counter.Take(1); at = Environment.TickCount64; Listen(); Volatile.Write(ref paused, false); }
                }
                catch (Exception e) when (e is IOException or ObjectDisposedException) { }
                session.Stop(true);
            });
            session.Source.Process();
            return 0;
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Runtime.InteropServices.COMException or Win32Exception)
        {
            try { w.WriteLine("! " + e.Message.ReplaceLineEndings(" ")); } catch (IOException) { }
            return 2;
        }
    }
}
