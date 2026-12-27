using System.IO;
using System.Text.Json;
using System.Windows;
using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <summary>--izmeri: мери всички видове и излиза. --snimki ПАПКА: снима екраните и излиза. --ezik КОД: на този език, без да се записва. --problem ИМЕ: старт с тестов проблем. --razmer ШxВ. --samo видове,със,запетая: мери или снима само тях. --fon: тръгва само до часовника. --probvai: тръгва скрито, отбелязва, че работи, и излиза (след обновяване).</summary>
public sealed record Options(bool Measure, string? Shots, string? Scenario, string? Size, string? Only, bool Probe, string? Language = null)
{
    public static Options Parse(string[] a)
    {
        string? Val(string n) => Array.IndexOf(a, n) is >= 0 and var i && i + 1 < a.Length ? a[i + 1] : null;
        var s = Val("--problem");
        return new(a.Contains("--izmeri"), Val("--snimki"), TestScenarios.All.Contains(s) ? s : null, Val("--razmer"), Val("--samo"), a.Contains("--probvai"), Val("--ezik"));
    }
}

public sealed class Settings
{
    /// <summary>Един от Strings.Languages.</summary>
    public string Language { get; set; } = "";
    /// <summary>Какво е избрано последно в инсталатора; нов избор там сменя езика на програмата.</summary>
    public string SetupLanguage { get; set; } = "";
    public string View { get; set; } = "plain";
    public string Motion { get; set; } = "auto";
    /// <summary>system – като Windows, dark или light.</summary>
    public string Theme { get; set; } = "dark";
    /// <summary>bit – Мбит/с, byte – МБ/с.</summary>
    public string NetUnit { get; set; } = "bit";
    /// <summary>Тръгва с Windows и стои до часовника. Инсталаторът търси точно тези думи във файла.</summary>
    public bool Tray { get; set; } = true;
    public bool TrayHint { get; set; }
    /// <summary>Известие от Windows при проблем, докато големият екран е затворен.</summary>
    public bool Warn { get; set; } = true;
    /// <summary>Черна кутия: помни последната седмица.</summary>
    public bool Box { get; set; } = true;
    /// <summary>Общата папка с другите компютри; празно – изключено.</summary>
    public string Share { get; set; } = "";
    /// <summary>Мапнатите дискове и мрежовите папки в екрана „Дискове“.</summary>
    public bool NetDrives { get; set; } = true;
    /// <summary>Папки без буква, добавени от потребителя.</summary>
    public List<string> NetPaths { get; set; } = [];
    /// <summary>NAS, чиито температура и RAID се четат: устройство → думата за SNMP, заключена за този потребител на Windows.</summary>
    public Dictionary<string, string> NasKeys { get; set; } = [];
    /// <summary>Програми, пратени на другата видеокарта от тук: път → какво е било преди (празно – нищо).</summary>
    public Dictionary<string, string> GpuMoved { get; set; } = [];
    /// <summary>Екранът се вижда и от телефона през Tailscale.</summary>
    public bool Phone { get; set; }
    /// <summary>Последното обработено внезапно спиране: кога компютърът е тръгнал пак.</summary>
    public long CrashBoot { get; set; }
    /// <summary>Последният запис преди него; 0 – няма.</summary>
    public long CrashAt { get; set; }
    /// <summary>Редът на началния екран още не е затворен.</summary>
    public bool CrashShow { get; set; }
}

public static class Store
{
    /// <summary>Инсталирана ли е, или се пуска от папка. Само инсталираната се обновява сама.</summary>
    public static bool Installed { get; } = File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));
    /// <summary>Пусната от папка, програмата пази всичко до себе си, за да се маха само с изтриване на папката.</summary>
    public static string Dir { get; } = Environment.GetEnvironmentVariable("MAXAPCSTATUS_DATA") is { Length: > 0 } d ? d
        : Installed ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MaxaPCStatus")
        : Path.Combine(AppContext.BaseDirectory, "danni");
    public static Version Version { get; } = UpdatePackage.ParseVersion(typeof(Store).Assembly.GetName().Version!.ToString(3))!;
    static string FilePath => Path.Combine(Dir, "nastroyki.json");

    public static Settings Load()
    {
        var s = Read();
        if (SetupLanguage() is { } l && l != s.SetupLanguage) { s.Language = s.SetupLanguage = l; Save(s); }
        if (!Strings.Languages.ContainsKey(s.Language)) s.Language = Strings.Default;
        Strings.Use(s.Language);
        return s;
    }

    static Settings Read()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    static string? SetupLanguage()
    {
        try { return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "language.txt")).Trim() is var l && Strings.Languages.ContainsKey(l) ? l : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public static void Save(Settings s)
    {
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, JsonSerializer.Serialize(s)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Връзките към сайта. Отварят се в браузъра само при натискане.</summary>
public static class Links
{
    // Езиците на сайта; останалите отиват на английската страница.
    static readonly string[] Site = ["en", "de", "fr", "es", "it", "pt", "nl", "pl", "cs", "hu", "ro", "ru", "el", "tr"];
    public static string Donate(string language)
    {
        string l = language.Split('-')[0];
        return $"https://maxasoft.app/{(l == "bg" ? "" : (Site.Contains(l) ? l : "en") + "/")}windows/{UpdatePackage.App.ToLowerInvariant()}/#donate";
    }

    /// <summary>Откъде се взима драйвер: само Windows и самите производители.</summary>
    public static string? Driver(string id) => id switch
    {
        "windows" => "ms-settings:windowsupdate",
        "intel" => "https://www.intel.com/content/www/us/en/support/detect.html",
        "nvidia" => "https://www.nvidia.com/Download/index.aspx",
        "amd" => "https://www.amd.com/en/support",
        _ => null,
    };

    public static void Open(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) { MainWindow.Log("Link: " + e.Message); }
    }
}

