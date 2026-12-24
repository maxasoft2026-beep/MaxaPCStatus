using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MaxaPCStatus.Core;

/// <summary>Подписът към инсталатора (MaxaPCStatus-Setup-x.y.z.exe.sig). Прави го tools\Podpis при сглобяване.</summary>
public sealed record UpdateSignature(int Format, string Product, string Version, long Size, string Sha256, string KeyId, string Signature);

public static class UpdatePackage
{
    public const string App = "MaxaPCStatus";

    /// <summary>Публичните ключове, чиито подписи се приемат. Тайният ключ никога не е в кода.</summary>
    public static readonly string[] TrustedKeys =
    [
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEVZIGaIfu+8M/N0z7Kh2OycwExvh2Sc32Qxl875bS2WCUFq9/w+xHrppse35Ip7twYmvDAciziTZPtjOacZAM8Q==",
    ];

    static byte[] Payload(string version, long size, string sha) => Encoding.UTF8.GetBytes($"{App}/update/v1\n{version}\n{size}\n{sha.ToUpperInvariant()}");

    public static Version? ParseVersion(string? s) =>
        Version.TryParse(s?.Split('+', '-')[0], out var v) ? new(v.Major, v.Minor, Math.Max(v.Build, 0)) : null;

    public static UpdateSignature Sign(byte[] file, string version, ECDsa key)
    {
        string sha = Convert.ToHexString(SHA256.HashData(file)), id = Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()))[..16];
        return new(1, App, version, file.LongLength, sha, id, Convert.ToBase64String(key.SignData(Payload(version, file.LongLength, sha), HashAlgorithmName.SHA256)));
    }

    /// <summary>null, ако инсталаторът е наш и цял; иначе причината.</summary>
    public static string? Check(byte[] file, UpdateSignature? sig, IEnumerable<string> keys)
    {
        if (file.Length == 0) return "empty file";
        if (sig is not { Format: 1, Product: App } || ParseVersion(sig.Version) is null) return "no valid signature";
        string sha = Convert.ToHexString(SHA256.HashData(file));
        if (sig.Size != file.LongLength || !sha.Equals(sig.Sha256, StringComparison.OrdinalIgnoreCase)) return "changed or cut file";
        try
        {
            var bytes = Convert.FromBase64String(sig.Signature);
            foreach (var k in keys)
            {
                using var key = ECDsa.Create();
                key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(k), out _);
                if (key.VerifyData(Payload(sig.Version, sig.Size, sha), bytes, HashAlgorithmName.SHA256)) return null;
            }
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return "no valid signature: " + e.Message; }
        return "not signed by Maxa Soft";
    }
}

public enum UpdateResult { NotDue, UpToDate, Ready, TriedLately, Failed, Busy }

/// <summary>
/// Тихо обновяване: веднъж на ден чете versions.json от maxasoft.app, сваля на заден план и инсталира, когато програмата
/// се затвори или при следващия старт. Новата версия се пуска за проба; ако не тръгне, се връща предишната.
/// </summary>
public sealed class Updater(string folder, string appDir, Version current, Action<string> log, string? versionsUrl = null, string[]? keys = null)
{
    public const string DefaultUrl = "https://maxasoft.app/versions.json";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    public sealed class State
    {
        public DateTime CheckedUtc { get; set; }
        public string ETag { get; set; } = "";
        public string Body { get; set; } = "";
        public string TriedVersion { get; set; } = "";
        public DateTime TriedUtc { get; set; }
    }

    public sealed record Entry(string Version, string Url, string Sha256, long Size);
    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    readonly string _url = versionsUrl ?? DefaultUrl;
    readonly string[] _keys = keys ?? UpdatePackage.TrustedKeys;
    readonly SemaphoreSlim _one = new(1, 1);

    string StateFile => Path.Combine(folder, "proverka.json");
    string Mark(string version) => Path.Combine(folder, $"trugna-{version}.ok");
    public (string File, string Version)? Ready { get; private set; }

