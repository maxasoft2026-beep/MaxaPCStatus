namespace MaxaPCStatus.Core;

/// <summary>Един истински диск: какво има на него, колко е пълен, колко е горещ и наред ли е. Percent е null, ако няма дял с буква.</summary>
public sealed record DiskCard(int Number, string Name, string Kind, long Size, IReadOnlyList<string> Letters, double? Percent, long Free, int? Temp, int Health, RingState State, bool Internal, DiskLife? Life = null);

/// <summary>Състояние на елемент. Unknown никога не значи „наред“.</summary>
public enum RingState { Ok, Hot, Broken, Unknown }

/// <summary>Текст за превод: ключ от i18n и стойности за него. Core никога не съдържа готови надписи.</summary>
public sealed record Msg(string Key, Dictionary<string, object>? Args = null);

public sealed record Ring(string Id, double? Value, RingState State, Msg Sub, Msg? Badge = null);

/// <summary>Проблем: заглавие (key) и съвет (key + ".advice"). Severity – по-голямото е по-важно. Notice – само обръща внимание, елементът остава цял.</summary>
public sealed record Problem(string Ring, int Severity, string Key, Dictionary<string, object>? Args = null, bool Notice = false, int Disk = -1)
{
    /// <summary>Името на другия компютър; null – този.</summary>
    public string? Computer { get; init; }
}

/// <summary>Kind на виртуалния диск: cloud – облак, virtual – контейнер или образ, link – папка с буква (subst), мястото ѝ вече е броено.</summary>
public sealed record DriveState(string Name, string Label, long Total, long Free, bool Virtual, IReadOnlyList<int>? Disks = null, string Kind = "")
{
    public double UsedPercent => Total <= 0 ? 0 : 100.0 * (Total - Free) / Total;
}

/// <summary>Health: 0 здрав, 1 предупреждение, 2 повреден, всичко друго – не се знае. Number е номерът в Windows, -1 – не се знае.</summary>
public sealed record PhysicalDisk(string Name, int Health, long Size, string Kind, int Number = -1, bool Internal = false, bool InPool = false, bool Nvme = false);

public sealed record ProcessRow(string Name, string Exe, int Pid, int Count, double Cpu, long Memory, double Io, bool Protected, double NetDown = 0, double NetUp = 0, bool Slow = false, double Gpu = 0);

/// <summary>Суровите измервания. null = не може да се провери.</summary>
public sealed record Readings
{
    public double? Cpu { get; init; }
    public int Threads { get; init; }
    public bool CpuSustained { get; init; }
    public long MemTotal { get; init; }
    public long MemUsed { get; init; }
    /// <summary>Най-натоварената карта; null, ако някоя не може да се измери.</summary>
    public double? Gpu { get; init; }
    public IReadOnlyList<GpuCard> Gpus { get; init; } = [];
    public IReadOnlyList<DriveState> Drives { get; init; } = [];
    public IReadOnlyList<PhysicalDisk>? Disks { get; init; }
    /// <summary>Мапнатите и добавените мрежови папки.</summary>
    public IReadOnlyList<NetDrive> NetDrives { get; init; } = [];
    public IReadOnlyList<NasInfo> Nas { get; init; } = [];
    /// <summary>Томове, чието огледало изглежда разделено.</summary>
    public IReadOnlyList<string> SplitMirrors { get; init; } = [];
    /// <summary>Вътрешни дискове без буква.</summary>
    public IReadOnlyList<string> UnusedDisks { get; init; } = [];
    /// <summary>Само дисковете, чиято температура може да се прочете.</summary>
    public IReadOnlyList<DiskTemp> DiskTemps { get; init; } = [];
    /// <summary>Ресурс и часове работа – само за дисковете, които ги съобщават.</summary>
    public IReadOnlyList<DiskLife> DiskLives { get; init; } = [];
    public double? NetBitsPerSecond { get; init; }
    public double NetLinkBits { get; init; }
    public bool? NetConnected { get; init; }
    // Следващите идват от услугата; без нея остават null.
    public double? CpuTemp { get; init; }
    /// <summary>Горещ е поне 15 секунди. Кратък връх при натоварване е нормален.</summary>
    public bool CpuTempSustained { get; init; }
    public double? GpuTemp { get; init; }
    public IReadOnlyList<FanReading> Fans { get; init; } = [];
    /// <summary>Версията на услугата; null, ако не работи.</summary>
    public int? Service { get; init; }
    public bool ServiceDriver { get; init; }
    public bool? CpuFanStopped { get; init; }
    public int? RaidFailedDisks { get; init; }
    /// <summary>Огледалата, които се виждат.</summary>
    public IReadOnlyList<RaidState> Raids { get; init; } = [];
    /// <summary>Томове, които са били на два диска, а вече са на един.</summary>
    public IReadOnlyList<string> LostMirrors { get; init; } = [];
}

public sealed record Snapshot(
    IReadOnlyList<Ring> Rings,
    IReadOnlyList<Problem> Problems,
    IReadOnlyList<string> Unknown,
    IReadOnlyList<ProcessRow> Processes,
    IReadOnlyList<DiskCard> DiskCards,
    Readings Raw,
    string? TestScenario);
