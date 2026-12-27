using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using MaxaPCStatus.Core;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MaxaPCStatus.App;

/// <summary>Държи само едно пускане на програмата от една и съща папка.</summary>
public sealed class SingleInstance : IDisposable
{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    readonly Mutex _mutex;
    readonly EventWaitHandle _show, _end;
    RegisteredWaitHandle? _wait, _waitEnd;

    SingleInstance(Mutex m, EventWaitHandle show, EventWaitHandle end) => (_mutex, _show, _end) = (m, show, end);

    static string Id => @"Local\MaxaPCStatus-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppContext.BaseDirectory.ToUpperInvariant())))[..16];

    /// <summary>null, ако програмата вече работи; тогава тя си показва прозореца.</summary>
    public static SingleInstance? Take(bool show)
    {
        string id = Id;
        var e = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show");
        var m = new Mutex(true, id, out bool mine);
        if (mine) return new(m, e, new(false, EventResetMode.AutoReset, id + "-end"));
        if (show) { AllowSetForegroundWindow(-1); e.Set(); }
        m.Dispose(); e.Dispose();
        return null;
    }

    public void OnShow(Action a) => _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => a(), null, Timeout.Infinite, false);

    /// <summary>Казва на работещата програма от тази папка да се затвори. Вика го деинсталаторът.</summary>
    public static void AskToEnd()
    {
        if (!EventWaitHandle.TryOpenExisting(Id + "-end", out var e)) return;
        e.Set();
        e.Dispose();
    }

    public void OnEnd(Action a) => _waitEnd = ThreadPool.RegisterWaitForSingleObject(_end, (_, _) => a(), null, Timeout.Infinite, true);

    public void Dispose() { _wait?.Unregister(null); _waitEnd?.Unregister(null); _show.Dispose(); _end.Dispose(); _mutex.Dispose(); }
}

/// <summary>
/// Иконата до часовника. Прозорецът се създава чак при натискане и се маха изцяло при затваряне; дотогава работи само лекото следене (Watcher).
/// Тук е и тихото обновяване: веднъж на ден, инсталира се само когато прозорецът е затворен.
/// </summary>
public sealed class Tray : IDisposable
{
    public const string Background = "--fon";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly Application _app;
    readonly Updater _updater;
    readonly Settings _settings = Store.Load();
    readonly Forms.NotifyIcon _icon;
    MainWindow? _window;
    Watcher? _watcher;
    Recorder? _recorder;
    Phone? _phone;
    NetMeter _net = MainWindow.NewMeter();
    readonly OtherPcs _others = new(MaxaPCStatus.App.Phone.PeersAsync);
    readonly System.Drawing.Icon _calm = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!, _alarm;
    bool _bad;
    bool _windowsEnds;

    bool Stays => Store.Installed && _settings.Tray;