    public State Load()
    {
        try { return JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    void Save(State s) { Directory.CreateDirectory(folder); File.WriteAllText(StateFile, JsonSerializer.Serialize(s)); }

    /// <summary>При старт: само ако от последната успешна проверка са минали поне 20 часа.</summary>
    public static bool Due(State s, DateTime now) => now - s.CheckedUtc >= TimeSpan.FromHours(20) || s.CheckedUtc > now;
    public static bool TriedLately(State s, string version, DateTime now) => s.TriedVersion == version && now - s.TriedUtc < TimeSpan.FromDays(7);

    public static Entry? Parse(string json, Version current)
    {
        using var d = JsonDocument.Parse(json);
        if (!d.RootElement.TryGetProperty("apps", out var apps) || !apps.TryGetProperty(UpdatePackage.App, out var a)) return null;
        var e = a.Deserialize<Entry>(Web);
        if (e is null || UpdatePackage.ParseVersion(e.Version) is not { } v || v <= current) return null;
        return Uri.TryCreate(e.Url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.IsLoopback) ? e : null;
    }

    public async Task<UpdateResult> CheckAsync(bool byHand)
    {
        if (!await _one.WaitAsync(0)) return UpdateResult.Busy;
        try
        {
            var s = Load();
            if (!byHand && !Due(s, DateTime.UtcNow)) return UpdateResult.NotDue;
            using var q = new HttpRequestMessage(HttpMethod.Get, _url);
            q.Headers.TryAddWithoutValidation("User-Agent", $"{UpdatePackage.App}/{current}");
            if (s.ETag != "" && s.Body != "") q.Headers.TryAddWithoutValidation("If-None-Match", s.ETag);
            using (var r = await Http.SendAsync(q))
                if (r.StatusCode != HttpStatusCode.NotModified)
                {
                    r.EnsureSuccessStatusCode();
                    s.Body = await r.Content.ReadAsStringAsync();
                    s.ETag = r.Headers.TryGetValues("ETag", out var t) ? t.First() : "";
                }
            var e = Parse(s.Body, current);
            s.CheckedUtc = DateTime.UtcNow;
            Save(s);
            if (e is null) return UpdateResult.UpToDate;
            if (!byHand && TriedLately(s, e.Version, DateTime.UtcNow)) return UpdateResult.TriedLately;
            return await DownloadAsync(e) ? UpdateResult.Ready : UpdateResult.Failed;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            log("Update: " + e.Message);
            return UpdateResult.Failed;
        }
        finally { _one.Release(); }
    }

    string FileFor(string version) => Path.Combine(folder, $"{UpdatePackage.App}-Setup-{UpdatePackage.ParseVersion(version)}.exe"); // никога път от сайта

    async Task<bool> DownloadAsync(Entry e)
    {
        string file = FileFor(e.Version);
        if (!File.Exists(file) || Refused(file, e.Version) is not null)
        {
            foreach (var old in Directory.EnumerateFiles(folder, $"{UpdatePackage.App}-Setup-*")) Forget(old);
            await File.WriteAllBytesAsync(file + ".sig", await Http.GetByteArrayAsync(e.Url + ".sig"));
            var data = await Http.GetByteArrayAsync(e.Url);
            if (!Convert.ToHexString(SHA256.HashData(data)).Equals(e.Sha256.Trim(), StringComparison.OrdinalIgnoreCase)) { log("Update refused: checksum"); return false; }
            // Временно име, докато е цял.
            await File.WriteAllBytesAsync(file + ".tmp", data);
            File.Move(file + ".tmp", file, true);
        }
        if (Refused(file, e.Version) is { } why) { log($"Update {e.Version} refused: {why}"); Forget(file); return false; }
        Ready = (file, UpdatePackage.ParseVersion(e.Version)!.ToString());
        log($"Update {e.Version} downloaded and checked");
        return true;
    }

    string? Refused(string file, string version)
    {
        try
        {
            var sig = JsonSerializer.Deserialize<UpdateSignature>(File.ReadAllText(file + ".sig"));
            return UpdatePackage.Check(File.ReadAllBytes(file), sig, _keys)
                ?? (UpdatePackage.ParseVersion(sig!.Version) == UpdatePackage.ParseVersion(version) ? null : "signature for another version");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return e.Message; }
    }

    static void Forget(string f) { try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    /// <summary>Свалена, но неинсталирана версия (например Windows е бил изключен преди това).</summary>
    public bool FindPending()
    {
        if (!Directory.Exists(folder)) return false;
        var s = Load();
        foreach (var f in Directory.EnumerateFiles(folder, $"{UpdatePackage.App}-Setup-*.exe"))
        {
            var v = UpdatePackage.ParseVersion(Path.GetFileNameWithoutExtension(f)[$"{UpdatePackage.App}-Setup-".Length..]);
            if (v is null || v <= current) { Forget(f); Forget(f + ".sig"); continue; }
            if (TriedLately(s, v.ToString(), DateTime.UtcNow) || Refused(f, v.ToString()) is not null) continue;
            Ready = (f, v.ToString());
            return true;
        }
        return false;
    }

    /// <summary>Програмата е тръгнала: екранът е зареден.</summary>
    public void MarkStarted()
    {
        try { Directory.CreateDirectory(folder); File.WriteAllText(Mark(current.ToString()), DateTime.UtcNow.ToString("o")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log("Update mark: " + e.Message); }
    }

    public string Script(string setup, string version, string? previous, string? reopen)
    {
        static string Q(string s) => "'" + s.Replace("'", "''") + "'";
        string exe = Path.Combine(appDir, UpdatePackage.App + ".exe");
        const string silent = "'/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/NOCANCEL'";
        return $$"""
            $ErrorActionPreference = 'Continue'
            $exe = {{Q(exe)}}
            function Write-Step($m) { Add-Content -LiteralPath {{Q(Path.Combine(folder, "obnovyavane.log"))}} -Encoding UTF8 -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $m) }
            function Get-Open { @(Get-Process {{UpdatePackage.App}} -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }).Count }
            for ($i = 0; $i -lt 30 -and (Get-Open) -gt 0; $i++) { Start-Sleep -Milliseconds 500 }
            if ((Get-Open) -gt 0) { Write-Step 'Still open, next time'; exit }
            Remove-Item -LiteralPath {{Q(Mark(version))}} -ErrorAction SilentlyContinue
            Write-Step 'Installing {{version}}'
            $p = Start-Process -FilePath {{Q(setup)}} -ArgumentList {{silent}} -Wait -PassThru
            Write-Step ('Exit code ' + $p.ExitCode)
            Start-Process -FilePath $exe -ArgumentList '--probvai' -ErrorAction SilentlyContinue
            for ($i = 0; $i -lt 60 -and -not (Test-Path -LiteralPath {{Q(Mark(version))}}); $i++) { Start-Sleep -Seconds 1 }
            if (Test-Path -LiteralPath {{Q(Mark(version))}}) { Write-Step '{{version}} started' }
            {{(previous is null ? $"else {{ Write-Step '{version} did not start; no previous installer' }}" : $$"""
            else {
              Write-Step '{{version}} did not start, going back'
              Get-Process {{UpdatePackage.App}} -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
              $p = Start-Process -FilePath {{Q(previous)}} -ArgumentList {{silent}} -Wait -PassThru
              Write-Step ('Previous version back, exit code ' + $p.ExitCode)
            }
            """)}}
            {{(reopen is null ? "" : reopen == "" ? "Start-Process -FilePath $exe" : $"Start-Process -FilePath $exe -ArgumentList {Q(reopen)}")}}
            """;
    }

    /// <summary>Пуска скрития скрипт, който надживява програмата. reopen – с какви ключове да се отвори после; null – да остане затворена.</summary>
    public bool Apply(string? reopen)
    {
        if (Ready is not { } r) return false;
        Ready = null;
        try
        {
            if (Refused(r.File, r.Version) is { } why) { log($"Update {r.Version} not installed: {why}"); Forget(r.File); return false; }
            var s = Load();
            (s.TriedVersion, s.TriedUtc) = (r.Version, DateTime.UtcNow);
            Save(s);
            string? previous = null, kept = Path.Combine(appDir, "update", $"{UpdatePackage.App}-Setup-{current}.exe");
            if (File.Exists(kept)) { previous = Path.Combine(folder, "predishna.exe"); File.Copy(kept, previous, true); }
            string script = Path.Combine(folder, "obnovi.ps1");
            File.WriteAllText(script, Script(r.File, r.Version, previous, reopen), new UTF8Encoding(true));
            Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{script}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder })?.Dispose();
            log($"Update {current} -> {r.Version}");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { log("Update: " + e.Message); return false; }
    }
}
