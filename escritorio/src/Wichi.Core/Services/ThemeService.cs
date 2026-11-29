using System.Runtime.InteropServices;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IThemeService"/> que gestiona el tema visual
/// de la interfaz (claro, oscuro o sistema).</summary>
public sealed class ThemeService : IThemeService
{
    public string CurrentTheme { get; set; } = "system";

    public IReadOnlyList<string> AvailableThemes => new List<string> { "system", "dark", "light" }.AsReadOnly();

    public Task<bool> SetThemeAsync(string theme)
    {
        if (!AvailableThemes.Contains(theme)) return Task.FromResult(false);
        CurrentTheme = theme;
        return Task.FromResult(true);
    }

    public string DetectSystemTheme()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                if (key != null)
                {
                    var appsUseLightTheme = key.GetValue("AppsUseLightTheme");
                    if (appsUseLightTheme is int val)
                        return val == 1 ? "light" : "dark";
                }
            }
            catch { }
            return "dark";
        }
        else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            try
            {
                var res = System.Diagnostics.Process.Start("osascript", "-e \"tell application \"System Events\" to tell appearance preferences to get dark mode\"")?.StandardOutput.ReadToEnd();
                if (res?.Contains("true") == true) return "dark";
            }
            catch { }
            return "dark";
        }
        else
        {
            try
            {
                var res = System.Diagnostics.Process.Start("gsettings", "get org.gnome.desktop.interface color-scheme")?.StandardOutput.ReadToEnd();
                if (res?.Contains("dark") == true) return "dark";
            }
            catch { }
            return "dark";
        }
        return "dark";
    }
}
