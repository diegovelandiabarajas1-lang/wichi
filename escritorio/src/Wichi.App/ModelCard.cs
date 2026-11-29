using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Tarjeta «Modelo de IA» (modo paquete): ver si MLX ya tiene su modelo, descargarlo, elegir otro del catálogo o indicar dónde ya está.</summary>
public sealed class ModelCard : UserControl
{
    private readonly AppController _c;
    private readonly TextBlock _state = Ui.Txt("Comprobando el modelo…", 15.5, Ui.Text, FontWeight.SemiBold);
    private readonly TextBlock _msg = Ui.Txt("", 13, Ui.Muted);
    private readonly SelectableTextBlock _cli = new() { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap };
    private readonly SelectableTextBlock _log = new() { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap };
    private readonly ProgressBar _bar = new() { IsIndeterminate = true, Foreground = Ui.Primary, IsVisible = false };
    private readonly Border _logBox, _cliBox;
    private readonly WrapPanel _btns = new() { Orientation = Orientation.Horizontal };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private LocalStack.ModelStatus? _st;
    private bool _downloading, _busy, _polling, _first = true, _finishedShown;
    private string _lastLog = "";

    public ModelCard(AppController c)
    {
        _c = c;
        _logBox = new Border { Background = Ui.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(10), IsVisible = false, MaxHeight = 220,
            Child = new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = _log } };
        _cliBox = new Border { Background = Ui.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(10), IsVisible = false, MaxHeight = 160,
            Child = new ScrollViewer { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = _cli } };
        Content = Ui.Card(Ui.VStack(8,
            Ui.Txt("Modelo de IA", 16, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("El modelo pesa varios GB; se necesita internet y al menos 22 GB libres.", 13, Ui.Muted),
            _state, _msg, _btns, _bar, _logBox, _cliBox), Ui.SurfaceHigh, 16, new Thickness(16, 14));
        AttachedToVisualTree += (_, _) => { _timer.Start(); if (_first) { _first = false; _ = RefreshAsync(); } };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => { if (_downloading && !_polling) _ = PollAsync(); };
        Render();
    }

    private async Task RefreshAsync()
    {
        try
        {
            _st = await _c.Stack.ModelStatusAsync();
            _downloading = _st.Downloading;
            if (_downloading) await PollAsync();
        }
        catch (Exception e) { _msg.Text = "No pude consultar el modelo: " + e.Message; }
        Render();
    }

    private async Task PollAsync()
    {
        if (_polling) return; _polling = true;
        try
        {
            var (running, log) = await _c.Stack.ModelProgressAsync();
            _lastLog = log; _downloading = running;
            if (!running)
            {
                _st = await _c.Stack.ModelStatusAsync();
                if (log.Contains("MODELO_LISTO") && !_finishedShown) { _finishedShown = true; _ = AutoStartAsync(); }
            }
        }
        catch { }
        finally { _polling = false; Render(); }
    }

    /// <summary>Terminó la descarga: se enciende el modelo (MLX) y Wichinion y se conecta, para que no haya que hacer nada más.</summary>
    private async Task AutoStartAsync()
    {
        await Run("Modelo instalado. Encendiéndolo (la primera vez tarda un par de minutos en cargar)…", async () => await _c.Stack.StartPackageAsync() ?? "Encendido.");
        try { await _c.ConnectLocalAsync(); } catch { }
        if (_c.Api != null) Overlays.Info("Todo listo", "El modelo está instalado y encendido. Ya puedes escribirle a Wichi (la primera respuesta puede tardar mientras termina de cargar).");
    }

    private async Task Run(string what, Func<Task<string>> action)
    {
        if (_busy) return;
        _busy = true; _msg.Foreground = Ui.Accent; _msg.Text = what; Render();
        string res = "";
        try { res = await action(); } catch (Exception e) { res = "ERROR: " + e.Message; }
        _busy = false;
        _finishedShown = false;
        _msg.Foreground = res.StartsWith("ERROR") ? Ui.Error : Ui.Muted;
        _msg.Text = res.StartsWith("INICIADO") ? "Descarga iniciada." : res.StartsWith("YA_EN_CURSO") ? "Ya hay una descarga en curso." : res;
        if (res.StartsWith("INICIADO") || res.StartsWith("YA_EN_CURSO")) _downloading = true;
        await RefreshAsync();
    }

