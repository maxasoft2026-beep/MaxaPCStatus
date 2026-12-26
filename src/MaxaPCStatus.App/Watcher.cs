using System.Net.NetworkInformation;
using MaxaPCStatus.Core;
using Microsoft.Win32;

namespace MaxaPCStatus.App;

/// <summary>
/// Следи компютъра, докато виждаш само иконата до часовника: веднъж в минута чете само това, от което може да излезе предупреждение.
/// Не рисува и не брои процеси. Когато големият екран е отворен, мълчи, защото проблемът вече е пред очите.
/// Ако е избрана обща папка, пак тук се записва състоянието и се четат другите компютри.
/// </summary>
public sealed class Watcher : IDisposable
{
    readonly Sensors _sensors;
    readonly Alerts _alerts, _others;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _now = new(0, 1);
    readonly Func<bool> _screenOpen;
    readonly Action<IReadOnlyList<Problem>, IReadOnlyList<Problem>> _found;
    readonly Action<ShareState> _shared;
    static readonly string Id = SharedFolder.IdOf(MachineGuid());
    readonly SharedBoard _board = new(Id);
    volatile SharedFolder? _folder;
    readonly Func<bool> _looking;
    volatile ShareState? _last;
    readonly LoadMeter _load = new();
    Task<(ShareHealth Health, IReadOnlyList<SharedStatus> All)>? _exchange;

    /// <param name="screenOpen">Вижда ли се големият екран.</param>
    /// <param name="found">Всички проблеми сега и тези, за които трябва да излезе известие.</param>
    /// <param name="shared">Състоянието на компютрите в общата папка.</param>
    /// <param name="looking">Гледа ли някой „Компютри“ през този компютър.</param>
    public Watcher(Func<bool> screenOpen, Action<IReadOnlyList<Problem>, IReadOnlyList<Problem>> found, Action<ShareState> shared, string folder, Func<bool> looking)
    {
        _looking = looking;
        (_screenOpen, _found, _shared) = (screenOpen, found, shared);
        _sensors = new(Path("ogledala.json"), 900_000);
        _alerts = new(Path("izvestiya.json"));
        _others = new(Path("izvestiya-drugi.json"));
        _folder = Open(folder);
        SystemEvents.PowerModeChanged += OnPower;
        _ = Task.Run(LoopAsync);
        _ = Task.Run(LiveAsync);
    }

    internal static string Path(string file) => System.IO.Path.Combine(Store.Dir, file);

    /// <summary>Последните температури, най-много отпреди две минути.</summary>
    public (double? Cpu, double? Gpu) Temps => Environment.TickCount64 - Volatile.Read(ref _tempsAt) < 120_000 ? (_cpuTemp, _gpuTemp) : default;
    long _tempsAt = -120_000;
    double? _cpuTemp, _gpuTemp;

