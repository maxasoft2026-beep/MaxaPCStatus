using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaxaPCStatus.Core;

public sealed record PhoneReply(int Status, string Type, byte[] Body)
{
    public static readonly PhoneReply NotFound = Text(404, "Not found"), Forbidden = Text(403, "Forbidden"), BadMethod = Text(405, "Only GET"), NoAnswer = Text(502, "No answer");
    static PhoneReply Text(int status, string s) => new(status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(s));
    public static PhoneReply Json(string s) => new(200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(s));
}

public sealed record PhoneRequest(string Method, string Path, IReadOnlyDictionary<string, string> Query, IReadOnlyDictionary<string, string> Headers)
{
    /// <summary>null – не е редовна заявка.</summary>
    public static PhoneRequest? Parse(string head)
    {
        var lines = head.Split("\r\n");
        if (lines[0].Split(' ') is not [var method, ['/', ..] target, "HTTP/1.1" or "HTTP/1.0"]) return null;
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in lines.Skip(1).Where(l => l.Length > 0))
        {
            int i = l.IndexOf(':');
            // Повторен ред е съмнителен: не се знае кой от двата е истинският.
            if (i <= 0 || !headers.TryAdd(l[..i], l[(i + 1)..].Trim())) return null;
        }
        int q = target.IndexOf('?');
        var query = new Dictionary<string, string>();
        if (q >= 0)
            foreach (var p in target[(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
                query[p.Split('=')[0]] = p.Contains('=') ? Uri.UnescapeDataString(p[(p.IndexOf('=') + 1)..]) : "";
        return new(method, q < 0 ? target : target[..q], query, headers);
    }
}

/// <summary>
/// Екранът за телефона. Слуша само на 127.0.0.1; до телефона го извежда Tailscale Serve (https, само в мрежата на потребителя).
/// Само чете: няма заявка, която да променя нещо на компютъра.
/// </summary>
public sealed class PhoneServer : IDisposable
{
    const int MaxHead = 16 * 1024;
    readonly TcpListener _listener;
    readonly string _host, _owner;
    readonly Dictionary<string, string> _files;
    readonly Func<PhoneRequest, Task<PhoneReply>> _api;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _room = new(24);

    /// <param name="host">Адресът с порта, както го вижда телефонът.</param>
    /// <param name="owner">Потребителят на този компютър в Tailscale; други не се пускат.</param>
    /// <param name="api">Отговаря на всичко под /api/.</param>
    public PhoneServer(int port, string host, string owner, string www, Func<PhoneRequest, Task<PhoneReply>> api)
    {
        (_host, _owner, _api) = (host, owner, api);
        // Списъкът с файлове е готов отначало, затова адресът никога не става път на диска.
        _files = Directory.EnumerateFiles(www, "*", SearchOption.AllDirectories).ToDictionary(f => "/" + Path.GetRelativePath(www, f).Replace('\\', '/'));
        _listener = new(IPAddress.Loopback, port) { ExclusiveAddressUse = true };
        _listener.Start();
        _ = Task.Run(LoopAsync);
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>
    /// Името го слага Tailscale и маха подправените. При публичен достъп (Funnel) го няма, затова и той е отказан.
    /// Адресът се проверява, за да не може чужда страница в браузъра на компютъра да стигне дотук.
    /// </summary>
    public bool Allowed(PhoneRequest r) => _owner.Length > 0
        && r.Headers.TryGetValue("Host", out var h) && h.Equals(_host, StringComparison.OrdinalIgnoreCase)
        && r.Headers.TryGetValue("Tailscale-User-Login", out var u) && u.Equals(_owner, StringComparison.OrdinalIgnoreCase)
        && !r.Headers.ContainsKey("Tailscale-Funnel-Request");

    async Task<PhoneReply> AnswerAsync(PhoneRequest r)
    {
        if (!Allowed(r)) return PhoneReply.Forbidden;
        if (r.Method != "GET") return PhoneReply.BadMethod;
        if (r.Path.StartsWith("/api/", StringComparison.Ordinal)) return await _api(r);
        string path = r.Path == "/" ? "/index.html" : r.Path;
        if (!_files.TryGetValue(path, out var file)) return PhoneReply.NotFound;
        var body = await File.ReadAllBytesAsync(file);
        if (path == "/index.html")
            body = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("<script type=\"module\"", "<script src=\"js/phone.js\"></script><script type=\"module\"", StringComparison.Ordinal));
        return new(200, TypeOf(path), body);
    }

    static string TypeOf(string path) => Path.GetExtension(path) switch
    {
        ".html" => "text/html; charset=utf-8", ".js" => "text/javascript; charset=utf-8", ".css" => "text/css; charset=utf-8", ".json" => "application/json; charset=utf-8",
        ".webmanifest" => "application/manifest+json", ".png" => "image/png", ".svg" => "image/svg+xml", ".glsl" => "text/plain; charset=utf-8", _ => "application/octet-stream",
    };

    async Task LoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await _room.WaitAsync(_stop.Token);
                TcpClient c;
                try { c = await _listener.AcceptTcpClientAsync(_stop.Token); }
                catch { _room.Release(); throw; }
                _ = Task.Run(async () => { try { await ServeAsync(c); } finally { _room.Release(); } });
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException) { await Task.Delay(200); }
        }
    }

    async Task ServeAsync(TcpClient client)
    {
        using var c = client;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var s = c.GetStream();
            if (await HeadAsync(s, limit.Token) is not { } head) return;
            PhoneReply reply;
            bool gzip = false;
            try
            {
                var r = PhoneRequest.Parse(head);
                reply = r is null ? PhoneReply.Forbidden : await AnswerAsync(r).WaitAsync(limit.Token);
                gzip = r is not null && reply.Body.Length > 1000 && reply.Type != "image/png" && r.Headers.TryGetValue("Accept-Encoding", out var a) && a.Contains("gzip", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { reply = new(500, "text/plain", []); }
            var body = gzip ? Pack(reply.Body) : reply.Body;
            await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {reply.Status} {(HttpStatusCode)reply.Status}\r\nContent-Type: {reply.Type}\r\nContent-Length: {body.Length}\r\n{(gzip ? "Content-Encoding: gzip\r\n" : "")}"
                + $"Cache-Control: {(reply.Type.StartsWith("application/json") ? "no-store" : "no-cache")}\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n"), limit.Token);
            await s.WriteAsync(body, limit.Token);
            c.Client.Shutdown(SocketShutdown.Send);
        }
        catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { }
    }

    static async Task<string?> HeadAsync(NetworkStream s, CancellationToken stop)
    {
        var b = new byte[MaxHead];
        for (int n = 0; n < b.Length;)
        {
            int got = await s.ReadAsync(b.AsMemory(n), stop);
            if (got == 0) return null;
            n += got;
            int end = b.AsSpan(0, n).IndexOf("\r\n\r\n"u8);
            if (end >= 0) return Encoding.Latin1.GetString(b, 0, end);
        }
        return null;
    }

    static byte[] Pack(byte[] body)
    {
        using var m = new MemoryStream();
        using (var g = new GZipStream(m, CompressionLevel.Fastest)) g.Write(body);
        return m.ToArray();
    }

    public void Dispose() { _stop.Cancel(); _listener.Stop(); }
}

/// <summary>Каквото е нужно от „tailscale status --json“.</summary>
/// <param name="Https">Разрешени ли са сертификатите в мрежата на потребителя.</param>
public sealed partial record TailscaleStatus(string Name, string Owner, bool Https)
{
    [GeneratedRegex(@"https://login\.tailscale\.com/[\w\-./?=&%]+")] private static partial Regex Link();

    /// <summary>null – не е свързан или няма име.</summary>
    public static TailscaleStatus? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("BackendState").GetString() != "Running") return null;
        var self = root.GetProperty("Self");
        string name = self.GetProperty("DNSName").GetString()?.TrimEnd('.') ?? "";
        string owner = root.GetProperty("User").TryGetProperty(self.GetProperty("UserID").GetInt64().ToString(), out var u) ? u.GetProperty("LoginName").GetString() ?? "" : "";
        bool https = root.TryGetProperty("CertDomains", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() > 0;
        return name.Length == 0 ? null : new(name, owner, https);
    }

    /// <summary>Страницата за разрешението, която командата показва; без нея – общата страница с настройките.</summary>
    public static string ConsentLink(string output) => Link().Match(output) is { Success: true } m ? m.Value : "https://login.tailscale.com/admin/dns";
}
