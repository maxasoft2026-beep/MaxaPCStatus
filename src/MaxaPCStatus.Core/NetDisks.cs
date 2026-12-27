using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace MaxaPCStatus.Core;

/// <summary>Папка от друго устройство. State: on, off – няма връзка, denied – иска вход. Ms е за колко време се обажда устройството.</summary>
public sealed record NetDrive(string Path, string Letter, string Host, string State, long Total, long Free, int? Ms, bool Added)
{
    public double Percent => Total <= 0 ? 0 : 100.0 * (Total - Free) / Total;
    public string Name => Letter != "" ? Letter : Path;
}

/// <summary>Мапнатите дискове и добавените мрежови папки. Всичко е на заден план: изключен NAS не бива да спира екрана.</summary>
public sealed class NetDisks
{
    [DllImport("mpr.dll", CharSet = CharSet.Unicode)] static extern int WNetGetConnectionW(string local, StringBuilder remote, ref int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceExW(string path, out long mine, out long total, out long free);

    /// <summary>Един за цялата програма, за да не питат прозорецът, телефонът и следенето поотделно.</summary>
    public static NetDisks Shared { get; } = new();

    sealed record Plan(bool On, IReadOnlyList<string> Paths, IReadOnlyDictionary<string, string> Nas);
    volatile Plan _plan = new(false, [], new Dictionary<string, string>());
    volatile IReadOnlyList<NetDrive> _drives = [];
    volatile IReadOnlyList<NasInfo> _nas = [];
    readonly ConcurrentDictionary<string, Task<(string, long, long)>> _asked = new(StringComparer.OrdinalIgnoreCase);
    long _at = long.MinValue / 2, _nasAt = long.MinValue / 2;
    int _busy;

    public IReadOnlyList<NasInfo> Nas => _plan.On ? _nas : [];

    /// <summary>nas: устройство → дума за достъп само за четене.</summary>
    public void Set(bool on, IReadOnlyList<string> paths, IReadOnlyDictionary<string, string> nas)
    {
        _plan = new(on, paths, nas);
        _nas = [.. _nas.Where(n => nas.ContainsKey(n.Host))];
        Volatile.Write(ref _at, long.MinValue / 2);
        Volatile.Write(ref _nasAt, long.MinValue / 2);
    }

    /// <summary>Последното известно; ако е по-старо от seconds, пита наново на заден план.</summary>
    public IReadOnlyList<NetDrive> Latest(int seconds)
    {
        var plan = _plan;
        if (!plan.On) return [];
        long now = Environment.TickCount64;
        if (now - Volatile.Read(ref _at) >= seconds * 1000L && Interlocked.Exchange(ref _busy, 1) == 0)
        {
            Volatile.Write(ref _at, now);
            bool nas = plan.Nas.Count > 0 && now - Volatile.Read(ref _nasAt) >= seconds * 2000L;
            if (nas) Volatile.Write(ref _nasAt, now);
            Task.Run(async () =>
            {
                try
                {
                    var drives = ReadDrivesAsync(plan);
                    if (nas)
                    {
                        var got = await Task.WhenAll(plan.Nas.Select(async n =>
                        {
                            using var stop = new CancellationTokenSource(25_000);
                            try { return await Core.Nas.ReadAsync(n.Key, n.Value, stop.Token); }
                            catch (Exception e) when (e is SocketException or OperationCanceledException) { return new NasInfo(n.Key, "silent", "", [], []); }
                        }));
                        if (plan == _plan) _nas = got;
                    }
                    var list = await drives;
                    if (plan == _plan) _drives = list;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
                finally { Volatile.Write(ref _busy, 0); }
            });
        }
        return _drives;
    }

    async Task<IReadOnlyList<NetDrive>> ReadDrivesAsync(Plan plan)
    {
        var all = Mapped().Select(m => (m.Letter, m.Path, Added: false)).ToList();
        all.AddRange(plan.Paths.Where(p => !all.Any(a => a.Path.Equals(p, StringComparison.OrdinalIgnoreCase))).Select(p => ("", p, true)));
        var hosts = all.Select(a => HostOf(a.Path)).Where(h => h != "" && !h.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var speed = (await Task.WhenAll(hosts.Select(async h => (h, ms: await ConnectAsync(h))))).ToDictionary(x => x.h, x => x.ms, StringComparer.OrdinalIgnoreCase);
        return await Task.WhenAll(all.Where(a => speed.ContainsKey(HostOf(a.Path))).Select(async a =>
        {
            string host = HostOf(a.Path);
            var (state, total, free) = speed[host] is null && !Special(host) ? ("off", 0L, 0L) : await SpaceAsync(a.Path);
            return new NetDrive(a.Path, a.Letter, host, state, total, free, speed[host], a.Added);
        }));
    }

    /// <summary>WebDAV и дисковете през отдалечен работен плот не са на обичайния порт.</summary>
    static bool Special(string host) => host.Contains('@') || host.Equals("tsclient", StringComparison.OrdinalIgnoreCase) || host.Equals("VBoxSvr", StringComparison.OrdinalIgnoreCase);

    static async Task<int?> ConnectAsync(string host)
    {
        if (Special(host)) return null;
        using var c = new TcpClient();
        using var stop = new CancellationTokenSource(2500);
        long t = System.Diagnostics.Stopwatch.GetTimestamp();
        try { await c.ConnectAsync(host, 445, stop.Token); return Math.Max(1, (int)System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds); }
        catch (Exception e) when (e is SocketException or OperationCanceledException) { return null; }
    }

    /// <summary>Windows може да чака увиснал NAS с минути. Тогава не се пуска второ питане, докато първото не свърши.</summary>
    async Task<(string, long, long)> SpaceAsync(string path)
    {
        var ask = _asked.GetOrAdd(path, p => Task.Run(() => Space(p)));
        try { var r = await ask.WaitAsync(TimeSpan.FromSeconds(8)); _asked.TryRemove(path, out _); return r; }
        catch (TimeoutException) { return ("off", 0, 0); }
    }

    static (string, long, long) Space(string path)
    {
        if (GetDiskFreeSpaceExW(path.TrimEnd('\\') + "\\", out long free, out long total, out _) && total > 0) return ("on", total, free);
        return (Marshal.GetLastWin32Error() is 5 or 86 or 1219 or 1244 or 1272 or 1326 or 1327 or 1328 or 1330 or 1331 or 1907 or 1909 or 2202 ? "denied" : "off", 0, 0);
    }

    static List<(string Letter, string Path)> Mapped()
    {
        var found = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Запомнените, дори когато в момента няма връзка с тях.
        using (var k = Registry.CurrentUser.OpenSubKey("Network"))
            foreach (string n in k?.GetSubKeyNames() ?? [])
                using (var d = k!.OpenSubKey(n))
                    if (n.Length == 1 && d?.GetValue("RemotePath") is string p) found[n.ToUpperInvariant() + ":"] = p;
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Network))
        {
            string letter = d.Name.TrimEnd('\\');
            var b = new StringBuilder(1024);
            int n = b.Capacity;
            if (WNetGetConnectionW(letter, b, ref n) == 0) found[letter] = b.ToString();
        }
        return [.. found.Where(f => HostOf(f.Value) != "").Select(f => (f.Key, f.Value.TrimEnd('\\')))];
    }

    public static string HostOf(string path) => path.StartsWith(@"\\", StringComparison.Ordinal) ? path[2..].Split('\\')[0] : "";

    /// <summary>Написаното от потребителя като \\устройство\папка; null, ако не е такова.</summary>
    public static string? Clean(string text)
    {
        string p = text.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
        if (p.StartsWith("smb:", StringComparison.OrdinalIgnoreCase)) p = p[4..];
        var parts = p.StartsWith(@"\\", StringComparison.Ordinal) ? p[2..].Split('\\') : [];
        return parts.Length >= 2 && p.Length < 250 && parts.All(x => x.Trim() is not ("" or "." or ".." or "?") && x.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) < 0) ? p : null;
    }

    /// <summary>Папките на едно устройство с еднакво общо и свободно място са на един и същи диск: броят се веднъж.</summary>
    public static List<List<NetDrive>> Volumes(IEnumerable<NetDrive> drives)
    {
        var all = new List<List<NetDrive>>();
        foreach (var d in drives.Where(d => d.State == "on"))
            if (all.Find(v => v[0].Host.Equals(d.Host, StringComparison.OrdinalIgnoreCase) && v[0].Total == d.Total && Math.Abs(v[0].Free - d.Free) < 1L << 30) is { } same) same.Add(d); // питани са в различен миг
            else all.Add([d]);
        return all;
    }
}