    static string MachineGuid()
    {
        try { if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) is string { Length: > 0 } g) return g; }
        catch (Exception e) when (e is System.Security.SecurityException or System.IO.IOException) { }
        return Environment.MachineName;
    }

    static SharedFolder? Open(string folder) => folder.Length > 0 ? new(folder, Id, Environment.MachineName, Strings.Has) : null;

    /// <summary>Сменя общата папка; празно – спира споделянето и маха файла на този компютър от старата.</summary>
    public void Share(string folder)
    {
        var old = _folder;
        if ((old?.Folder ?? "") == folder) return;
        _folder = Open(folder);
        if (old is not null) _ = Task.Run(old.Forget);
        CheckNow();
    }

    /// <summary>Маха замлъкнал компютър от списъка.</summary>
    public void Remove(string id)
    {
        if (_folder is { } f) _ = Task.Run(() => { f.Remove(id); CheckNow(); });
    }

    /// <summary>Проверява веднага, вместо да чака следващата минута.</summary>
    public void CheckNow() { try { _now.Release(); } catch (Exception e) when (e is SemaphoreFullException or ObjectDisposedException) { } }

    /// <summary>Казва на другите, че компютърът се изключва или заспива нормално. Не чака повече от секунда и половина.</summary>
    public void Leave(string state)
    {
        if (_folder is { } f) Task.Run(() => f.Leave(state)).Wait(1500);
    }

    void OnPower(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) Leave(SharedStatus.Sleep);
        else if (e.Mode == PowerModes.Resume && _folder is { } f) _ = Task.Run(() => { f.Back(); Volatile.Write(ref _woke, true); CheckNow(); });
    }
    bool _woke;

    async Task LoopAsync()
    {
        try
        {
            // Веднага след влизане Windows още зарежда; дисковете и услугата може да не са готови.
            await _now.WaitAsync(TimeSpan.FromSeconds(60), _stop.Token);
            while (true)
            {
                try { await CheckAsync(); }
                catch (Exception e) when (e is not OperationCanceledException) { MainWindow.Log("Watch: " + e.Message); }
                await _now.WaitAsync(TimeSpan.FromSeconds(60), _stop.Token);
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// Докато някой гледа „Компютри“, всички пишат натоварването си на пет секунди. Иначе тук само се поглежда дали има такъв.
    /// Папка в мрежата може да увисне: следващият поглед чака предишния да свърши.
    /// </summary>
    async Task LiveAsync()
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            while (await timer.WaitForNextTickAsync(_stop.Token))
            {
                if (_folder is not { } folder) continue;
                try
                {
                    bool looking = _looking();
                    if (await Task.Run(() => folder.Live(looking, _load.Read, DateTimeOffset.UtcNow)) is { } all && _last is { Health: not ShareHealth.NoFolder } last && folder == _folder)
                        _shared(_last = last.With(all));
                }
                catch (Exception e) when (e is not OperationCanceledException) { MainWindow.Log("Live: " + e.Message); }
            }
        }
        catch (OperationCanceledException) { }
    }

    async Task CheckAsync()
    {
        // Услугата отговаря след секунда-две. Само при горещ процесор гледа по-дълго, за да не сметне кратък връх за прегряване.
        Readings r = _sensors.ReadHealth();
        for (int i = 1; i < 25 && (!_sensors.DisksReady || r.Service is null && i < 4 || r.CpuTemp >= Evaluator.CpuTempCritical && !r.CpuTempSustained); i++)
        {
            await Task.Delay(1000, _stop.Token);
            r = _sensors.ReadHealth();
        }
        (_cpuTemp, _gpuTemp) = (r.CpuTemp, r.GpuTemp);
        Volatile.Write(ref _tempsAt, Environment.TickCount64);
        var now = DateTime.UtcNow;
        var all = Evaluator.FindProblems(r);
        bool open = _screenOpen();
        var due = New(_alerts, all, now, open);
        var others = await OthersAsync(r, all);
        _found([.. all, .. others], [.. due, .. New(_others, others, now, open)]);
    }

    static IReadOnlyList<Problem> New(Alerts alerts, IReadOnlyList<Problem> all, DateTime now, bool open)
    {
        var due = alerts.Next(all, now);
        alerts.Told(open ? all : due, now);
        return open ? [] : due;
    }

    /// <summary>Записва състоянието на този компютър и чете останалите. Папка в мрежата може да увисне, затова се чака най-много 15 секунди.</summary>
    async Task<IReadOnlyList<Problem>> OthersAsync(Readings r, IReadOnlyList<Problem> mine)
    {
        if (_folder is not { } folder) { _board.Reset(); return []; }
        var (cpu, memory) = _sensors.ReadLoad();
        if (cpu is null or 0) { await Task.Delay(1000, _stop.Token); (cpu, memory) = _sensors.ReadLoad(); } // първото питане няма с какво да се сравни
        var me = SharedStatus.From(Id, Environment.MachineName, Store.Version.ToString(), DateTimeOffset.UtcNow, r, cpu, memory, mine);
        (ShareHealth Health, IReadOnlyList<SharedStatus> All) got = (ShareHealth.NoFolder, []);
        if (_exchange is null or { IsCompleted: true }) _exchange = Task.Run(() => folder.Exchange(me));
        try { got = await _exchange.WaitAsync(TimeSpan.FromSeconds(15), _stop.Token); }
        catch (TimeoutException) { }
        if (folder != _folder) return [];
        // Без папка или мрежа, както и веднага след заспиване, мълчанието на другите не значи нищо.
        if (got.Health == ShareHealth.NoFolder || Volatile.Read(ref _woke) || !NetworkInterface.GetIsNetworkAvailable()) { _board.Reset(); Volatile.Write(ref _woke, false); }
        var (computers, problems) = _board.Update(got.All, DateTimeOffset.UtcNow);
        _shared(_last = new(got.Health, computers));
        return problems;
    }

    public void Dispose() { SystemEvents.PowerModeChanged -= OnPower; _stop.Cancel(); _sensors.Dispose(); }
}
