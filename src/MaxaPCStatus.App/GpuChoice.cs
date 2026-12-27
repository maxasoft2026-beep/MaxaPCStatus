using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace MaxaPCStatus.App;

/// <summary>Същият избор като „Настройки“ → „Екран“ → „Графики“ в Windows: само за този потребител и от следващото пускане на програмата.</summary>
static class GpuChoice
{
    const string Key = @"Software\Microsoft\DirectX\UserGpuPreferences", Pref = "GpuPreference=";

    public static string[] Names(Dictionary<string, string> moved) => [.. moved.Keys.Select(p => Path.GetFileNameWithoutExtension(p)).Order()];

    /// <summary>Какво е избрано сега в Windows, и извън тази програма: 1 – вградената (пести ток), 2 – по-силната; без избор го няма в списъка.</summary>
    public static Dictionary<string, int> Prefs()
    {
        var all = new Dictionary<string, int>();
        using var k = Registry.CurrentUser.OpenSubKey(Key);
        foreach (var path in k?.GetValueNames() ?? [])
            if (k!.GetValue(path) is string v && v.Split(';').FirstOrDefault(x => x.StartsWith(Pref, StringComparison.OrdinalIgnoreCase)) is { } p && int.TryParse(p[Pref.Length..], out int n) && n is 1 or 2 && path.Contains('\\'))
                all[Path.GetFileNameWithoutExtension(path).ToLowerInvariant()] = n;
        return all;
    }

    /// <summary>pref: 0 – Windows решава, 1 – вградената, 2 – по-силната.</summary>
    public static string Move(string name, int pref, Dictionary<string, string> moved)
    {
        if (pref is < 0 or > 2 || PathOf(name) is not { } path) return "cannot";
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        var was = k.GetValue(path) as string ?? "";
        moved.TryAdd(path, was);
        string now = With(was, pref);
        if (now == "") k.DeleteValue(path, false); else k.SetValue(path, now);
        if (now == moved[path]) moved.Remove(path);
        return "moved";
    }

    /// <summary>Другите избори на реда (например за HDR) остават.</summary>
    public static string With(string was, int pref) =>
        string.Concat(was.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(x => !x.StartsWith(Pref, StringComparison.OrdinalIgnoreCase)).Select(x => x + ";")) + (pref > 0 ? $"{Pref}{pref};" : "");

    public static string Restore(string name, Dictionary<string, string> moved)
    {
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        foreach (var (path, was) in moved.Where(p => Path.GetFileNameWithoutExtension(p.Key).Equals(name, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            if (was == "") k.DeleteValue(path, false); else k.SetValue(path, was);
            moved.Remove(path);
        }
        return "restored";
    }

    /// <summary>При махане на програмата: всичко преместено оттук става както е било. Вика го деинсталаторът.</summary>
    public static void RestoreAll(Dictionary<string, string> moved)
    {
        foreach (var name in Names(moved).Distinct(StringComparer.OrdinalIgnoreCase)) Restore(name, moved);
    }

    /// <summary>Частите на Windows и приложенията от Store не се местят оттук.</summary>
    static string? PathOf(string name)
    {
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
                try
                {
                    if (p.MainModule?.FileName is { } f && !f.StartsWith(windows, StringComparison.OrdinalIgnoreCase) && !f.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)) return f;
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        return null;
    }
}