/// <summary>Надписите за частта извън уеб екрана – от същия файл с преводи.</summary>
public static class Strings
{
    public const string Default = "en";
    /// <summary>Код и име на езика на самия език, в реда на менюто.</summary>
    public static IReadOnlyDictionary<string, string> Languages { get; } = Load("langs");
    static readonly Dictionary<string, string> English = Load(Default);
    static Dictionary<string, string> _map = English;

    static Dictionary<string, string> Load(string file)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "www", "i18n", file + ".json"))) ?? []; }
        catch (Exception e) when (e is IOException or JsonException) { return []; }
    }
    public static void Use(string language) => _map = language == Default ? English : Load(language);
    public static bool Has(string key) => English.ContainsKey(key);
    public static string Text(string key) => _map.GetValueOrDefault(key) ?? English.GetValueOrDefault(key, key);

    /// <summary>Текст със стойности, както го показва и екранът.</summary>
    public static string Text(string key, Dictionary<string, object>? args) => System.Text.RegularExpressions.Regex.Replace(Text(key), @"\{(\w+)\}",
        m => args?.GetValueOrDefault(m.Groups[1].Value) switch { null => "", long b when m.Groups[1].Value is "free" or "used" or "total" => Bytes(b), var v => v.ToString() ?? "" });

    static string Bytes(double b)
    {
        string[] u = ["b", "kb", "mb", "gb", "tb"];
        int i = 0;
        while (b >= 1000 && i < 4) { b /= 1024; i++; }
        return b.ToString(i < 3 || b >= 100 ? "0" : "0.0") + " " + Text("unit." + u[i]);
    }
}

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["--mrezha", var pipe]) { Environment.ExitCode = NetHelper.Run(pipe); return; }
        if (args is ["--spri", var action, var list]) { Environment.ExitCode = (int)ProcessHelper.RunElevatedPart(action, list); return; }
        if (args is ["--krai"]) { SingleInstance.AskToEnd(); return; }
        if (args is ["--varni"]) { GpuChoice.RestoreAll(Store.Load().GpuMoved); return; }
        bool normal = args.Length == 0 || args is [Tray.Background];
        // Само един прозорец: второто пускане показва вече отворения.
        using var one = normal ? SingleInstance.Take(show: args.Length == 0) : null;
        if (normal && one is null) return;
        var updater = new Updater(Path.Combine(Store.Dir, "obnovyavane"), AppContext.BaseDirectory.TrimEnd('\\'), Store.Version, MainWindow.Log, Environment.GetEnvironmentVariable("MAXAPCSTATUS_VERSIONS_URL"));
        if (Store.Installed && normal && updater.FindPending() && updater.Apply(reopen: string.Join(' ', args))) return;
        var app = new Application { ShutdownMode = normal ? ShutdownMode.OnExplicitShutdown : ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            MainWindow.Log(e.Exception.ToString());
            if (normal) MessageBox.Show(Strings.Text("err.general") + "\n\n" + e.Exception.Message, "MaxaPCStatus", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
            app.Shutdown(1);
        };
        if (!normal)
        {
            var (opt, set) = (Options.Parse(args), Store.Load());
            NetChoice.Apply(set);
            if (opt.Language is { } l && Strings.Languages.ContainsKey(l)) Strings.Use(set.Language = l);
            app.Run(new MainWindow(opt, updater, set, MainWindow.NewMeter(), new OtherPcs(Phone.PeersAsync)));
            return;
        }
        using var tray = new Tray(app, updater, one!, open: args.Length == 0);
        app.Run();
    }
}
