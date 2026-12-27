using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MaxaPCStatus.Core;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MaxaPCStatus.App;

public sealed class MainWindow : Window
{
    const string Host = "maxapcstatus.example";
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int attr, ref int v, int size);

    readonly Options _opt;
    readonly Updater _updater;
    readonly Settings _settings;
    /// <summary>Потребителят е сменил настройка.</summary>
    public event Action? SettingsChanged;
    /// <summary>Натиснато е „Покажи пробно известие“.</summary>
    public event Action? NoticeTried;
    /// <summary>Натиснато е „Махни“ за друг компютър.</summary>
    public event Action<string>? ComputerRemoved;
    /// <summary>Включен или изключен е достъпът от телефона.</summary>
    public event Action? PhoneChanged;
    /// <summary>Натиснат е бутонът за това, което липсва за телефона.</summary>
    public event Action? PhoneFix;
    ShareState? _computers;
    PhoneState _phone = new("off");
    readonly WebView2 _web = new() { DefaultBackgroundColor = System.Drawing.Color.FromArgb(3, 5, 18) };
    readonly Sensors _sensors = new(Store.Installed ? Watcher.Path("ogledala.json") : null);
    readonly ProcessSampler _procs = new();
    readonly NetMeter _net;
    /// <summary>Помощният процес за мрежата иска разрешение от Windows. Общ е за прозореца и за телефона.</summary>
    internal static NetMeter NewMeter() => new(pipe => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--mrezha " + pipe) { UseShellExecute = true, Verb = "runas" })?.Dispose(), Log);
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly System.Threading.Timer _timer;
    string? _scenario;
    volatile string _page = "home";
    readonly OtherPcs? _others;
    /// <summary>Другият компютър, който се гледа; null – този.</summary>
    volatile string? _other;
    int _asking;
    long _askedAt;
    /// <summary>Отвореният от потребителя запис на черна кутия.</summary>
    string? _boxFile;
    volatile bool _awake;
    bool _gone;
    (long Cpu, long At) _mark;
    TaskCompletionSource<JsonElement>? _shown, _woke;

    public MainWindow(Options opt, Updater updater, Settings settings, NetMeter net, OtherPcs? others = null)
    {
        _others = others;
        _net = net;
        _opt = opt;
        _updater = updater;
        _settings = settings;
        _scenario = opt.Scenario;
        Title = Strings.Text("app.title");
        Background = new SolidColorBrush(Color.FromRgb(3, 5, 18));
        var area = SystemParameters.WorkArea;
        Width = Math.Min(1360, area.Width);
        Height = Math.Min(820, area.Height);
        MinWidth = 420; MinHeight = 480;
        if (opt.Size?.Split('x') is [var w, var h] && int.TryParse(w, out int pw) && int.TryParse(h, out int ph)) { Width = pw; Height = ph; }
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (opt.Probe) { ShowInTaskbar = false; ShowActivated = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -32000; }
        Content = _web;
        _timer = new(_ => Tick());
        SourceInitialized += (_, _) => Dark(true);
        Loaded += async (_, _) => await StartAsync();
        StateChanged += async (_, _) => await VisibilityAsync(WindowState != WindowState.Minimized);
        Closed += (_, _) => { _gone = true; _awake = false; _timer.Dispose(); _gate.Wait(2000); _net.Watch("window", false); _web.Dispose(); _sensors.Dispose(); };
    }

    /// <summary>Заглавната лента и фонът под екрана следват темата.</summary>
    void Dark(bool dark)
    {
        int on = dark ? 1 : 0;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref on, 4);
        var c = dark ? Color.FromRgb(3, 5, 18) : Color.FromRgb(243, 246, 252);
        Background = new SolidColorBrush(c);
        _web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
    }

    async Task StartAsync()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Store.Dir, "webview"));
            for (int i = 0; ; i++)
                try { await _web.EnsureCoreWebView2Async(env); break; }
                // Папката още се държи от предишно пускане, което не е затворило докрай.
                catch (COMException e) when (e.HResult == unchecked((int)0x800700AA) && i < 8) { await Task.Delay(1000); }
        }
        // Затворен, докато още се зарежда: няма какво да се показва и не е грешка.
        catch (Exception) when (_gone) { return; }
        catch (WebView2RuntimeNotFoundException)
        {
            if (!_opt.Probe) MessageBox.Show(Strings.Text("err.webview"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            Close();
            return;
        }
        if (_gone) return;
        var core = _web.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "www"), CoreWebView2HostResourceAccessKind.Deny);
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith($"https://{Host}/", StringComparison.Ordinal);
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.WebMessageReceived += (_, e) => OnMessage(e.WebMessageAsJson);
        core.ProcessFailed += (_, e) =>
        {
            Log($"ProcessFailed {e.ProcessFailedKind} {e.Reason}");
            if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) return;
            _awake = false;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            if (_opt is { Measure: false, Shots: null, Probe: false }) MessageBox.Show(Strings.Text("err.browser"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            Application.Current.Shutdown(1);
        };
        core.Navigate($"https://{Host}/index.html");
    }

    /// <summary>Отворен ли е екранът „Компютри“.</summary>
    public bool Looking => _awake && _page == "computers";

    /// <summary>Отваря страница от менюто; ако екранът още се зарежда, започва направо с нея.</summary>
    public void ShowPage(string page) { _page = page; Send(new { type = "page", page }); }

    /// <summary>Редът след внезапно спиране.</summary>
    public void ShowCrash() { if (_other is null) Send(new { type = "crash", at = _settings.CrashAt, show = _settings.CrashShow }); }

    /// <summary>Другите компютри от общата папка; null – още няма вести.</summary>
    public void ShowComputers(ShareState? s) { _computers = s; Send(new { type = "share", folder = _settings.Share, state = s }); }

    public void ShowPhone(PhoneState s) { _phone = s; Send(new { type = "phone", state = s }); }

    void ChooseFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = Strings.Text("share.choose") };
        if (Directory.Exists(_settings.Share)) d.InitialDirectory = _settings.Share;
        if (d.ShowDialog(this) != true || d.FolderName == _settings.Share) return;
        ChangeShare(d.FolderName);
    }

    void ChangeShare(string folder)
    {
        _settings.Share = folder;
        Store.Save(_settings);
        ShowComputers(null);
        SettingsChanged?.Invoke();
    }

    void Send(object o)
    {
        if (!_gone && _web.CoreWebView2 is { } c) c.PostWebMessageAsJson(JsonSerializer.Serialize(o, Json));
    }

    async void OnMessage(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var m = doc.RootElement;
        switch (m.GetProperty("type").GetString())
        {
            case "ready":
                _other = null; // екранът се зарежда наново и винаги започва с този компютър
                Send(new { type = "init", settings = _settings, version = Store.Version.ToString(), installed = Store.Installed, service = HardwareReading.CurrentService, scenarios = TestScenarios.All, languages = Strings.Languages, gpuMoved = GpuChoice.Names(_settings.GpuMoved), gpuPrefs = GpuChoice.Prefs(), netOn = _settings.NetDrives, nas = _settings.NasKeys.Keys, page = _page, auto = _opt.Measure || _opt.Shots != null });
                if (_opt.Shots != null) (_settings.Share, _computers) = ("X:\\", TestScenarios.Computers(DateTimeOffset.UtcNow));
                ShowComputers(_computers);
                ShowPhone(_phone);
                _awake = true;
                _net.Watch("window", true);
                await PrimeAsync();
                _timer.Change(400, 1000);
                if (_opt.Shots is { } dir) await ShotsAsync(dir);
                else if (_opt.Probe) await ProbeAsync();
                if (_opt.Measure) { await Task.Delay(1500); Send(new { type = "measure", only = _opt.Only?.Split(',') }); }
                break;
            case "page": _page = m.GetProperty("page").GetString() ?? "home"; _ = Task.Run(Tick); break;
            case "settings":
                _settings.View = m.GetProperty("view").GetString() ?? _settings.View;
                _settings.Motion = m.GetProperty("motion").GetString() ?? _settings.Motion;
                _settings.Theme = m.GetProperty("theme").GetString() is ("dark" or "light") and var theme ? theme : "system";
                _settings.NetUnit = m.GetProperty("netUnit").GetString() == "byte" ? "byte" : "bit";
                _settings.Tray = m.GetProperty("tray").GetBoolean();
                _settings.Warn = m.GetProperty("warn").GetBoolean();
                bool box = m.GetProperty("box").GetBoolean(), boxChanged = box != _settings.Box;
                _settings.Box = box;
                Store.Save(_settings);
                SettingsChanged?.Invoke();
                if (boxChanged) { Store.Save(_settings); ShowCrash(); }
                break;
            case "dark": Dark(m.GetProperty("on").GetBoolean()); break;
            case "box": await BoxAsync(m.GetProperty("src").GetString() ?? "", m.GetProperty("span").GetInt64(), m.GetProperty("end").GetInt64(), m.GetProperty("n").GetInt64()); break;
            case "boxInfo": Send(new { type = "boxInfo", info = await Task.Run(() => BoxFile.Info(Recorder.Now)) }); break;
            case "boxOpen": await OpenBoxAsync(); break;
            case "boxSave": await SaveBoxAsync(); break;
            case "pcs": Send(new { type = "pcs", self = Environment.MachineName, list = _others is null ? [] : await _others.ListAsync() }); break;
            case "pc": await LookAtAsync(m.GetProperty("id").GetString()); break;
            case "crashSeen": _settings.CrashShow = false; Store.Save(_settings); break;
            case "language":
                if (m.GetProperty("id").GetString() is not { } lang || !Strings.Languages.ContainsKey(lang)) break;
                Strings.Use(_settings.Language = lang);
                Store.Save(_settings);
                Title = Strings.Text("app.title");
                SettingsChanged?.Invoke();
                _web.CoreWebView2.Reload(); // екранът се зарежда наново на новия език и пак праща „ready“
                break;
            case "shareChoose": ChooseFolder(); break;
            case "shareOff": ChangeShare(""); break;
            case "pcRemove": ComputerRemoved?.Invoke(m.GetProperty("id").GetString() ?? ""); break;
            case "phone": _settings.Phone = m.GetProperty("on").GetBoolean(); Store.Save(_settings); PhoneChanged?.Invoke(); break;
            case "phoneFix": PhoneFix?.Invoke(); break;
            case "phoneCopy":
                try { if (_phone is { State: "on", Url: { } url }) Clipboard.SetText(url); }
                catch (COMException e) { Log("Clipboard: " + e.Message); }
                break;
            case "notice": NoticeTried?.Invoke(); break;
            case "driver": if (Links.Driver(m.GetProperty("id").GetString() ?? "") is { } site) Links.Open(site); break;
            case "gpuMove": GpuMove(m.GetProperty("name").GetString() ?? "", m.GetProperty("pref").GetInt32()); break;
            case "netOn": _settings.NetDrives = m.GetProperty("on").GetBoolean(); NetSaved(""); break;
            case "netAdd": NetSaved(NetChoice.Add(_settings, m.GetProperty("path").GetString() ?? "")); break;
            case "netRemove": _settings.NetPaths.RemoveAll(p => p.Equals(m.GetProperty("path").GetString(), StringComparison.OrdinalIgnoreCase)); NetSaved("removed"); break;
            case "nasOn": NetSaved(NetChoice.Nas(_settings, m.GetProperty("host").GetString() ?? "", (m.GetProperty("key").GetString() ?? "").Trim())); break;
            case "nasOff": _settings.NasKeys.Remove(m.GetProperty("host").GetString() ?? ""); NetSaved("nasOff"); break;
            case "donate": Links.Open(Links.Donate(_settings.Language)); break;
            case "stop": await StopAsync(m.Clone()); break;
            case "update": Send(new { type = "update", result = await _updater.CheckAsync(byHand: true), version = _updater.Ready?.Version }); break;
            case "hwInstall": Send(new { type = "hw", ok = await InstallServiceAsync() }); break;
            case "netStart": await _net.RunAsync(TimeSpan.FromSeconds(20)); break;
            case "scenario":
                var id = m.GetProperty("id").GetString();
                _scenario = TestScenarios.All.Contains(id) ? id : null;
                _ = Task.Run(Tick);
                break;
            case "mBegin": _mark = (_procs.Tree(Environment.ProcessId).Cpu, Stopwatch.GetTimestamp()); break;
            case "mEnd": Send(Usage()); break;
            case "report": await ReportAsync(m.Clone()); break;
            case "shown": _shown?.TrySetResult(m.Clone()); break;
            case "woke": _woke?.TrySetResult(m.Clone()); break;
            case "log": Log(m.GetProperty("text").GetString() ?? ""); break;
        }
    }

    /// <summary>Екранът показва друг компютър или пак този. Другият се само гледа: спирането на програми важи винаги за този.</summary>
    async Task LookAtAsync(string? id)
    {
        _other = string.IsNullOrEmpty(id) ? null : id;
        _askedAt = 0;
        if (_other is not { } pc) { ShowCrash(); _ = Task.Run(Tick); return; }
        long at = 0;
        if (await _others!.AskAsync(pc, "/api/init") is { } text)
            try { using var doc = JsonDocument.Parse(text); at = doc.RootElement.GetProperty("settings").GetProperty("crashAt").GetInt64(); }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        if (_other != pc) return;
        Send(new { type = "crash", at, show = false });
        await OtherTickAsync(pc);
    }

    async Task OtherTickAsync(string pc)
    {
        if (Environment.TickCount64 - _askedAt < 1900 || Interlocked.Exchange(ref _asking, 1) == 1) return;
        _askedAt = Environment.TickCount64;
        try
        {
            var text = await _others!.AskAsync(pc, "/api/data", [new("page", _page)]);
            if (!_awake || _other != pc) return;
            JsonNode? data = null;
            try { data = text is null ? null : JsonNode.Parse(text); }
            catch (JsonException) { }
            Send(data is JsonObject o ? new { type = "data", pc, snap = o["snap"], net = o["net"] } : new { type = "lost", on = true });
        }
        catch (Exception e) when (e is InvalidOperationException or COMException) { Log("Other: " + e.Message); }
        finally { Volatile.Write(ref _asking, 0); }
    }

    async Task BoxAsync(string src, long span, long end, long n)
    {
        if (_other is { } pc && src != "file")
        {
            var text = await _others!.AskAsync(pc, "/api/box", [new("src", src), new("span", $"{span}"), new("end", $"{end}"), new("n", $"{n}")]);
            if (text is not null && _other == pc) _web.CoreWebView2?.PostWebMessageAsJson(text);
            return;
        }
        var file = _boxFile;
        Send(await Task.Run(() => Recorder.Box(src, span, end, n, file)));
    }

    const string BoxFilter = "MaxaPCStatus (*.bin)|*.bin";

    /// <summary>Запазен запис, от този или от друг компютър. Само се чете.</summary>
    async Task OpenBoxAsync()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = BoxFilter };
        if (d.ShowDialog(this) != true) return;
        var info = await Task.Run(() => BoxFile.Info(d.FileName));
        if (info is not null) _boxFile = d.FileName;
        Send(new { type = "boxFile", name = Path.GetFileName(d.FileName), info });
    }

    async Task SaveBoxAsync()
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = BoxFilter, FileName = $"MaxaPCStatus_{Environment.MachineName}_{DateTime.Now:yyyy-MM-dd_HH-mm}.bin" };
        if (d.ShowDialog(this) != true || string.Equals(d.FileName, Recorder.Now, StringComparison.OrdinalIgnoreCase)) return;
        bool ok = await Task.Run(() =>
        {
            try
            {
                using var from = new FileStream(Recorder.Now, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var to = File.Create(d.FileName);
                from.CopyTo(to);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("Black box: " + e.Message); return false; }
        });
        Send(new { type = "boxSaved", ok, name = Path.GetFileName(d.FileName) });
    }

    /// <summary>Спира или забавя програма. Процесите се търсят наново по име и време на пускане, а не се вярва само на номерата от екрана.</summary>
    async Task StopAsync(JsonElement m)
    {
        string name = m.GetProperty("name").GetString() ?? "", id = m.GetProperty("action").GetString() ?? "";
        if (!Enum.TryParse<StopAction>(id, true, out var action)) return;
        var list = _procs.Pick(name, m.GetProperty("pids").EnumerateArray().Select(x => x.GetInt32()));
        var r = list is null ? StopResult.Guarded : list.Count == 0 ? StopResult.Gone
            : m.GetProperty("admin").GetBoolean() ? await ProcessHelper.AskAdminAsync(action, list)
            : await Task.Run(() => ProcessControl.Run(action, list));
        Send(new { type = "stopped", action = id, name, pids = m.GetProperty("pids"), result = r });
        _ = Task.Run(Tick);
    }

    void NetSaved(string result)
    {
        Store.Save(_settings);
        NetChoice.Apply(_settings);
        Send(NetChoice.State(_settings, result));
    }

    /// <summary>Казва на Windows на коя видеокарта да пуска програмата следващия път, или връща каквото е било (-1).</summary>
    void GpuMove(string name, int pref)
    {
        string r;
        try { r = pref >= 0 ? GpuChoice.Move(name, pref, _settings.GpuMoved) : GpuChoice.Restore(name, _settings.GpuMoved); }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException) { Log("Gpu choice: " + e.Message); r = "failed"; }
        if (r is "moved" or "restored") Store.Save(_settings);
        Send(new { type = "gpuMoved", name, result = r, list = GpuChoice.Names(_settings.GpuMoved), prefs = GpuChoice.Prefs() });
    }

    /// <summary>Услугата и драйверът се инсталират отделно, защото само за тях Windows иска администратор.</summary>
    static async Task<bool> InstallServiceAsync()
    {
        try
        {
            var setup = Path.Combine(AppContext.BaseDirectory, "usluga", "MaxaPCStatus-Service-Setup.exe");
            using var p = Process.Start(new ProcessStartInfo(setup, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = true, Verb = "runas" });
            if (p is null) return false;
            await p.WaitForExitAsync();
            if (p.ExitCode != 0) Log($"Service setup: exit code {p.ExitCode}");
            return p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception e) { Log("Service setup: " + e.Message); return false; }
    }

    /// <summary>Проба след обновяване: екранът се зарежда скрито и чак тогава версията се приема за добра.</summary>
    async Task ProbeAsync()
    {
        await Task.Delay(1000);
        _shown = new();
        Send(new { type = "show", view = "neon", page = "home" });
        try { await _shown.Task.WaitAsync(TimeSpan.FromSeconds(40)); _updater.MarkStarted(); }
        catch (TimeoutException) { Log("Probe: no screen"); }
        Close();
    }

    object Usage()
    {
        var (cpu, mem, count) = _procs.Tree(Environment.ProcessId);
        double sec = Stopwatch.GetElapsedTime(_mark.At).TotalSeconds;
        return new { type = "usage", cpu = (cpu - _mark.Cpu) / 1e7 / sec / Environment.ProcessorCount * 100, mem, count };
    }

    /// <summary>Първо четене, от което се смята разликата. Минава през същия ключ като Tick – списъкът не се чете от две места наведнъж.</summary>
    async Task PrimeAsync()
    {
        await _gate.WaitAsync();
        try { await Task.Run(() => { _sensors.Read(); _procs.Sample(); }); }
        finally { _gate.Release(); }
    }

    void Tick()
    {
        // Екранът приема съобщения само от своята нишка, а часовникът работи в друга.
        if (_awake && _other is { } pc) { Dispatcher.BeginInvoke(() => OtherTickAsync(pc)); return; }
        if (!_awake || !_gate.Wait(0)) return;
        try
        {
            var read = _sensors.Read();
            var rows = WithLoad(_procs.Sample(), _sensors.GpuByProcess, _net.Rates);
            read = GpuCards.WithPrograms(read, rows);
            if (_page != "processes")
                rows = Heaviest(rows);
            var sc = _scenario;
            var snap = Evaluator.Build(TestScenarios.Apply(read, sc), rows, sc);
            Dispatcher.BeginInvoke(() => { if (_awake && _other is null) Send(new { type = "data", snap, net = _net.State }); });
        }
        catch (Exception e) when (e is InvalidOperationException or IOException) { Log(e.ToString()); }
        finally { _gate.Release(); }
    }

    /// <summary>Началният екран показва само първите по процесор, памет, видеокарта, дискове или мрежа.</summary>
    internal static List<ProcessRow> Heaviest(List<ProcessRow> rows)
    {
        var all = rows.GroupBy(p => p.Name).Select(g => new ProcessRow(g.Key, g.First().Exe, 0, g.Count(), g.Sum(x => x.Cpu), g.Sum(x => x.Memory), g.Sum(x => x.Io), false, g.Sum(x => x.NetDown), g.Sum(x => x.NetUp), Gpu: Math.Min(100, g.Sum(x => x.Gpu)))).ToList();
        return [.. all.OrderByDescending(p => p.Cpu).Take(8).Union(all.OrderByDescending(p => p.Memory).Take(8)).Union(all.Where(p => p.Gpu > 0).OrderByDescending(p => p.Gpu).Take(8)).Union(all.Where(p => p.Io > 0).OrderByDescending(p => p.Io).Take(8)).Union(all.Where(p => p.NetDown + p.NetUp > 0).OrderByDescending(p => p.NetDown + p.NetUp).Take(8))];
    }

    /// <summary>Добавя видеокартата и, ако се мери, мрежата.</summary>
    internal static List<ProcessRow> WithLoad(List<ProcessRow> rows, IReadOnlyDictionary<int, double> gpu, IReadOnlyDictionary<int, (double Down, double Up)>? net)
    {
        if (gpu.Count > 0) rows = rows.Select(r => gpu.TryGetValue(r.Pid, out double v) ? r with { Gpu = v } : r).ToList();
        return net is null ? rows : WithNet(rows, net);
    }

    static List<ProcessRow> WithNet(List<ProcessRow> rows, IReadOnlyDictionary<int, (double Down, double Up)> rates)
    {
        var known = rows.Select(r => r.Pid).ToHashSet();
        var list = rows.Select(r => rates.TryGetValue(r.Pid, out var v) ? r with { NetDown = v.Down, NetUp = v.Up } : r).ToList();
        // Процеси, които са се затворили между двете четения.
        var gone = rates.Where(p => !known.Contains(p.Key)).ToList();
        if (gone.Sum(p => p.Value.Down + p.Value.Up) > 0)
            list.Add(new(Strings.Text("net.other"), "", 0, gone.Count, 0, 0, 0, true, gone.Sum(p => p.Value.Down), gone.Sum(p => p.Value.Up)));
        return list;
    }

    /// <summary>Минимизиран прозорец: спира рисуването, спира измерванията и приспива браузърната част.</summary>
    async Task VisibilityAsync(bool on)
    {
        if (_web.CoreWebView2 is not { } core || on == _awake) return;
        _awake = on;
        _net.Watch("window", on);
        if (on)
        {
            _web.Visibility = Visibility.Visible;
            Send(new { type = "visible", on = true });
            await PrimeAsync();
            _timer.Change(300, 1000);
            return;
        }
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        Send(new { type = "visible", on = false });
        await Task.Delay(150);
        if (_awake) return;
        _web.Visibility = Visibility.Hidden;
        try { await core.TrySuspendAsync(); }
        catch (Exception e) when (e is COMException or InvalidOperationException) { Log("Suspend: " + e.Message); }
    }

    async Task ReportAsync(JsonElement m)
    {
        // Последен ред: минимизиран прозорец.
        var old = WindowState;
        WindowState = WindowState.Minimized;
        await Task.Delay(3000);
        _mark = (_procs.Tree(Environment.ProcessId).Cpu, Stopwatch.GetTimestamp());
        await Task.Delay(6000);
        var u = JsonSerializer.SerializeToElement(Usage(), Json);
        _woke = new();
        WindowState = old;
        var woke = await _woke.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var dir = Path.Combine(Store.Dir, "izmervaniya");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{Environment.MachineName}_{DateTime.Now:yyyy-MM-dd_HHmmss}.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new
        {
            computer = Environment.MachineName, date = DateTime.Now, gpu = m.GetProperty("gpu"), size = m.GetProperty("size"), rows = m.GetProperty("rows"),
            minimized = new { cpu = u.GetProperty("cpu"), mem = u.GetProperty("mem"), frames = woke.GetProperty("frames") },
        }, new JsonSerializerOptions(Json) { WriteIndented = true }), Encoding.UTF8);
        Send(new { type = "reported", path, minimized = new { cpu = u.GetProperty("cpu"), mem = u.GetProperty("mem"), frames = woke.GetProperty("frames") } });
        if (_opt.Measure) Close();
    }

    async Task ShotsAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        await Task.Delay(1500);
        string[] views = ["plain", "neon", "reactor", "eye", "cosmos", "portal", "tunnel"];
        string[] pages = ["disks", "gpus", "processes", "past", "computers", "settings", "help"];
        foreach (var v in _opt.Only?.Split(',') ?? views) await (pages.Contains(v) ? Shot("neon", v, "page_" + v) : Shot(v, "home", v));
        if (_opt.Only is null) foreach (var p in pages) await Shot("neon", p, "page_" + p);
        Close();

        async Task Shot(string view, string page, string name)
        {
            _shown = new();
            Send(new { type = "show", view, page });
            await _shown.Task.WaitAsync(TimeSpan.FromSeconds(60));
            await Task.Delay(2600);
            await using var f = File.Create(Path.Combine(dir, name + ".png"));
            await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
        }
    }

    internal static void Log(string s)
    {
        try { Directory.CreateDirectory(Store.Dir); File.AppendAllText(Path.Combine(Store.Dir, "dnevnik.txt"), $"{DateTime.Now:s} {s}\n"); }
        catch (IOException) { }
    }
}
