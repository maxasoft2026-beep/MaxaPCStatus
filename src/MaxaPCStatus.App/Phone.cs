using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text.Json;
using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <param name="State">off, wait, on, none (няма Tailscale или не е свързан), failed.</param>
public sealed record PhoneState(string State, string? Url = null);

/// <summary>Достъп от телефона през Tailscale. Измерва само докато телефонът пита; минута след последното питане спира.</summary>
public sealed class Phone : IDisposable
{
    const int Port = 47816;
    static readonly string Tailscale = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Tailscale", "tailscale.exe");
    readonly Settings _settings;
    readonly Func<ShareState?> _computers;
    readonly Action<PhoneState> _changed;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly System.Threading.Timer _idle;
    PhoneServer? _server;
    Sensors? _sensors;
    ProcessSampler? _procs;
    List<ProcessRow> _rows = [];
    Readings _read = new();
    long _sampledAt, _askedAt;

    public PhoneState State { get; private set; } = new("wait");

    public Phone(Settings settings, Func<ShareState?> computers, Action<PhoneState> changed)
    {
        (_settings, _computers, _changed) = (settings, computers, changed);
        _idle = new(_ => Rest(), null, 30_000, 30_000);
        _ = Task.Run(StartAsync);
    }

    void Set(PhoneState s) { if (_stop.IsCancellationRequested || s == State) return; State = s; _changed(s); }

    /// <summary>Веднага след влизане в Windows Tailscale може още да не е свързан, затова се опитва пак всяка минута.</summary>
    async Task StartAsync()
    {
        try
        {
            while (true)
            {
                try { if (await TryAsync()) return; }
                catch (Exception e) when (e is IOException or SocketException or JsonException or InvalidOperationException or System.ComponentModel.Win32Exception or KeyNotFoundException)
                {
                    MainWindow.Log("Phone: " + e.Message);
                    Set(new("failed"));
                }
                await Task.Delay(TimeSpan.FromSeconds(60), _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    async Task<bool> TryAsync()
    {
        if (!File.Exists(Tailscale)) { Set(new("none")); return false; }
        var (code, text) = await RunAsync(_stop.Token, "status", "--json");
        if (code != 0) { Set(new("none")); return false; }
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        if (root.GetProperty("BackendState").GetString() != "Running") { Set(new("none")); return false; }
        var self = root.GetProperty("Self");
        string name = self.GetProperty("DNSName").GetString()!.TrimEnd('.'), owner = root.GetProperty("User").GetProperty(self.GetProperty("UserID").GetInt64().ToString()).GetProperty("LoginName").GetString() ?? "";
        string host = $"{name}:{Port}";
        _server?.Dispose();
        _server = new(Port, host, owner, Path.Combine(AppContext.BaseDirectory, "www"), ApiAsync);
        (code, text) = await RunAsync(_stop.Token, "serve", "--bg", "--https=" + Port, "http://127.0.0.1:" + Port);
        if (code != 0)
        {
            _server.Dispose();
            _server = null;
            MainWindow.Log("Phone, tailscale serve: " + text.Trim());
            Set(new("failed"));
            return false;
        }
        Set(new("on", $"https://{host}/"));
        return true;
    }

    static async Task<(int Code, string Text)> RunAsync(CancellationToken stop, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(Tailscale, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8 })!;
        var (o, e) = (p.StandardOutput.ReadToEndAsync(CancellationToken.None), p.StandardError.ReadToEndAsync(CancellationToken.None));
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        // Ако https не е разрешен в мрежата, командата чака човек; тогава се спира.
        try { await p.WaitForExitAsync(limit.Token); }
        catch (OperationCanceledException) { p.Kill(); if (stop.IsCancellationRequested) throw; return (-1, await o + await e); }
        string all = await o;
        return (p.ExitCode, p.ExitCode == 0 ? all : all + await e);
    }

    async Task<PhoneReply> ApiAsync(PhoneRequest r)
    {
        switch (r.Path)
        {
            case "/api/init":
                return Reply(new
                {
                    type = "init", settings = new { _settings.Language, _settings.CrashAt, _settings.CrashShow }, version = Store.Version.ToString(), installed = false, service = HardwareReading.CurrentService,
                    scenarios = Array.Empty<string>(), languages = Strings.Languages, page = "home", computer = Environment.MachineName, donate = Links.Donate(_settings.Language),
                });
            case "/api/data":
                var snap = await SnapAsync(r.Query.GetValueOrDefault("page") == "processes");
                return Reply(new { snap, share = new { type = "share", folder = _settings.Share.Length > 0 ? "on" : "", state = _computers() } });
            case "/api/box":
                bool crash = r.Query.GetValueOrDefault("crash") == "1";
                return Reply(new { type = "box", crash, rows = await Task.Run(() => BoxFile.Read(crash ? Recorder.Crash : Recorder.Now)) });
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
                await Task.Run(() => (_read, _rows) = (_sensors.Read(), _procs!.Sample()));
                _sampledAt = Environment.TickCount64;
            }
            return Evaluator.Build(_read, all ? _rows : MainWindow.Heaviest(_rows), null);
        }
        finally { _gate.Release(); }
    }

    void Rest()
    {
        if (Environment.TickCount64 - Volatile.Read(ref _askedAt) < 60_000 || !_gate.Wait(0)) return;
        try { _sensors?.Dispose(); (_sensors, _procs, _rows) = (null, null, []); }
        finally { _gate.Release(); }
    }

    /// <summary>Изключено от „Настройки“: маха и адреса от Tailscale.</summary>
    public void Forget()
    {
        Dispose();
        if (File.Exists(Tailscale)) _ = Task.Run(async () =>
        {
            try { await RunAsync(CancellationToken.None, "serve", "--https=" + Port, "off"); }
            catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { MainWindow.Log("Phone off: " + e.Message); }
        });
    }

    public void Dispose()
    {
        _stop.Cancel();
        _idle.Dispose();
        _server?.Dispose();
        if (_gate.Wait(2000)) { _sensors?.Dispose(); _sensors = null; }
    }
}
