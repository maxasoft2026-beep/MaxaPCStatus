using System.Runtime.InteropServices;
using System.Text;

namespace MaxaPCStatus.Core;

/// <summary>Том на Windows. Mirror – едни и същи данни на повече от един диск. Letter е null, когато няма буква или папка. Disks са номерата на дисковете, на които лежи.</summary>
public sealed record VolumeState(string? Letter, uint Serial, long Length, IReadOnlyList<int> Disks, bool Mirror = false);

/// <summary>Кой том на кой диск е. Работи без администраторски права.</summary>
public static class DiskLayout
{
    const long MinMirror = 10_000_000_000, MinUnused = 100_000_000_000;

    /// <summary>
    /// Разделено огледало: два тома с еднакъв сериен номер и размер на различни вътрешни дискове.
    /// Докато огледалото работи, Windows показва един том на два диска. Същото оставя и копиране диск в диск, затова текстът казва „изглежда“.
    /// </summary>
    public static IReadOnlyList<string> SplitMirrors(IReadOnlyList<VolumeState>? volumes, IReadOnlyList<PhysicalDisk>? disks)
    {
        if (volumes is null || disks is null) return [];
        return [.. Groups(volumes, disks).Select(g => g.Select(v => v.Letter).Where(l => l != null).Order().FirstOrDefault() ?? NameOf(g.First(), disks))];
    }

    /// <summary>Вътрешен диск без нито един том с буква или папка, който не е част от разделено огледало или от общ масив.</summary>
    public static IReadOnlyList<string> Unused(IReadOnlyList<VolumeState>? volumes, IReadOnlyList<PhysicalDisk>? disks)
    {
        if (volumes is null || disks is null) return [];
        var used = volumes.Where(v => v.Letter != null).Concat(Groups(volumes, disks).SelectMany(g => g)).SelectMany(v => v.Disks).ToHashSet();
        return [.. disks.Where(d => d is { Internal: true, InPool: false, Number: >= 0, Size: >= MinUnused } && !used.Contains(d.Number)).Select(d => d.Name)];
    }

    static IEnumerable<IGrouping<(uint, long), VolumeState>> Groups(IReadOnlyList<VolumeState> volumes, IReadOnlyList<PhysicalDisk> disks)
    {
        var inside = disks.Where(d => d.Internal && d.Number >= 0).Select(d => d.Number).ToHashSet();
        return volumes.Where(v => v.Serial != 0 && v.Length >= MinMirror && v.Disks.Count == 1 && inside.Contains(v.Disks[0]))
            .GroupBy(v => (v.Serial, v.Length)).Where(g => g.Select(v => v.Disks[0]).Distinct().Count() > 1);
    }

    static string NameOf(VolumeState v, IReadOnlyList<PhysicalDisk> disks) => disks.First(d => d.Number == v.Disks[0]).Name;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern nint FindFirstVolumeW(StringBuilder name, int len);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextVolumeW(nint h, StringBuilder name, int len);
    [DllImport("kernel32.dll")] static extern bool FindVolumeClose(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetVolumePathNamesForVolumeNameW(string volume, [Out] char[] names, int len, out int ret);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetVolumeInformationW(string root, nint label, int labelLen, out uint serial, out int max, out int flags, nint fs, int fsLen);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetDriveTypeW(string root);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool GetDiskFreeSpaceExW(string root, nint mine, out long total, nint free);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateFileW(string name, uint access, uint share, nint sec, uint disp, uint flags, nint tmpl);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(nint h, uint code, nint inBuf, int inLen, byte[] outBuf, int outLen, out int ret, nint ov);

    /// <summary>null, ако нещо не може да се прочете: непълен списък би дал фалшива тревога за неизползван диск.</summary>
    public static List<VolumeState>? Read()
    {
        var name = new StringBuilder(260);
        nint h = FindFirstVolumeW(name, name.Capacity);
        if (h == -1) return null;
        var list = new List<VolumeState>();
        try
        {
            do
            {
                string v = name.ToString();
                if (GetDriveTypeW(v) == 5) continue; // CD/DVD
                var names = new char[4096];
                if (!GetVolumePathNamesForVolumeNameW(v, names, names.Length, out int n)) return null;
                string first = new string(names, 0, n).Split('\0')[0].TrimEnd('\\');
                if (Extents(v.TrimEnd('\\')) is not { } ext) { if (first != "") return null; continue; }
                GetVolumeInformationW(v, 0, 0, out uint serial, out _, out _, 0, 0);
                long total = GetDiskFreeSpaceExW(v, 0, out long t, 0) ? t : 0;
                list.Add(new(first == "" ? null : first, serial, ext.Sum(e => e.Length), [.. ext.Select(e => e.Disk).Distinct()], IsMirror(ext, total)));
            }
            while (FindNextVolumeW(h, name, name.Capacity));
            return Marshal.GetLastWin32Error() == 18 ? list : null; // 18 – няма повече томове
        }
        finally { FindVolumeClose(h); }
    }

    /// <summary>
    /// При огледало всеки диск държи целия том, затова файловата система е голяма колкото едно парче, а не колкото сбора им
    /// (при разделяне и обединяване на дискове е сборът). Парчетата са еднакви и всяко е на свой диск.
    /// </summary>
    public static bool IsMirror(IReadOnlyList<(int Disk, long Length)> parts, long total) =>
        parts.Count >= 2 && total > 0 && parts.Select(p => p.Disk).Distinct().Count() == parts.Count
        && parts.All(p => p.Length == parts[0].Length) && total <= parts[0].Length && total > parts[0].Length * 0.9;

    static List<(int Disk, long Length)>? Extents(string volume)
    {
        nint h = CreateFileW(volume, 0, 3, 0, 3, 0, 0);
        if (h == -1) return null;
        try
        {
            var o = new byte[8 + 24 * 64];
            if (!DeviceIoControl(h, 0x560000, 0, 0, o, o.Length, out _, 0)) return null; // IOCTL_VOLUME_GET_VOLUME_DISK_EXTENTS
            return [.. Enumerable.Range(0, BitConverter.ToInt32(o, 0)).Select(i => (BitConverter.ToInt32(o, 8 + i * 24), BitConverter.ToInt64(o, 24 + i * 24)))];
        }
        finally { CloseHandle(h); }
    }
}
