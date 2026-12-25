using System.Runtime.InteropServices;

namespace MaxaPCStatus.Core;

/// <summary>Температура на един диск. Limit – от колко градуса самият диск се смята за прегрял; null, ако не го съобщава.</summary>
public sealed record DiskTemp(int Number, string Name, int Celsius, IReadOnlyList<int> Sensors, int? Limit, bool Hot, DiskLife? Life = null);

/// <summary>
/// Чете собствения отчет на NVMe диска (SMART / Health) – без драйвер и без администраторски права.
/// Само за NVMe: обикновените дискове отговарят на такава заявка с входно-изходна грешка.
/// </summary>
public static class DiskTemperature
{
    const uint QueryProperty = 0x2D1400;
    const int Head = 48, HealthLength = 512, IdentifyLength = 4096;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern nint CreateFileW(string name, uint access, uint share, nint sec, uint disp, uint flags, nint tmpl);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(nint h, uint code, byte[] inBuf, int inLen, byte[] outBuf, int outLen, out int ret, nint ov);

    /// <summary>Прагът не се променя, затова се чете само веднъж.</summary>
    public static int? ReadLimit(int disk) => Query(disk, 49, 1, 1, IdentifyLength) is { } b ? Celsius(b, 266) : null;

    public static DiskTemp? Read(int disk, string name, int? limit) =>
        Query(disk, 50, 2, 2, HealthLength) is { } b ? Parse(b, disk, name, limit) : null;

    public static DiskTemp? Parse(ReadOnlySpan<byte> health, int disk, string name, int? limit)
    {
        if (health.Length < HealthLength || Celsius(health, 1) is not { } t) return null;
        var sensors = new List<int>();
        for (int i = 0; i < 8; i++) if (Celsius(health, 200 + i * 2) is { } s) sensors.Add(s);
        // Бит 1 от предупрежденията: температурата е извън допустимото според самия диск.
        return new(disk, name, t, sensors, limit, (health[0] & 2) != 0 || t >= limit, DiskLife.FromNvme(health, disk));
    }

    /// <summary>Обикновените дискове не казват своя граница: 60 °C е горната граница на производителите за твърд диск, 70 °C – за SATA SSD.</summary>
    public static int PlainLimit(string kind) => kind == "HDD" ? 60 : 70;

    /// <summary>Прочетените направо NVMe дискове и след тях останалите, които ги дава услугата.</summary>
    public static IReadOnlyList<DiskTemp> Merge(IReadOnlyList<DiskTemp> own, IReadOnlyList<PlainDiskTemp> service, IReadOnlyList<PhysicalDisk> disks) =>
        [.. own, .. from s in service
                    where own.All(o => o.Number != s.Number)
                    join d in disks on s.Number equals d.Number
                    let limit = PlainLimit(d.Kind)
                    select new DiskTemp(s.Number, d.Name, s.Celsius, [s.Celsius], limit, s.Celsius >= limit)];

    /// <summary>NVMe пише градусите в келвини; 0 значи „няма такъв датчик“.</summary>
    static int? Celsius(ReadOnlySpan<byte> b, int at) => BitConverter.ToUInt16(b[at..]) - 273 is > -60 and < 200 and var c ? c : null;

    static byte[]? Query(int disk, int property, int type, int value, int length)
    {
        nint h = CreateFileW(@"\\.\PhysicalDrive" + disk, 0, 3, 0, 3, 0, 0);
        if (h == -1) return null;
        try
        {
            var b = new byte[Head + length];
            // STORAGE_PROPERTY_QUERY + STORAGE_PROTOCOL_SPECIFIC_DATA: NVMe, вид данни, коя страница, къде и колко.
            foreach (var (at, v) in new[] { (0, property), (8, 3), (12, type), (16, value), (24, 40), (28, length) }) BitConverter.TryWriteBytes(b.AsSpan(at), v);
            return DeviceIoControl(h, QueryProperty, b, b.Length, b, b.Length, out int n, 0) && n >= Head ? b[Head..] : null;
        }
        finally { CloseHandle(h); }
    }
}
