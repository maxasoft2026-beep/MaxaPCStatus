using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <summary>
/// Следи компютъра, докато виждаш само иконата до часовника: веднъж в минута чете само това, от което може да излезе предупреждение.
/// Не рисува и не брои процеси. Когато големият екран е отворен, мълчи, защото проблемът вече е пред очите.
/// </summary>
public sealed class Watcher : IDisposable
{
    readonly Sensors _sensors;
    readonly Alerts _alerts;
    readonly CancellationTokenSource _stop = new();
    readonly Func<bool> _screenOpen;
    readonly Action<IReadOnlyList<Problem>, IReadOnlyList<Problem>> _found;

    /// <param name="screenOpen">Вижда ли се големият екран.</param>
    /// <param name="found">Всички проблеми сега и тези, за които трябва да излезе известие.</param>
    public Watcher(Func<bool> screenOpen, Action<IReadOnlyList<Problem>, IReadOnlyList<Problem>> found)
    {
        (_screenOpen, _found) = (screenOpen, found);
        _sensors = new(Path("ogledala.json"), 900_000);
        _alerts = new(Path("izvestiya.json"));
        _ = Task.Run(LoopAsync);
    }

    internal static string Path(string file) => System.IO.Path.Combine(Store.Dir, file);

    /// <summary>Последните температури, най-много отпреди две минути.</summary>
    public (double? Cpu, double? Gpu) Temps => Environment.TickCount64 - Volatile.Read(ref _tempsAt) < 120_000 ? (_cpuTemp, _gpuTemp) : default;
    long _tempsAt = -120_000;
    double? _cpuTemp, _gpuTemp;

    async Task LoopAsync()
    {
        try
        {
            // Веднага след влизане Windows още зарежда; дисковете и услугата може да не са готови.
            await Task.Delay(TimeSpan.FromSeconds(60), _stop.Token);
            while (true)
            {
                try { await CheckAsync(); }
                catch (Exception e) when (e is not OperationCanceledException) { MainWindow.Log("Watch: " + e.Message); }
                await Task.Delay(TimeSpan.FromSeconds(60), _stop.Token);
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
        var due = _alerts.Next(all, now);
        if (_screenOpen()) { _alerts.Told(all, now); due = []; }
        else _alerts.Told(due, now);
        _found(all, due);
    }

    public void Dispose() { _stop.Cancel(); _sensors.Dispose(); }
}
