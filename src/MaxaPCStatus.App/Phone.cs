using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <param name="State">off, wait, install (няма Tailscale), login (не е свързан), https (не е разрешен), on, failed.</param>
/// <param name="Url">Адресът за телефона; при https – страницата за разрешението.</param>
public sealed record PhoneState(string State, string? Url = null, string[]? Code = null);

/// <summary>Достъп от телефона през Tailscale. Измерва само докато телефонът пита; минута след последното питане спира.</summary>
public sealed class Phone : IDisposable
{
    const int Port = 47816;
    static readonly string Tailscale = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe");
    readonly Settings _settings;
    readonly Func<ShareState?> _computers;
    readonly OtherPcs _others;
    readonly NetMeter _net;
    readonly Action<PhoneState> _changed;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly System.Threading.Timer _idle;
    PhoneServer? _server;
    string _host = "", _owner = "";
    Sensors? _sensors;
    ProcessSampler? _procs;
    List<ProcessRow> _rows = [];
    Readings _read = new();
    long _sampledAt, _askedAt, _lookedAt = -60_000;

    /// <summary>Гледа ли телефонът екрана „Компютри“.</summary>
    public bool Looking => Environment.TickCount64 - Volatile.Read(ref _lookedAt) < 10_000;

    public PhoneState State { get; private set; } = new("wait");

    public Phone(Settings settings, Func<ShareState?> computers, OtherPcs others, NetMeter net, Action<PhoneState> changed)
    {
        (_settings, _computers, _others, _net, _changed) = (settings, computers, others, net, changed);
        _idle = new(_ => Rest(), null, 30_000, 30_000);
        _ = Task.Run(LoopAsync);
    }

    void Set(PhoneState s) { if (_stop.IsCancellationRequested || s == State) return; State = s; _changed(s); }

    /// <summary>
    /// Докато нещо липсва, пита често, за да продължи сам, щом потребителят го оправи. Когато работи, проверява на пет минути:
    /// името на компютъра или потребителят в Tailscale може да се сменят.
    /// </summary>
    async Task LoopAsync()
    {
        try
        {
            while (true)
            {
                try { Set(await TryAsync()); }
                catch (Exception e) when (e is IOException or SocketException or JsonException or InvalidOperationException or System.ComponentModel.Win32Exception or KeyNotFoundException)
                {
                    MainWindow.Log("Phone: " + e.Message);
                    CloseServer();
                    Set(new("failed"));
                }
                await Task.Delay(TimeSpan.FromSeconds(State.State switch { "on" => 300, "failed" => 60, _ => 12 }), _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    void CloseServer() { _server?.Dispose(); (_server, _host, _owner) = (null, "", ""); }

    async Task<PhoneState> TryAsync()
    {
        if (!File.Exists(Tailscale)) { CloseServer(); return new("install"); }
        var (code, text) = await RunAsync(30, _stop.Token, "status", "--json");
        if (code != 0 || TailscaleStatus.Parse(text) is not { } me) { CloseServer(); return new("login"); }
        string host = $"{me.Name}:{Port}";
        if (_server is not null && host == _host && me.Owner == _owner) return State;
        CloseServer();
        _server = new(Port, host, me.Owner, Path.Combine(AppContext.BaseDirectory, "www"), ApiAsync);
        (_host, _owner) = (host, me.Owner);
        // Първият път Tailscale може да поиска разрешение за https: показва адрес и чака човек.
        (code, text) = await RunAsync(me.Https ? 30 : 8, _stop.Token, "serve", "--bg", "--https=" + Port, "http://127.0.0.1:" + Port);
        if (code == 0) return new("on", $"https://{host}/", Code($"https://{host}/"));
        CloseServer();
        if (!me.Https) return new("https", TailscaleStatus.ConsentLink(text));
        MainWindow.Log("Phone, tailscale serve: " + text.Trim());
        return new("failed");
    }

    /// <summary>QR кодът на редове от 0 и 1, с белия ръб.</summary>
    static string[] Code(string url)
    {
        using var q = QRCoder.QRCodeGenerator.GenerateQrCode(url, QRCoder.QRCodeGenerator.ECCLevel.M);
        return [.. q.ModuleMatrix.Select(r => string.Concat(r.Cast<bool>().Select(b => b ? '1' : '0')))];
    }

    /// <summary>Бутонът за това, което липсва.</summary>
    public void Fix()
    {
        switch (State.State)
        {
            case "install": Links.Open("https://tailscale.com/download/windows"); break;
            case "login": Links.Open(Path.Combine(Path.GetDirectoryName(Tailscale)!, "tailscale-ipn.exe")); break;
            case "https" when State.Url is { } url: Links.Open(url); break;
        }
    }

    static async Task<(int Code, string Text)> RunAsync(int seconds, CancellationToken stop, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Tailscale, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8 })!;
        var (o, e) = (p.StandardOutput.ReadToEndAsync(CancellationToken.None), p.StandardError.ReadToEndAsync(CancellationToken.None));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(seconds));
        try { await p.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException) { p.Kill(); if (stop.IsCancellationRequested) throw; return (-1, await o + await e); }
        string all = await o;
        return (p.ExitCode, p.ExitCode == 0 ? all : all + await e);
    }

    /// <summary>Другите компютри на потребителя в Tailscale.</summary>
    internal static async Task<IReadOnlyList<Peer>> PeersAsync()
    {
        if (!File.Exists(Tailscale)) return [];
        try { return await RunAsync(15, CancellationToken.None, "status", "--json") is (0, var text) ? Peer.Parse(text) : []; }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or System.ComponentModel.Win32Exception or KeyNotFoundException) { MainWindow.Log("Peers: " + e.Message); return []; }
    }

