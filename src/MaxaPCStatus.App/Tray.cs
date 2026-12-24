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
    readonly EventWaitHandle _show;
    RegisteredWaitHandle? _wait;

    SingleInstance(Mutex m, EventWaitHandle e) => (_mutex, _show) = (m, e);

    /// <summary>null, ако програмата вече работи; тогава тя си показва прозореца.</summary>
    public static SingleInstance? Take(bool show)
    {
        string id = @"Local\MaxaPCStatus-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppContext.BaseDirectory.ToUpperInvariant())))[..16];
        var e = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-show");
        var m = new Mutex(true, id, out bool mine);
        if (mine) return new(m, e);
        if (show) { AllowSetForegroundWindow(-1); e.Set(); }
        m.Dispose(); e.Dispose();
        return null;
    }

    public void OnShow(Action a) => _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => a(), null, Timeout.Infinite, false);

    public void Dispose() { _wait?.Unregister(null); _show.Dispose(); _mutex.Dispose(); }
}

/// <summary>
/// Иконата до часовника. Прозорецът се създава чак при натискане и се маха изцяло при затваряне, затова дотогава нищо не се мери и рисува.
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
    bool _windowsEnds;

    bool Stays => Store.Installed && _settings.Tray;

    public Tray(Application app, Updater updater, SingleInstance one, bool open)
    {
        (_app, _updater) = (app, updater);
        _icon = new() { Text = Strings.Text("app.title"), Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!), Visible = Stays };
        Menu();
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Open(); };
        _icon.BalloonTipClicked += (_, _) => Open();
        app.SessionEnding += (_, _) => _windowsEnds = true;
        one.OnShow(() => app.Dispatcher.BeginInvoke(Open));
        app.Startup += (_, _) =>
        {
            if (open || !Stays) Open();
            if (Store.Installed) _ = UpdatesAsync();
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

    void Open()
    {
        if (_window is null)
        {
            _window = new(new Options(false, null, null, null, null, false), _updater, _settings);
            _window.SettingsChanged += Apply;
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

    void Exit()
    {
        if (_window is { } w) { _window = null; w.Close(); }
        if (Store.Installed) _updater.Apply(reopen: null);
        Quit();
    }

    void Quit() { _icon.Visible = false; _app.Shutdown(); }

    void Apply()
    {
        Menu();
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

    public void Dispose() { _icon.Visible = false; _icon.Dispose(); }
}
