using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using System.Text.Json.Nodes;
using Wichi.Core;

namespace Wichi.App;

/// <summary>
/// Estado de los dos conectores que Wichi puede usar fuera del chat: «Navegador» (tu Chrome, con la extensión) y «VM» (el escritorio virtual).
/// Los interruptores de arriba a la derecha los encienden y apagan: apagados, el modelo ni los ve. Apagar la VM además detiene su contenedor (no gasta RAM).
/// </summary>
public sealed class Herramientas
{
    private readonly AppController _c;
    /// <summary>Id de la conversación abierta (o de su conversación madre): la pantalla de la VM que se muestra es la suya.</summary>
    public string? SesionActualId => _c.Current?.Id;
    public Api? Api => _c.Api;
    public bool NavegadorExiste, NavegadorOn, VmInstalada, VmOn, Ocupado;
    public event Action? Cambio;

    public Herramientas(AppController c)
    {
        _c = c;
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        t.Tick += (_, _) => { if (!Ocupado) _ = RefrescarAsync(); };
        t.Start();
        c.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppController.ServerOn)) _ = RefrescarAsync(); };
        _ = RefrescarAsync();
    }

    public async Task RefrescarAsync()
    {
        bool nExiste = false, nOn = false, vInst = false, vOn = false;
        try
        {
            if (_c.Api != null && _c.ServerOn)
            {
                var j = (await _c.Api.GetAsync("/api/wichi/conectores"))?["data"];
                if (j?["navegador"] is JsonNode n) { nExiste = true; nOn = n["activo"]?.GetValue<bool>() == true; }
                var pantallaActiva = j?["pantalla"]?["activo"]?.GetValue<bool>() == true;
                var st = await _c.Stack.VmStateAsync();
                vInst = st != "no";
                vOn = st == "encendida" && pantallaActiva;
            }
            else
            {
                var st = await _c.Stack.VmStateAsync();
                vInst = st != "no"; vOn = st == "encendida";
            }
        }
        catch { /* se queda como estaba */ return; }
        if (nExiste == NavegadorExiste && nOn == NavegadorOn && vInst == VmInstalada && vOn == VmOn) return;
        NavegadorExiste = nExiste; NavegadorOn = nOn; VmInstalada = vInst; VmOn = vOn; _c.VmActiva = vOn;
        Dispatcher.UIThread.Post(() => Cambio?.Invoke());
    }

    private async Task PonerConectorAsync(string nombre, bool activo)
    {
        if (_c.Api == null) return;
        try { await _c.Api.CallAsync("PUT", "/api/wichi/conectores/" + nombre, new JsonObject { ["activo"] = activo }); } catch { /* el servidor puede no ser Wichinion nuevo */ }
    }

    public async Task SetNavegadorAsync(bool on)
    {
        Ocupado = true;
        try { await PonerConectorAsync("navegador", on); NavegadorOn = on; }
        finally { Ocupado = false; Dispatcher.UIThread.Post(() => Cambio?.Invoke()); }
    }

    public async Task SetVmAsync(bool on)
    {
        Ocupado = true;
        try
        {
            if (on)
            {
                if (!await _c.Stack.VmSetAsync(true)) { _c.Notice = "No pude encender el escritorio virtual (¿Docker está abierto?)."; return; }
                await PonerConectorAsync("pantalla", true);
                VmOn = true; _c.VmActiva = true;
            }
            else
            {
                await PonerConectorAsync("pantalla", false);
                await _c.Stack.VmSetAsync(false);
                VmOn = false; _c.VmActiva = false;
            }
        }
        finally { Ocupado = false; Dispatcher.UIThread.Post(() => Cambio?.Invoke()); }
    }

    /// <summary>URL para que el usuario entre directo a la VM por su navegador (nunca por el modelo). Null si no se pudo.</summary>
    public Task<string?> VmVncUrlAsync(string? sesion = null) => _c.Stack.VmVncUrlAsync(sesion);
}

/// <summary>Los dos interruptores de arriba a la derecha.</summary>
public sealed class InterruptoresBar : Border
{
    private readonly Herramientas _h;
    private readonly ToggleSwitch _nav = new() { OnContent = "", OffContent = "" };
    private readonly ToggleSwitch _vm = new() { OnContent = "", OffContent = "" };
    private bool _poniendo;

