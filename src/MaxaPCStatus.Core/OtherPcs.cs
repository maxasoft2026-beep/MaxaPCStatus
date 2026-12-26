using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MaxaPCStatus.Core;

/// <summary>Друг компютър с Windows на същия потребител в Tailscale.</summary>
public sealed partial record Peer(string Host, string Name, bool Online)
{
    [GeneratedRegex(@"^[a-z0-9-]+(\.[a-z0-9-]+)*\.ts\.net$")] private static partial Regex HostText();

    /// <summary>От „tailscale status --json“. Чужди и споделени компютри не влизат.</summary>
    public static IReadOnlyList<Peer> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("BackendState").GetString() != "Running" || !root.TryGetProperty("Peer", out var peers) || peers.ValueKind != JsonValueKind.Object) return [];
        long me = root.GetProperty("Self").GetProperty("UserID").GetInt64();
        var list = new List<Peer>();
        foreach (var p in peers.EnumerateObject().Select(p => p.Value))
        {
            string host = p.GetProperty("DNSName").GetString()?.TrimEnd('.').ToLowerInvariant() ?? "";
            if (p.GetProperty("UserID").GetInt64() != me || p.GetProperty("OS").GetString() != "windows" || !HostText().IsMatch(host)) continue;
            list.Add(new(host, p.GetProperty("HostName").GetString() ?? host, p.GetProperty("Online").GetBoolean()));
        }
        return [.. list.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }
}

/// <param name="State">on, off (не е в мрежата), closed (не отговаря: програмата я няма или „На телефона“ е изключено), old (по-стара версия).</param>
public sealed record OtherPc(string Id, string Name, string State);

/// <summary>
/// Екранът на друг компютър: пита същия адрес, който е за телефона. Само чете и само от компютрите в списъка на Tailscale,
/// затова адресът никога не идва от екрана.
/// </summary>
public sealed class OtherPcs : IDisposable
{
    /// <summary>Оттук нататък другият компютър разбира въпросите на тази версия.</summary>
    public static readonly Version Oldest = new(0, 14, 0);
    const int Port = 47816, MaxBytes = 8 << 20;
    static readonly TimeSpan Fresh = TimeSpan.FromSeconds(15);
    readonly Func<Task<IReadOnlyList<Peer>>> _peers;
    readonly HttpClient _http;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly Dictionary<string, string> _names = [];
    IReadOnlyList<OtherPc> _list = [];
    long _at = long.MinValue;

    public OtherPcs(Func<Task<IReadOnlyList<Peer>>> peers, HttpMessageHandler? handler = null)
    {
        _peers = peers;
        _http = new(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(4), AutomaticDecompression = DecompressionMethods.GZip, PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = MaxBytes,
        };
    }

    public async Task<IReadOnlyList<OtherPc>> ListAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_at != long.MinValue && Environment.TickCount64 - _at < Fresh.TotalMilliseconds) return _list;
            _list = await Task.WhenAll((await _peers()).Select(LookAsync));
            _at = Environment.TickCount64;
            return _list;
        }
        finally { _gate.Release(); }
    }

    async Task<OtherPc> LookAsync(Peer p)
    {
        string state = "off";
        if (p.Online)
        {
            state = "closed";
            if (await GetAsync(p.Host, "/api/init") is { } text)
                try
                {
                    using var doc = JsonDocument.Parse(text);
                    var (name, version) = (doc.RootElement.GetProperty("computer").GetString(), doc.RootElement.GetProperty("version").GetString());
                    if (name is { Length: > 0 and <= 64 }) _names[p.Host] = name;
                    state = Version.TryParse(version, out var v) && v >= Oldest ? "on" : "old";
                }
                catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        }
        return new(p.Host, _names.GetValueOrDefault(p.Host) ?? p.Name, state);
    }

    /// <summary>null – непознат компютър или няма отговор.</summary>
    public async Task<string?> AskAsync(string id, string path, IEnumerable<KeyValuePair<string, string>>? query = null)
    {
        if (!(await ListAsync()).Any(p => p.Id == id)) return null;
        var q = string.Join('&', (query ?? []).Select(x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value)));
        return await GetAsync(id, path + (q.Length > 0 ? "?" + q : ""));
    }

    async Task<string?> GetAsync(string host, string path)
    {
        try
        {
            using var r = await _http.GetAsync($"https://{host}:{Port}{path}");
            if (r.StatusCode != HttpStatusCode.OK || r.Content.Headers.ContentType?.MediaType != "application/json") return null;
            return Encoding.UTF8.GetString(await r.Content.ReadAsByteArrayAsync());
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { return null; }
    }

    public void Dispose() => _http.Dispose();
}
