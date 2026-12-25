namespace MaxaPCStatus.Core;

/// <summary>
/// Колко е живял един диск. Left – оставащ ресурс в проценти (само SSD); null значи „не се вижда“, никога „наред“.
/// BadSectors – преместени повредени сектори.
/// </summary>
public sealed record DiskLife(int Number, int? Left, long? Hours, long? BadSectors)
{
    /// <summary>
    /// Чете 512-байтовия SMART отчет на обикновен (SATA) диск. „Wear“ на Windows не се ползва: дава 0 и за износени дискове.
    /// Няма общо правило къде е ресурсът, затова се приемат само местата, които производителят ползва за това.
    /// </summary>
    public static DiskLife? FromSmart(ReadOnlySpan<byte> smart, int number, string model, bool ssd)
    {
        if (smart.Length < 362) return null;
        var a = new Dictionary<int, (int Now, uint Raw)>();
        for (int i = 2; i + 12 <= 362; i += 12) if (smart[i] != 0) a.TryAdd(smart[i], (smart[i + 3], BitConverter.ToUInt32(smart[(i + 5)..])));
        if (a.Count == 0) return null;
        // Старшите байтове на часовете при някои дискове са минути и милисекунди, затова се ползват само първите четири.
        long? hours = a.TryGetValue(9, out var h) && h.Raw is > 0 and < 200_000 ? h.Raw : null;
        return new(number, ssd ? LeftOf(a, model) : null, hours, a.TryGetValue(5, out var b) ? b.Raw & 0xFFFF : null);
    }

    static int? LeftOf(Dictionary<int, (int Now, uint Raw)> a, string model)
    {
        bool Is(params string[] names) => names.Any(n => model.StartsWith(n, StringComparison.OrdinalIgnoreCase));
        int? Now(int id) => a.TryGetValue(id, out var x) && x.Now is > 0 and <= 100 ? x.Now : null;
        if (Is("Samsung")) return Now(177);
        if (Is("Crucial", "CT", "Micron", "MTFD")) return Now(202);
        if (Is("Intel")) return Now(233);
        // Чипове Phison пишат остатъка в суровата стойност, а показваната остава 100. Ако двете не казват едно и също, вярва се само на познатите.
        if (a.TryGetValue(231, out var l) && l.Raw is > 0 and <= 100) return l.Now == l.Raw || l.Now == 100 && Is("SPCC", "Silicon Power", "Patriot", "PNY", "Corsair", "Kingston") ? (int)l.Raw : null;
        return null;
    }

    /// <summary>NVMe: байт 5 е изразходваният ресурс (може да мине 100), а от 128 – часовете работа.</summary>
    public static DiskLife? FromNvme(ReadOnlySpan<byte> health, int number) =>
        health.Length < 512 || health[..200].IndexOfAnyExcept((byte)0) < 0 ? null
        : new(number, Math.Max(0, 100 - health[5]), BitConverter.ToInt64(health[128..]) is > 0 and < 1_000_000 and var h ? h : null, null);
}