    public InterruptoresBar(Herramientas h)
    {
        _h = h;
        Background = Ui.Surface; BorderBrush = Ui.Border; BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(12);
        Padding = new Thickness(12, 4); HorizontalAlignment = HorizontalAlignment.Right; VerticalAlignment = VerticalAlignment.Top; Margin = new Thickness(0, 10, 14, 0);
        ToolTip.SetTip(_nav, "Navegador: deja que Wichi use tu Chrome (extensión «Wichi in Chrome»). Apagado, Wichi no lo ve.");
        ToolTip.SetTip(_vm, "VM: enciende el escritorio virtual y lo muestra a la derecha. Apagado, no gasta memoria.");
        var fila = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        fila.Children.Add(Par("Navegador", _nav));
        fila.Children.Add(Par("VM", _vm));
        Child = fila;
        _nav.IsCheckedChanged += (_, _) => { if (!_poniendo) _ = _h.SetNavegadorAsync(_nav.IsChecked == true); };
        _vm.IsCheckedChanged += (_, _) => { if (!_poniendo) _ = _h.SetVmAsync(_vm.IsChecked == true); };
        h.Cambio += Sync;
        Sync();
    }

    private static Control Par(string nombre, ToggleSwitch sw)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        p.Children.Add(Ui.Txt(nombre, 12.5, Ui.Muted, FontWeight.SemiBold, false));
        sw.VerticalAlignment = VerticalAlignment.Center; sw.MinWidth = 0; sw.Margin = new Thickness(0);
        p.Children.Add(sw);
        return p;
    }

    private void Sync()
    {
        _poniendo = true;
        _nav.IsChecked = _h.NavegadorOn; _nav.IsEnabled = _h.NavegadorExiste;
        _vm.IsChecked = _h.VmOn; _vm.IsEnabled = _h.VmInstalada;
        _poniendo = false;
    }
}

/// <summary>Panel de la derecha: la pantalla de la VM en vivo con controles nativos (clic, escribir, teclas, zoom). Controla la VM desde la misma app, sin abrir una web externa.</summary>
public sealed class VmPanel : Border
{
    private const double AnchoBase = 400;
    private readonly Herramientas _h;
    private readonly Image _img = new() { Stretch = Stretch.Fill };
    private readonly Canvas _capa = new() { IsHitTestVisible = false };
    private readonly Control _puntero;
    private readonly TextBlock _estado = Ui.Txt("", 12, Ui.Muted);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private bool _pidiendo;
    private Bitmap? _ultimo;
    private double _zoom = 1.0;
    private double _anchoActual;
    private readonly ScrollViewer _scroll;
    private readonly Grid _pantalla;
    private readonly TextBlock _zoomTxt = Ui.Txt("100%", 10, Ui.Muted, wrap: false);
    private readonly Border _interior;

    public VmPanel(Herramientas h)
    {
        _h = h;
        Background = Ui.Side; BorderBrush = Ui.Border; BorderThickness = new Thickness(1, 0, 0, 0);
        _puntero = CrearPuntero();
        _puntero.IsVisible = false;
        _capa.Children.Add(_puntero);

        _anchoActual = AnchoBase;
        _pantalla = new Grid { Width = _anchoActual, Height = _anchoActual * 800 / 1280 };
        _pantalla.Children.Add(_img);
        _pantalla.Children.Add(_capa);
        _interior = new Border { Child = _pantalla, BorderBrush = Ui.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center };
        _scroll = new ScrollViewer { Content = _interior, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };

        // Clic en la pantalla → enviar coordenadas al servidor
        _pantalla.PointerPressed += async (_, e) =>
        {
            if (!_h.VmOn) return;
            var pt = e.GetPosition(_pantalla);
            var x = (int)(pt.X / _pantalla.Width * 1280);
            var y = (int)(pt.Y / _pantalla.Height * 800);
            try
            {
                await _h.Api?.PostAsync("/api/wichi/pantalla/clic", new JsonObject { ["x"] = x, ["y"] = y })!;
            }
            catch { }
        };

        // Teclado: capturar escritura de texto
        _pantalla.KeyDown += async (_, e) =>
        {
            if (!_h.VmOn) return;
            try
            {
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    await _h.Api?.PostAsync("/api/wichi/pantalla/tecla", new JsonObject { ["tecla"] = "Enter" })!;
                }
                else if (e.Key == Avalonia.Input.Key.Back)
                {
                    await _h.Api?.PostAsync("/api/wichi/pantalla/tecla", new JsonObject { ["tecla"] = "Backspace" })!;
                }
                else if (e.Key == Avalonia.Input.Key.Space)
                {
                    await _h.Api?.PostAsync("/api/wichi/pantalla/tecla", new JsonObject { ["tecla"] = " " })!;
                }
                else if (!string.IsNullOrEmpty(e.Key.ToString()) && e.Key.ToString().Length == 1)
                {
                    await _h.Api?.PostAsync("/api/wichi/pantalla/escribir", new JsonObject { ["texto"] = e.Key.ToString() })!;
                }
            }
            catch { }
        };
        _pantalla.Focusable = true;

