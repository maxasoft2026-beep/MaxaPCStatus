using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace MaxaPCStatus.Core;

/// <summary>Едно измерване от услугата: карта (LUID) → натоварване и процеси.</summary>
public sealed record GpuTraceCard(long Luid, double Load, Dictionary<int, double> Processes);

/// <summary>
/// Смята колко време е била заета всяка част на картата: от пускането на задачата (или края на предишната) до нейния край.
/// Работи и при стари драйвери, за които Windows няма брояч.
/// </summary>
public sealed class GpuBusy
{
    readonly Dictionary<ulong, long> _cards = [];
    readonly Dictionary<ulong, (ulong Card, int Pid)> _devices = [];
    readonly Dictionary<ulong, (ulong Device, int Node)> _contexts = [];
    readonly Dictionary<(ulong Context, ulong Id), double> _open = [];
    readonly Dictionary<(ulong Card, int Node), double> _last = [];
    readonly Dictionary<(ulong Card, int Node, int Pid), double> _busy = [];
    readonly Lock _lock = new();

    public void Card(ulong card, long luid) { lock (_lock) _cards[card] = luid; }
    public void Device(ulong device, ulong card, int pid) { lock (_lock) _devices[device] = (card, pid); }
    public void DeviceGone(ulong device) { lock (_lock) _devices.Remove(device); }
    public void Context(ulong context, ulong device, int node) { lock (_lock) _contexts[context] = (device, node); }
    public void ContextGone(ulong context) { lock (_lock) _contexts.Remove(context); }
    public void Start(ulong context, ulong id, double ms) { lock (_lock) { if (_open.Count > 10_000) _open.Clear(); _open[(context, id)] = ms; } }

    public void Stop(ulong context, ulong id, double ms)
    {
        lock (_lock)
        {
            if (!_open.Remove((context, id), out double from) || !_contexts.TryGetValue(context, out var c) || !_devices.TryGetValue(c.Device, out var d)) return;
            var node = (d.Card, c.Node);
            double took = ms - Math.Max(from, _last.GetValueOrDefault(node));
            _last[node] = ms;
            if (took <= 0) return;
            var key = (d.Card, c.Node, d.Pid);
            _busy[key] = _busy.GetValueOrDefault(key) + took;
        }
    }

    /// <summary>Натоварването от предишното питане насам. Както в Task Manager – най-заетата част на картата.</summary>
    public List<GpuTraceCard> Take(double ms)
    {
        lock (_lock)
        {
            double P(double v) => Math.Round(Math.Clamp(100 * v / ms, 0, 100), 1);
            var r = _cards.Select(c =>
            {
                var mine = _busy.Where(b => b.Key.Card == c.Key).ToList();
                return new GpuTraceCard(c.Value, mine.Count == 0 ? 0 : P(mine.GroupBy(b => b.Key.Node).Max(g => g.Sum(b => b.Value))),
                    mine.GroupBy(b => b.Key.Pid).ToDictionary(g => g.Key, g => P(g.Max(b => b.Value))));
            }).ToList();
            _busy.Clear();
            return r;
        }
    }
}

/// <summary>Слуша Windows само докато някой гледа. Иска администратор, затова работи в услугата.</summary>
public sealed class GpuTrace : IDisposable
{
    static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    readonly TraceEventSession _session;
    readonly GpuBusy _busy = new();
    long _at = Environment.TickCount64;

    public GpuTrace()
    {
        _session = new TraceEventSession("MaxaPCStatus-Gpu") { StopOnDispose = true };
        _session.Source.Dynamic.All += On;
        // Само картите, устройствата и началото и краят на всяка задача.
        var o = new TraceEventProviderOptions { EventIDsToEnable = [26, 27, 28, 29, 30, 31, 32, 110, 175, 176] };
        _session.EnableProvider(DxgKrnl, TraceEventLevel.Informational, 0x801, o);
        _session.CaptureState(DxgKrnl, 0x801);
        new Thread(() => { try { _session.Source.Process(); } catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { } }) { IsBackground = true, Name = "gpu" }.Start();
    }

    void On(TraceEvent e)
    {
        if (e.ProviderGuid != DxgKrnl) return;
        ulong U(string n) => Convert.ToUInt64(e.PayloadByName(n) ?? 0UL);
        switch ((int)e.ID)
        {
            case 110: _busy.Card(U("pDxgAdapter"), (long)U("AdapterLuid")); break;
            case 27 or 29: _busy.Device(U("hDevice"), U("pDxgAdapter"), (int)U("hProcessId")); break;
            case 28: _busy.DeviceGone(U("hDevice")); break;
            case 30 or 32: _busy.Context(U("hContext"), U("hDevice"), (int)U("NodeOrdinal")); break;
            case 31: _busy.ContextGone(U("hContext")); break;
            case 175: _busy.Start(U("hContext"), U("uliSubmissionId"), e.TimeStampRelativeMSec); break;
            case 176: _busy.Stop(U("hContext"), U("uliCompletionId"), e.TimeStampRelativeMSec); break;
        }
    }

    public List<GpuTraceCard> Take()
    {
        long now = Environment.TickCount64, was = Interlocked.Exchange(ref _at, now);
        return _busy.Take(Math.Max(200, now - was));
    }

    public void Dispose() => _session.Dispose();
}
