using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Wichi.Core;

namespace Wichi.App;

public sealed class App : Application
{
    public AppController Controller { get; set; } = null!;

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Controller = new AppController { Notifier = new DesktopNotifier() };
            var win = new MainWindow(Controller);
            desktop.MainWindow = win;
            win.Opened += (_, _) => AutomationGuard.Install(win);
            // Aviso de novedades (ventana ya lista; en segundo plano, no bloquea el arranque).
            win.Opened += (_, _) => NovedadesOverlay.MostrarSiHayAsync(Controller);
            // Si ya hay un servidor guardado, se reconecta solo.
            // Paquete de macOS: servidor propio (Wichinion) por variables de entorno; tiene prioridad sobre el último guardado.
            if (Controller.ApplyAutoServer()) win.Opened += (_, _) => _ = Controller.ConnectAsync();
            else if (Controller.Screen == AppScreen.Connect && Controller.ServerUrl.Length > 0 && Controller.Password.Length > 0)
                win.Opened += (_, _) => _ = Controller.ConnectAsync();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