        var cab = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(14, 8, 14, 8) };
        cab.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = Ui.Green, VerticalAlignment = VerticalAlignment.Center });
        cab.Children.Add(Ui.Txt("Escritorio virtual", 14, Ui.Text, FontWeight.SemiBold, false));

        var btnZoomMas = Ui.Btn("+", () => AjustarZoom(0.25), "tonal");
        var btnZoomMenos = Ui.Btn("−", () => AjustarZoom(-0.25), "tonal");
        var btnReset = Ui.Btn("1:1", () => SetZoom(1.0), "tonal");
        ToolTip.SetTip(btnZoomMas, "Agrandar pantalla");
        ToolTip.SetTip(btnZoomMenos, "Encoger pantalla");
        ToolTip.SetTip(btnReset, "Tamaño real (100%)");
        cab.Children.Add(btnZoomMenos); cab.Children.Add(_zoomTxt); cab.Children.Add(btnZoomMas); cab.Children.Add(btnReset);

        var ayuda = Ui.Txt("Clic para interactuar · Escribe para enviar texto · Foco necesario", 10, Ui.Muted, wrap: false);
        cab.Children.Add(ayuda);

        var col = new StackPanel { Spacing = 8 };
        col.Children.Add(cab); col.Children.Add(_scroll);
        _estado.Margin = new Thickness(14, 0); col.Children.Add(_estado);
        Child = col;

        _timer.Tick += async (_, _) => await TickAsync();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    private void AjustarZoom(double delta)
    {
        SetZoom(Math.Clamp(_zoom + delta, 0.5, 3.0));
    }

    private void SetZoom(double z)
    {
        _zoom = z;
        _zoomTxt.Text = Math.Round(_zoom * 100) + "%";
        _pantalla.Width = AnchoBase * _zoom;
        _pantalla.Height = AnchoBase * 800 / 1280 * _zoom;
        _interior.Width = AnchoBase * _zoom;
        _interior.Height = AnchoBase * 800 / 1280 * _zoom;
    }

    /// <summary>Flecha verde (el puntero de Wichi) con su etiqueta.</summary>
    private static Control CrearPuntero()
    {
        var flecha = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M0,0 L0,17 L4.2,13.2 L7,19.5 L9.6,18.4 L6.9,12.2 L12.5,12.2 Z"),
            Fill = Ui.Primary, Stroke = Brushes.White, StrokeThickness = 1.2,
            Effect = new Avalonia.Media.DropShadowEffect { BlurRadius = 6, OffsetX = 0, OffsetY = 1, Color = Colors.Black, Opacity = 0.6 },
        };
        var chip = new Border { Background = Ui.Primary, CornerRadius = new CornerRadius(6), Padding = new Thickness(5, 1), Margin = new Thickness(11, 17, 0, 0), Child = Ui.Txt("Wichi", 10, Ui.OnPrimary, FontWeight.Bold, false) };
        var g = new Grid { Width = 60, Height = 38 };
        g.HorizontalAlignment = HorizontalAlignment.Left; g.VerticalAlignment = VerticalAlignment.Top;
        flecha.HorizontalAlignment = HorizontalAlignment.Left; flecha.VerticalAlignment = VerticalAlignment.Top;
        chip.HorizontalAlignment = HorizontalAlignment.Left; chip.VerticalAlignment = VerticalAlignment.Top;
        g.Children.Add(flecha); g.Children.Add(chip);
        return g;
    }

    private async Task TickAsync()
    {
        if (_pidiendo || !IsVisible) return;
        _pidiendo = true;
        try
        {
            var sid = _h.SesionActualId;
            var r = await Task.Run(() => LocalStack.VmViewAsync(sid));
            if (r is not { } v)
            {
                _estado.Text = !_h.VmOn ? "" : sid != null ? "Esta conversación todavía no usó la VM (cada chat tiene su propia pantalla)." : "Esperando la imagen de la VM…";
                _puntero.IsVisible = false;
                return;
            }
            using (var ms = new MemoryStream(v.Jpeg)) { var bmp = new Bitmap(ms); _img.Source = bmp; _ultimo?.Dispose(); _ultimo = bmp; }
            _estado.Text = "En vivo · el puntero verde es el de Wichi";
            if (v.X >= 0 && v.Y >= 0)
            {
                Canvas.SetLeft(_puntero, v.X * _pantalla.Width / v.W);
                Canvas.SetTop(_puntero, v.Y * _pantalla.Height / v.H);
                _puntero.IsVisible = true;
            }
        }
        catch { /* siguiente vuelta */ }
        finally { _pidiendo = false; }
    }
}