    public Tray(Application app, Updater updater, SingleInstance one, bool open)
    {
        NetChoice.Apply(_settings);
        (_app, _updater) = (app, updater);
        _alarm = WithDot(_calm);
        _icon = new() { Text = Strings.Text("app.title"), Icon = _calm, Visible = Stays };
        Menu();
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Open(); };
        _icon.BalloonTipClicked += (_, _) => Open();
        _icon.BalloonTipShown += (_, _) => MainWindow.Log("Notification shown");
        app.SessionEnding += (_, _) => { _windowsEnds = true; _watcher?.Leave(SharedStatus.Off); };
        one.OnShow(() => app.Dispatcher.BeginInvoke(Open));
        one.OnEnd(() => app.Dispatcher.BeginInvoke(EndForUninstall));
        app.Startup += (_, _) =>
        {
            if (open || !Stays) Open();
            if (Store.Installed) _ = UpdatesAsync();
            Watch();
            OnPhone();
        };
    }

    void Menu()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Strings.Text("tray.open"), null, (_, _) => Open());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Strings.Text("tray.exit"), null, (_, _) => Exit());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Strings.Text("nav.help"), null, (_, _) => { Open(); _window?.ShowPage("help"); });
        menu.Items.Add("❤ " + Strings.Text("donate"), null, (_, _) => Links.Open(Links.Donate(_settings.Language)));
        var old = _icon.ContextMenuStrip;
        _icon.ContextMenuStrip = menu;
        old?.Dispose();
    }

    /// <summary>Пуска или спира следенето според настройките.</summary>
    void Watch()
    {
        if (Stays && _settings.Box) _recorder ??= new(() => _watcher?.Temps ?? default, _settings.CrashBoot, (boot, last) => _app.Dispatcher.BeginInvoke(() => Crashed(boot, last)));
        else if (_settings.Box) { _recorder?.Dispose(); _recorder = null; }
        else { Recorder.Forget(_recorder); _recorder = null; (_settings.CrashAt, _settings.CrashShow) = (0, false); }
        if (_settings.Share.Length == 0) _computers = null;
        if (Stays && (_settings.Warn || _settings.Share.Length > 0))
        {
            if (_watcher is null)
            {
                _watcher = new(() => _app.Dispatcher.Invoke(() => _window is { WindowState: not WindowState.Minimized }), (all, due) => _app.Dispatcher.BeginInvoke(() => Found(all, due)),
                s => _app.Dispatcher.BeginInvoke(() => Shared(s)), _settings.Share, () => _window?.Looking == true || _phone?.Looking == true);
                if (_window is not null) _watcher.CheckNow(); // току-що е включено от „Настройки“
            }
            else _watcher.Share(_settings.Share);
            if (!_settings.Warn) Mark([]);
            return;
        }
        // Изключено споделяне маха файла; изключена икона само казва, че този компютър вече няма да се обажда.
        if (_settings.Share.Length == 0) _watcher?.Share(""); else _watcher?.Leave(SharedStatus.Off);
        _watcher?.Dispose();
        _watcher = null;
        Mark([]);
    }

    volatile ShareState? _computers;

    /// <summary>Пуска или спира достъпа от телефона според настройките.</summary>
    void OnPhone()
    {
        if (_settings.Phone) _phone ??= new(_settings, () => _computers, _others, _net, s => _app.Dispatcher.BeginInvoke(() => { if (_phone is not null) _window?.ShowPhone(s); }));
        else { _phone?.Forget(); _phone = null; }
        _window?.ShowPhone(_phone?.State ?? new("off"));
    }

    void Shared(ShareState s)
    {
        if (_settings.Share.Length == 0) return;
        _computers = s;
        _window?.ShowComputers(s);
    }

    void Crashed(long boot, long? last)
    {
        _settings.CrashBoot = boot;
        if (last is { } at) (_settings.CrashAt, _settings.CrashShow) = (at, true);
        Store.Save(_settings);
        _window?.ShowCrash();
    }

    void Found(IReadOnlyList<Problem> all, IReadOnlyList<Problem> due)
    {
        if (_watcher is null || !_settings.Warn) return;
        Mark(all);
        if (due.Count == 0) return;
        string title = TitleOf(due[0]), text = Strings.Text(due[0].Key + ".advice", due[0].Args);
        if (due.Count > 1) text += "\n" + Strings.Text("andMore", new() { ["n"] = due.Count - 1 });
        Notify(title, text);
    }

    static string TitleOf(Problem p) => (p.Computer is null ? "" : p.Computer + ": ") + Strings.Text(p.Key, p.Args);

    void Notify(string title, string text) => _icon.ShowBalloonTip(15000, Cut(title, 62), Cut(text, 250), Forms.ToolTipIcon.Warning);

    /// <summary>Пробно известие от „Настройки“, за да се види, че Windows го показва.</summary>
    void TryNotice() => Notify(Strings.Text("watch.sample"), Strings.Text("watch.sampleText"));

    static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)] + "…";

    /// <summary>Червена точка върху иконата и името на проблема при посочване.</summary>
    void Mark(IReadOnlyList<Problem> all)
    {
        var worst = all.FirstOrDefault(p => !p.Notice);
        _icon.Text = Cut(worst is null ? Strings.Text("app.title") : Strings.Text("app.title") + "\n" + TitleOf(worst), 120);
        if (_bad == worst is not null) return;
        _bad = !_bad;
        _icon.Icon = _bad ? _alarm : _calm;
    }

    static System.Drawing.Icon WithDot(System.Drawing.Icon icon)
    {
        using var b = icon.ToBitmap();
        using (var g = System.Drawing.Graphics.FromImage(b))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float d = b.Width * .5f;
            g.FillEllipse(System.Drawing.Brushes.White, b.Width - d - 1, b.Height - d - 1, d, d);
            g.FillEllipse(System.Drawing.Brushes.Red, b.Width - d + 1, b.Height - d + 1, d - 4, d - 4);
        }
        return System.Drawing.Icon.FromHandle(b.GetHicon()); // живее до края на програмата
    }

    void Open()
    {
        if (_window is null)
        {
            _window = new(new Options(false, null, null, null, null, false), _updater, _settings, _net, _others);
            _window.SettingsChanged += Apply;
            _window.NoticeTried += TryNotice;
            _window.ComputerRemoved += id => _watcher?.Remove(id);
            _window.PhoneChanged += OnPhone;
            _window.PhoneFix += () => _phone?.Fix();
            _window.ShowComputers(_computers);
            _window.ShowPhone(_phone?.State ?? new("off"));
            _window.Closed += (_, _) => { _window = null; OnClosed(); };
            _window.Show();
        }
        if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    void OnClosed()
    {
        if (_windowsEnds || _app.Dispatcher.HasShutdownStarted) return;
        if (!Stays) { Exit(); return; }
        // Разрешението за мрежата важи, докато някой може да я гледа: прозорецът или телефонът.
        if (_phone is null) { _net.Dispose(); _net = MainWindow.NewMeter(); }
        if (Update()) return;
        if (!_settings.TrayHint)
        {
            _settings.TrayHint = true;
            Store.Save(_settings);
            _icon.ShowBalloonTip(8000, Strings.Text("app.title"), Strings.Text("tray.hint"), Forms.ToolTipIcon.Info);
        }
        // Връща паметта на прозореца, докато програмата стои до часовника.
        _app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, () => GC.Collect());
    }

    /// <summary>Инсталира свалената версия и пак застава до часовника.</summary>
    bool Update()
    {
        if (_window is not null || !_updater.Apply(reopen: Background)) return false;
        Quit();
        return true;
    }

    /// <summary>Като „Изход“, но без да слага чакащо обновление: програмата се маха.</summary>
    void EndForUninstall()
    {
        if (_window is { } w) { _window = null; w.Close(); }
        Quit();
    }

    void Exit()
    {
        if (_window is { } w) { _window = null; w.Close(); }
        if (Store.Installed) _updater.Apply(reopen: null);
        Quit();
    }

    void Quit() { _phone?.Dispose(); _phone = null; _net.Dispose(); _watcher?.Leave(SharedStatus.Off); _watcher?.Dispose(); _watcher = null; _icon.Visible = false; _app.Shutdown(); }

    void Apply()
    {
        Menu();
        Watch();
        if (!Store.Installed || _icon.Visible == _settings.Tray) return;
        _icon.Visible = _settings.Tray;
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (_settings.Tray) k.SetValue(UpdatePackage.App, $"\"{Environment.ProcessPath}\" {Background}");
            else k.DeleteValue(UpdatePackage.App, false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.IO.IOException or System.Security.SecurityException) { MainWindow.Log("Autostart: " + e.Message); }
    }

    async Task UpdatesAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(15));
        while (true)
        {
            if (await Task.Run(() => _updater.CheckAsync(byHand: false)) == UpdateResult.Ready && Stays && Update()) return;
            await Task.Delay(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(Random.Shared.Next(-120, 121)));
        }
    }

    public void Dispose() { _phone?.Dispose(); _recorder?.Dispose(); _watcher?.Dispose(); _icon.Visible = false; _icon.Dispose(); }
}
