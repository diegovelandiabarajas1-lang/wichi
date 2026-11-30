using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Ventana principal: panel lateral + pantalla actual + ventanas emergentes (permisos, servidor apagado, avisos).</summary>
public sealed class MainWindow : Window
{
    private readonly AppController _c;
    private readonly Sidebar _side;
    private readonly ContentControl _body = new();
    private readonly Grid _overlays = new();
    private readonly ChatView _chat;
    private readonly Herramientas _herr;
    private readonly VmPanel _vmPanel;
    private readonly StackPanel _toasts = new() { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 18, 18) };
    private Grid? _permLayer, _offLayer, _wakeLayer, _errLayer, _equipoColibriLayer;
    private string? _permShown;
    private AppScreen? _shownScreen;
    private bool? _shownKey;

    public MainWindow(AppController c)
    {
        _c = c;
        Title = "Wichi"; Width = 1240; Height = 820; MinWidth = 880; MinHeight = 560;
        Background = Ui.Bg;
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi-256.png")));
        _side = new Sidebar(c);
        _chat = new ChatView(c);
        Overlays.Host = _overlays;
        c.IsWindowActive = () => IsActive;

        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        main.Children.Add(_side);
        Grid.SetColumn(_body, 1); main.Children.Add(_body);
        // Escritorio virtual en vivo (derecha) e interruptores Navegador / VM (arriba a la derecha)
        _herr = new Herramientas(c);
        _vmPanel = new VmPanel(_herr) { IsVisible = false };
        Grid.SetColumn(_vmPanel, 2); main.Children.Add(_vmPanel);
        void SyncVm() => _vmPanel.IsVisible = _herr.VmOn && _c.Screen == AppScreen.Chat && c.Api != null;
        _herr.Cambio += SyncVm;
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Screen)) SyncVm(); };
        var root = new Grid();
        root.Children.Add(main);
        var barra = new InterruptoresBar(_herr) { ZIndex = 5, IsVisible = c.Api != null };
        c.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppController.ServerOn) or nameof(AppController.Screen)) barra.IsVisible = c.Api != null && c.Screen is AppScreen.Chat or AppScreen.Home or AppScreen.History; };
        root.Children.Add(barra);
        root.Children.Add(_toasts);
        root.Children.Add(_overlays);
        // Tamaño de la interfaz (Ajustes → Apariencia): se aplica a todo, incluidos avisos y ventanas emergentes
        var zoom = new LayoutTransformControl { Child = root, LayoutTransform = new ScaleTransform(c.UiScale, c.UiScale) };
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.UiScale)) zoom.LayoutTransform = new ScaleTransform(c.UiScale, c.UiScale); };
        Content = zoom;
        AddHandler(KeyDownEvent, OnKeys, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        c.PropertyChanged += OnCtl;
        c.Permissions.CollectionChanged += (_, _) => SyncDialogs();
        Navigate();
        SyncDialogs();

        // Arrastrar archivos a la ventana = adjuntarlos
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (c.Api == null) return;
            foreach (var f in e.Data.GetFiles() ?? Enumerable.Empty<Avalonia.Platform.Storage.IStorageItem>())
            {
                var p = f.TryGetLocalPath();
                if (p == null) continue;
                var a = AttachReader.FromFile(p);
                if (a != null) c.AddAttachment(a); else c.Notice = $"No se pudo adjuntar «{Path.GetFileName(p)}» (muy grande o ilegible).";
            }
        });
        Activated += (_, _) => { if (c.Api != null) _ = c.OnForegroundAsync(); };
    }

    /// <summary>Atajos de teclado de toda la app (la lista está en Atajos; se muestra en Ajustes → Atajos de teclado).</summary>
    private void OnKeys(object? s, KeyEventArgs e)
    {
        if (_c.Screen is AppScreen.Account or AppScreen.Connect or AppScreen.Setup or AppScreen.Mode or AppScreen.LocalChoice or AppScreen.CloudChoice or AppScreen.Vps) return;
        if (e.Key == Key.Escape && _c.Busy && _c.Screen == AppScreen.Chat && _overlays.Children.Count == 0) { _ = _c.InterruptAsync(); e.Handled = true; return; }
        foreach (var d in Atajos.Lista)
        {
            if (!d.Coincide(e)) continue;
            if (d.NecesitaServidor && _c.Api == null) return;
            d.Hacer(_c);
            e.Handled = true;
            return;
        }
    }

    private void OnCtl(object? s, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppController.Screen): case nameof(AppController.NeedsKey): case nameof(AppController.WelcomeDismissed): case nameof(AppController.RestoringKey):
                Navigate(); break;
            case nameof(AppController.PcOffDialog): case nameof(AppController.Waking): case nameof(AppController.Error):
                SyncDialogs(); break;
            case nameof(AppController.Notice):
                if (_c.Notice is { Length: > 0 } n) { Toast(n); _c.Notice = null; }
                break;
            case nameof(AppController.RestoredChats):
                if (_c.RestoredChats > 0) { Toast($"Se restauraron {_c.RestoredChats} conversación(es) en el servidor desde la copia de este equipo."); _c.RestoredChats = 0; }
                break;
            case nameof(AppController.RestoredKey):
                if (_c.RestoredKey) { Toast("El servidor se reinició: se volvió a poner tu clave de NVIDIA."); _c.RestoredKey = false; }
                break;
            case nameof(AppController.KeySavedNote):
                if (_c.KeySavedNote) { Toast("Clave de NVIDIA guardada en el servidor."); _c.KeySavedNote = false; }
                break;
        }
    }

    private void Navigate()
    {
        var s = _c.Screen;
        var welcome = s == AppScreen.Home && _c.NeedsKey == true && !_c.WelcomeDismissed && !_c.RestoringKey;
        _side.IsVisible = s is AppScreen.Home or AppScreen.Chat or AppScreen.History or AppScreen.Settings or AppScreen.LocalStack or AppScreen.Usage or AppScreen.Vault or AppScreen.Proyectos or AppScreen.Perfil or AppScreen.ProveedoresModelos;
        Control view = s switch
        {
            AppScreen.Account => new AccountView(_c),
            AppScreen.Mode => new ModeView(_c),
            AppScreen.LocalChoice => new LocalChoiceView(_c),
            AppScreen.CloudChoice => new CloudChoiceView(_c),
            AppScreen.Vps => new VpsView(_c),
            AppScreen.Connect => new ConnectView(_c),
            AppScreen.Setup => new SetupView(_c),
            AppScreen.Home => welcome ? new WelcomeKeyView(_c) : new HomeView(_c),
            AppScreen.Chat => _chat,
            AppScreen.History => new HistoryView(_c),
            AppScreen.Settings => new SettingsView(_c, _c.SettingsSection),
            AppScreen.LocalStack => new LocalStackView(_c),
            AppScreen.Usage => new UsageView(_c),
            AppScreen.Vault => new VaultView(_c),
            AppScreen.Proyectos => new ProyectosView(_c),
            AppScreen.Perfil => new SettingsView(_c, _c.SettingsSection ?? "agentes"),
            AppScreen.ProveedoresModelos => new ProveedoresModelosView(_c),
            _ => new Border(),
        };
        _body.Content = view;
        _shownScreen = s; _shownKey = _c.NeedsKey;
    }

    private void SyncDialogs()
    {
        // Permisos (en cualquier pantalla: un agente puede quedar esperando en otra sesión)
        var p = _c.Screen != AppScreen.Connect ? _c.Permissions.FirstOrDefault() : null;
        if (p?.Id != _permShown)
        {
            if (_permLayer != null) { Overlays.Close(_permLayer); _permLayer = null; }
            _permShown = p?.Id;
            if (p != null)
            {
                Control more = _c.Permissions.Count > 1 ? Ui.Txt($"Hay {_c.Permissions.Count - 1} más en espera.", 12, Ui.Muted) : new Border();
                var card = Ui.VStack(10,
                    Ui.Txt("El agente pide permiso", 18, Ui.Text, FontWeight.SemiBold),
                    Ui.Txt("Sesión: " + _c.SessionTitle(p.SessionId), 12.5, Ui.Muted),
                    Ui.Txt(p.Action, 16, Ui.Text, FontWeight.SemiBold),
                    p.Message.Length > 0 ? (Control)Ui.Txt(p.Message, 13.5, Ui.Muted) : new Border());
                foreach (var r in p.Resources.Take(6)) card.Children.Add(new SelectableTextBlock { Text = r, FontFamily = Ui.Mono, FontSize = 12.5, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap });
                card.Children.Add(more);
                card.Children.Add(Overlays.Buttons(
                    Ui.Btn("Rechazar", () => _ = _c.ReplyPermissionAsync(p, "reject"), "danger"),
                    Ui.Btn("Siempre", () => _ = _c.ReplyPermissionAsync(p, "always")),
                    Ui.Btn("Una vez", () => _ = _c.ReplyPermissionAsync(p, "once"), "primary")));
                _permLayer = Overlays.Show(card, 520);
            }
        }

        // Servidor apagado / desconectado
        if (_c.PcOffDialog && _c.Screen != AppScreen.Connect && _offLayer == null)
        {
            var cloud = _c.IsCloudServer;
            var card = Ui.VStack(12,
                Ui.Txt(cloud ? "Servidor dormido" : "PC desconectada", 18, Ui.Text, FontWeight.SemiBold),
                Ui.Txt(cloud ? "Lo siento, el servidor en la nube está dormido o desconectado." : "Lo siento, la PC/Backend está apagado/desconectado.", 14, Ui.Text),
                Ui.Txt(cloud ? "Pulsa Encender: despertarlo tarda cerca de 1 minuto." : "Enciéndelo (y revisa que estés en la misma red) y pulsa Reintentar.", 12.5, Ui.Muted),
                Overlays.Buttons(
                    Ui.Btn("Cerrar", () => _c.PcOffDialog = false, "text"),
                    Ui.Btn(cloud ? "Encender" : "Reintentar", () => { _c.PcOffDialog = false; if (cloud) _ = _c.WakeAsync(); else _ = _c.OnForegroundAsync(); }, "primary")));
            _offLayer = Overlays.Show(card);
        }
        else if ((!_c.PcOffDialog || _c.Screen == AppScreen.Connect) && _offLayer != null) { Overlays.Close(_offLayer); _offLayer = null; }

        // Despertando
        if (_c.Waking && _wakeLayer == null)
        {
            _wakeLayer = Overlays.Show(Ui.VStack(12,
                Ui.Txt("Encendiendo el servidor…", 18, Ui.Text, FontWeight.SemiBold),
                Ui.Txt("El servidor gratuito estaba dormido. Puede tardar cerca de 1 minuto.", 14, Ui.Muted),
                new ProgressBar { IsIndeterminate = true, Foreground = Ui.Primary }));
        }
        else if (!_c.Waking && _wakeLayer != null) { Overlays.Close(_wakeLayer); _wakeLayer = null; }

        // Aviso de error (fuera de la pantalla de conexión, donde se muestra en línea)
        if (_c.Error is { Length: > 0 } err && _c.Screen != AppScreen.Connect)
        {
            if (_errLayer != null) Overlays.Close(_errLayer);
            _errLayer = Overlays.Info("Aviso", err, "Cerrar", () => { _c.Error = null; _errLayer = null; });
        }
        else if (_c.Error == null && _errLayer != null) { Overlays.Close(_errLayer); _errLayer = null; }

        // Aviso de Modo Equipo + Colibri en serie (con botón directo a Ajustes → Colibrí → Equipo)
        if (_c.AvisoEquipoColibri is { Length: > 0 } avisoEq && _equipoColibriLayer == null)
            _equipoColibriLayer = Overlays.Decide("Equipo y Colibrí", avisoEq, "Ir a Ajustes de Colibrí",
                onOk: () => { _c.AvisoEquipoColibri = null; _equipoColibriLayer = null; _c.OpenLocalStack(); },
                onCancel: () => { _c.AvisoEquipoColibri = null; _equipoColibriLayer = null; });
        else if (_c.AvisoEquipoColibri == null && _equipoColibriLayer != null) { Overlays.Close(_equipoColibriLayer); _equipoColibriLayer = null; }
    }

    public void Toast(string text)
    {
        var t = new Border
        {
            Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 11), MaxWidth = 420,
            Child = Ui.Txt(text, 13.5, Ui.Text),
        };
        _toasts.Children.Add(t);
        DispatcherTimer.RunOnce(() => _toasts.Children.Remove(t), TimeSpan.FromSeconds(5));
    }
}
