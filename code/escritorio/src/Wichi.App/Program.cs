using System.Runtime.InteropServices;
using Avalonia;

namespace Wichi.App;

internal static class Program
{
    [DllImport("kernel32.dll")] private static extern bool FreeConsole();

    [STAThread]
    public static void Main(string[] args)
    {
        // Al abrirse con «dotnet Wichi.dll» (Wichi.cmd) Windows crea una ventana negra de consola: se cierra enseguida.
        if (OperatingSystem.IsWindows() && !args.Contains("--consola")) { try { FreeConsole(); } catch { } }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
