using System.Diagnostics.Eventing.Reader;
using System.IO;
using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <summary>Черната кутия: на 10 секунди записва натоварването и кой товари. Температурите взима наготово от следенето, веднъж в минута.</summary>
public sealed class Recorder : IDisposable
{
    public static string Now => Watcher.Path("cherna-kutiya.bin");
    /// <summary>Записът отпреди последното внезапно спиране.</summary>
    public static string Crash => Watcher.Path("cherna-kutiya-spirane.bin");
    readonly CancellationTokenSource _stop = new();
    readonly Task _loop;

    /// <param name="known">Последното внезапно спиране, което вече е обработено.</param>
    /// <param name="crashed">Ново внезапно спиране: кога компютърът е тръгнал пак и кога е последният запис преди това.</param>
    public Recorder(Func<(double? Cpu, double? Gpu)> temps, long known, Action<long, long?> crashed) => _loop = Task.Run(() => LoopAsync(temps, known, crashed));

    async Task LoopAsync(Func<(double? Cpu, double? Gpu)> temps, long known, Action<long, long?> crashed)
    {
        try
        {
            Directory.CreateDirectory(Store.Dir);
            if (LastCrash() is { } boot && boot.ToUnixTimeSeconds() > known) crashed(boot.ToUnixTimeSeconds(), BoxFile.Keep(Now, Crash, boot));
            using var file = new BoxFile(Now);
            var sampler = new BoxSampler();
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(BoxFile.StepSeconds));
            do
            {
                var (cpu, gpu) = temps();
                if (sampler.Next(DateTimeOffset.UtcNow, cpu, gpu) is { } r) file.Write(r);
            }
            while (await timer.WaitForNextTickAsync(_stop.Token));
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MainWindow.Log("Black box: " + e.Message); }
    }

    /// <summary>
    /// Записът за екрана. span – колко секунди назад от end; 0 – от включването на компютъра (или целият чужд файл). end 0 – до сега.
    /// n се връща същото, за да не се покаже закъснял отговор.
    /// </summary>
    public static object Box(string src, long span, long end, long n, string? file = null)
    {
        const long week = BoxFile.Slots * BoxFile.StepSeconds;
        string path = src switch { "crash" => Crash, "file" when file is not null => file, _ => Now };
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), first = 0;
        if (src != "last") (first, now) = BoxFile.Info(path) is { } i ? (i.First, i.Last) : (0, 0);
        long to = end > 0 ? Math.Min(end, now) : now;
        long from = span > 0 ? to - Math.Min(span, week) : Math.Max(src == "last" ? Boot : first, to - week);
        var v = BoxFile.View(path, from, to);
        return new { type = "box", n, src, span, end, v.From, v.To, v.Step, v.Rows };
    }

    static long _boot;
    /// <summary>Кога е включен компютърът. При „Бързо стартиране“ часовникът на Windows продължава от предишния път, затова се пита дневникът.</summary>
    static long Boot => _boot != 0 ? _boot : _boot = LastBoot() ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Environment.TickCount64 / 1000;

    static long? LastBoot() => LastEvent("*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and EventID=27]] and *[EventData[Data[@Name='BootType']!='2']]")?.ToUnixTimeSeconds();

    /// <summary>Windows записва събитие 41, когато тръгне, без преди това да е бил изключен както трябва. Чете се и без администратор.</summary>
    static DateTimeOffset? LastCrash() => LastEvent("*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41]]");

    static DateTimeOffset? LastEvent(string query)
    {
        try
        {
            using var log = new EventLogReader(new EventLogQuery("System", PathType.LogName, query) { ReverseDirection = true });
            using var e = log.ReadEvent();
            return e?.TimeCreated is { } t ? new DateTimeOffset(t) : null;
        }
        catch (Exception e) when (e is EventLogException or UnauthorizedAccessException) { MainWindow.Log("Event log: " + e.Message); return null; }
    }

    public void Dispose() => _stop.Cancel();

    /// <summary>Изключена черна кутия: спира и изтрива записаното.</summary>
    public static async void Forget(Recorder? r)
    {
        if (r is not null) { r.Dispose(); await r._loop; }
        try { File.Delete(Now); File.Delete(Crash); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MainWindow.Log("Black box: " + e.Message); }
    }
}