    object ShareNow() => new { type = "share", folder = _settings.Share.Length > 0 ? "on" : "", state = _computers() };

    /// <summary>Телефонът гледа друг компютър през този. Списъкът „Компютри“ си остава от този.</summary>
    async Task<PhoneReply> OtherAsync(string pc, PhoneRequest r)
    {
        if (r.Path is not ("/api/init" or "/api/data" or "/api/box")) return PhoneReply.NotFound;
        if (await _others.AskAsync(pc, r.Path, r.Query.Where(q => q.Key != "pc")) is not { } text) return PhoneReply.NoAnswer;
        if (r.Path != "/api/data") return PhoneReply.Json(text);
        try
        {
            if (JsonNode.Parse(text) is not JsonObject o) return PhoneReply.NoAnswer;
            o["share"] = JsonSerializer.SerializeToNode(ShareNow(), MainWindow.Json);
            return PhoneReply.Json(o.ToJsonString(MainWindow.Json));
        }
        catch (JsonException) { return PhoneReply.NoAnswer; }
    }

    async Task<PhoneReply> ApiAsync(PhoneRequest r)
    {
        if (r.Query.GetValueOrDefault("pc") is { Length: > 0 } pc) return await OtherAsync(pc, r);
        switch (r.Path)
        {
            case "/api/init":
                return Reply(new
                {
                    type = "init", settings = new { _settings.Language, _settings.CrashAt, _settings.CrashShow }, version = Store.Version.ToString(), installed = false, service = HardwareReading.CurrentService,
                    scenarios = Array.Empty<string>(), languages = Strings.Languages, page = "home", computer = Environment.MachineName, donate = Links.Donate(_settings.Language),
                });
            case "/api/data":
                if (r.Query.GetValueOrDefault("page") == "computers") Volatile.Write(ref _lookedAt, Environment.TickCount64);
                var snap = await SnapAsync(r.Query.GetValueOrDefault("page") == "processes");
                return Reply(new { snap, net = _net.State, share = ShareNow() });
            case "/api/pcs": return Reply(new { type = "pcs", self = Environment.MachineName, list = await _others.ListAsync() });
            case "/api/box":
                long N(string k) => long.TryParse(r.Query.GetValueOrDefault(k), out long v) ? v : 0;
                return Reply(await Task.Run(() => Recorder.Box(r.Query.GetValueOrDefault("src") == "crash" ? "crash" : "last", N("span"), N("end"), N("n"))));
            default: return PhoneReply.NotFound;
        }
    }

    static PhoneReply Reply(object o) => PhoneReply.Json(JsonSerializer.Serialize(o, MainWindow.Json));

    /// <summary>Два телефона или бързо сменяне на екрана не карат компютъра да мери по-често от веднъж в секунда.</summary>
    async Task<Snapshot> SnapAsync(bool all)
    {
        await _gate.WaitAsync(_stop.Token);
        try
        {
            Volatile.Write(ref _askedAt, Environment.TickCount64);
            _net.Watch("phone", true);
            if (_sensors is null)
            {
                _sensors = new(Store.Installed ? Watcher.Path("ogledala.json") : null);
                _procs = new();
                await Task.Run(() => { _sensors.Read(); _procs.Sample(); });
                await Task.Delay(700, _stop.Token); // натоварването е разлика между две четения
                _sampledAt = 0;
            }
            if (_sampledAt == 0 || Environment.TickCount64 - _sampledAt >= 900)
            {
                await Task.Run(() => { _read = _sensors.Read(); _rows = MainWindow.WithLoad(_procs!.Sample(), _sensors.GpuByProcess, _net.Rates); _read = GpuCards.WithPrograms(_read, _rows); });
                _sampledAt = Environment.TickCount64;
            }
            return Evaluator.Build(_read, all ? _rows : MainWindow.Heaviest(_rows), null);
        }
        finally { _gate.Release(); }
    }

    void Rest()
    {
        if (Environment.TickCount64 - Volatile.Read(ref _askedAt) < 60_000 || !_gate.Wait(0)) return;
        try { _net.Watch("phone", false); _sensors?.Dispose(); (_sensors, _procs, _rows) = (null, null, []); }
        finally { _gate.Release(); }
    }

    /// <summary>Изключено от „Настройки“: маха и адреса от Tailscale.</summary>
    public void Forget()
    {
        Dispose();
        if (File.Exists(Tailscale)) _ = Task.Run(async () =>
        {
            try { await RunAsync(30, CancellationToken.None, "serve", "--https=" + Port, "off"); }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { MainWindow.Log("Phone off: " + e.Message); }
        });
    }

    public void Dispose()
    {
        _stop.Cancel();
        _net.Watch("phone", false);
        _idle.Dispose();
        _server?.Dispose();
        if (_gate.Wait(2000)) { _sensors?.Dispose(); _sensors = null; }
    }
}
