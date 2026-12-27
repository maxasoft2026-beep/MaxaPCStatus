using System.Security.Cryptography;
using System.Text;
using MaxaPCStatus.Core;

namespace MaxaPCStatus.App;

/// <summary>Кои мрежови дискове и NAS се следят.</summary>
static class NetChoice
{
    public static void Apply(Settings s)
    {
        var nas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (host, key) in s.NasKeys)
            try { nas[host] = Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(key), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) when (e is CryptographicException or FormatException) { } // настройките са от друг компютър
        NetDisks.Shared.Set(s.NetDrives, [.. s.NetPaths], nas);
    }

    public static string Add(Settings s, string text)
    {
        if (NetDisks.Clean(text) is not { } p) return "bad";
        if (!s.NetPaths.Contains(p, StringComparer.OrdinalIgnoreCase)) s.NetPaths.Add(p);
        return "added";
    }

    public static string Nas(Settings s, string host, string community)
    {
        if (host == "" || community.Length is 0 or > 64) return "bad";
        s.NasKeys[host] = Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(community), null, DataProtectionScope.CurrentUser));
        return "nas";
    }

    public static object State(Settings s, string result) => new { type = "netSet", on = s.NetDrives, nas = s.NasKeys.Keys, result };
}
