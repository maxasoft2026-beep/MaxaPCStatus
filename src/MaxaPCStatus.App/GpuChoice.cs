using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace MaxaPCStatus.App;

/// <summary>Същият избор като „Настройки“ → „Екран“ → „Графики“ в Windows: само за този потребител и от следващото пускане на програмата.</summary>
static class GpuChoice
{
    const string Key = @"Software\Microsoft\DirectX\UserGpuPreferences", Strong = "GpuPreference=2;";

    public static string[] Names(Dictionary<string, string> moved) => [.. moved.Keys.Select(p => Path.GetFileNameWithoutExtension(p)).Order()];

    public static string Move(string name, Dictionary<string, string> moved)
    {
        if (PathOf(name) is not { } path) return "cannot";
        using var k = Registry.CurrentUser.CreateSubKey(Key);
        var was = k.GetValue(path) as string ?? "";
        moved.TryAdd(path, was);
        // Другите избори на реда (например за HDR) остават.
        k.SetValue(path, string.Concat(was.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(x => !x.StartsWith("GpuPreference=", StringComparison.OrdinalIgnoreCase)).Select(x => x + ";")) + Strong);
        return "moved";
    }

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