    private void Render()
    {
        _btns.Children.Clear();
        void B(string label, Action a, string kind = "tonal") { var b = Ui.Btn(label, a, kind); b.IsEnabled = !_busy; b.Margin = new Thickness(0, 0, 8, 4); _btns.Children.Add(b); }
        bool done = !_downloading && _lastLog.Contains("MODELO_LISTO");
        bool error = !_downloading && _lastLog.Contains("MODELO_ERROR");
        bool ready = _st?.Ready == true || done;

        if (_downloading) { _state.Text = "Descargando el modelo…"; _state.Foreground = Ui.Accent; }
        else if (error) { _state.Text = "La descarga falló"; _state.Foreground = Ui.Error; }
        else if (ready) { _state.Text = "Modelo listo" + (string.IsNullOrEmpty(_st?.Dir) ? "" : " · " + _st!.Dir); _state.Foreground = Ui.Green; }
        else if (_st == null) { _state.Text = "Comprobando el modelo…"; _state.Foreground = Ui.Muted; }
        else { _state.Text = "Sin modelo"; _state.Foreground = new SolidColorBrush(Color.Parse("#F2C94C")); }

        _bar.IsVisible = _downloading;
        _log.Text = _lastLog; _logBox.IsVisible = _lastLog.Length > 0 && (_downloading || error || done);
        _cli.Text = _st?.ColiStatus ?? ""; _cliBox.IsVisible = !string.IsNullOrWhiteSpace(_st?.ColiStatus);

        if (_downloading) B("Cancelar", () => _ = Run("Cancelando…", () => _c.Stack.ModelCancelAsync()), "danger");
        else
        {
            if (ready) B("Encender el modelo", () => _ = Run("Encendiendo el modelo (MLX) y Wichinion…", async () => await _c.Stack.StartPackageAsync() ?? "Encendido."), "primary");
            B(error ? "Reintentar" : "Descargar el recomendado", () => _ = Run("Iniciando la descarga…", () => _c.Stack.ModelDownloadAsync(null)), ready ? "tonal" : "primary");
            B("Elegir otro del catálogo…", () => _ = ShowCatalogAsync());
            B("Ya tengo un modelo…", () => _ = PickFolderAsync());
        }
        B("↻ Actualizar", () => _ = RefreshAsync());
    }

    private async Task ShowCatalogAsync()
    {
        _msg.Foreground = Ui.Accent; _msg.Text = "Leyendo el catálogo…";
        var text = await _c.Stack.ModelCatalogAsync();
        _msg.Text = "";
        Grid? layer = null;
        var id = Ui.Input("Escribe el id del modelo (tal como sale en la lista)");
        var list = new SelectableTextBlock { Text = text.Length > 0 ? text : "(el catálogo no devolvió nada)", FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap };
        var scroll = new ScrollViewer { MaxHeight = 340, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = list };
        layer = Overlays.Show(Ui.VStack(12,
            Ui.Txt("Catálogo de modelos", 18, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("Se indica cuáles caben en este Mac. Escribe el id del que quieras descargar.", 13, Ui.Muted),
            new Border { Background = Ui.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(10), Child = scroll },
            id,
            Overlays.Buttons(Ui.Btn("Cerrar", () => Overlays.Close(layer!), "text"),
                Ui.Btn("Descargar", () => { var v = (id.Text ?? "").Trim(); if (v.Length == 0) return; Overlays.Close(layer!); _ = Run("Iniciando la descarga…", () => _c.Stack.ModelDownloadAsync(v)); }, "primary"))), 640);
    }

    private async Task PickFolderAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top == null) return;
        var r = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Carpeta donde ya está el modelo", AllowMultiple = false });
        var path = r.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrEmpty(path)) return;
        await Run("Comprobando el modelo de esa carpeta…", () => _c.Stack.ModelUseAsync(path));
    }
}
