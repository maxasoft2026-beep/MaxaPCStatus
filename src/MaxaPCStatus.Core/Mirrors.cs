using System.Management;
using System.Text.Json;

namespace MaxaPCStatus.Core;

/// <summary>Огледало или друг масив на Windows. Health: 0 – всички копия са на място, 1 – работи без резерва, 2 – повреден.</summary>
public sealed record RaidState(string Name, int Health, IReadOnlyList<int> Disks);

/// <summary>Огледало, което програмата е виждала. LostUtc – откога го няма.</summary>
public sealed record KnownMirror(string Letter, uint Serial, DateTime? LostUtc = null);

/// <summary>Софтуерният RAID на Windows, доколкото се вижда без администраторски права.</summary>
public static class Mirrors
{
    /// <summary>След толкова дни без огледало се приема, че е махнато нарочно.</summary>
    public const int ForgetDays = 14;

    /// <summary>Огледалата от „Управление на дискове“. Диск, който липсва или не е здрав, значи работа без резерва.</summary>
    public static IReadOnlyList<RaidState> Healthy(IReadOnlyList<VolumeState>? volumes, IReadOnlyList<PhysicalDisk>? disks)
    {
        if (volumes is null || disks is null) return [];
        return [.. volumes.Where(v => v is { Mirror: true, Letter: not null }).Select(v =>
            new RaidState(v.Letter!, v.Disks.All(n => disks.Any(d => d.Number == n && d.Health != 2)) ? 0 : 1, v.Disks))];
    }

    /// <summary>Сравнява с огледалата от предишните проверки: том, който е бил на два диска, а вече е на един, е загубил резервата си.</summary>
    public static (IReadOnlyList<string> Lost, List<KnownMirror> Known) Compare(IReadOnlyList<KnownMirror> known, IReadOnlyList<VolumeState>? volumes, DateTime now)
    {
        if (volumes is null) return ([], [.. known]);
        var next = volumes.Where(v => v is { Mirror: true, Letter: not null, Serial: not 0 }).Select(v => new KnownMirror(v.Letter!, v.Serial)).ToList();
        var lost = new List<string>();
        foreach (var k in known.Where(k => next.All(n => n.Serial != k.Serial)))
        {
            var at = k.LostUtc ?? now;
            if (now - at > TimeSpan.FromDays(ForgetDays)) continue;
            // Без буква сега (например изваден диск) не се вдига тревога, но огледалото се помни.
            if (volumes.FirstOrDefault(v => v.Serial == k.Serial && v.Letter != null) is not { } v) { next.Add(k); continue; }
            next.Add(k with { Letter = v.Letter!, LostUtc = at });
            lost.Add(v.Letter!);
        }
        return (lost, next);
    }

    public static List<KnownMirror> Load(string? file)
    {
        try { return file is null ? [] : JsonSerializer.Deserialize<List<KnownMirror>>(File.ReadAllText(file)) ?? []; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    public static void Save(string? file, List<KnownMirror> known)
    {
        if (file is null) return;
        try { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, JsonSerializer.Serialize(known)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>„Дискови пространства“ на Windows с резерва. Без права Windows може да върне празен списък – тогава нищо не се твърди.</summary>
    public static List<RaidState> Spaces()
    {
        var list = new List<RaidState>();
        try
        {
            using var s = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, ResiliencySettingName, HealthStatus FROM MSFT_VirtualDisk");
            using var res = s.Get();
            foreach (ManagementBaseObject o in res)
                using (o)
                    if (o["ResiliencySettingName"] as string is "Mirror" or "Parity" && Convert.ToInt32(o["HealthStatus"] ?? 5) is >= 0 and <= 2 and var h)
                        list.Add(new((o["FriendlyName"] as string ?? "").Trim(), h, []));
        }
        catch (Exception e) when (e is ManagementException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
        return list;
    }
}
