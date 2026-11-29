using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>«Sin Docker (motor propio)»: prende Wichinion como proceso hijo, descarga y arranca Colibri y muestra el estado del modelo.</summary>
public sealed class OwnStackView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _body = new() { Spacing = 10 };
    private readonly TextBlock _msg = Ui.Txt("", 13, Ui.Muted);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private OwnState? _s;
    private bool _busy, _first = true, _refreshing;
    private bool _instalandoColibri;
    private readonly TextBlock _instalandoTxt = Ui.Txt("", 13, Ui.Muted);
    private readonly ProgressBar _instalandoBarra = new() { Minimum = 0, Maximum = 1, Foreground = Ui.Primary };

    public OwnStackView(AppController c)
    {
        _c = c;
        Content = Ui.Card(Ui.VStack(10,
            Ui.Txt("Sin Docker (motor propio)", 16, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("Wichinion es el servidor propio de Wichi y Colibri el modelo que corre en este PC. Usa tu tarjeta gráfica si la detecta (si no, usa el procesador). Se prenden desde aquí, sin contenedor. Todo escucha solo en 127.0.0.1 y las claves quedan en archivos de la carpeta «datos», nunca a la vista.", 13, Ui.Muted),
            _msg, _body), Ui.SurfaceHigh, 18, new Thickness(18));
        AttachedToVisualTree += (_, _) => { _timer.Start(); if (_first) { _first = false; _ = RefreshAsync(); } };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => { if (!_busy) _ = RefreshAsync(); };
        Render();
    }

    private async Task RefreshAsync()
    {
        if (_refreshing) return; _refreshing = true;
        try { _s = await _c.Own.CheckAsync(); } catch (Exception e) { _msg.Foreground = Ui.Error; _msg.Text = "No pude comprobar el estado: " + e.Message; }
        finally { _refreshing = false; }
        _timer.Interval = TimeSpan.FromSeconds(_s is { ModelDownloading: true } or { ModelLoading: true } ? 3 : 8);
        Render();
    }

    private async Task RunAsync(string what, Func<Task<string?>> action)
    {
        if (_busy) return;
        _busy = true; _msg.Foreground = Ui.Accent; _msg.Text = what; Render();
        string? err = null;
        try { err = await action(); } catch (Exception e) { err = e.Message; }
        _busy = false;
        _msg.Foreground = err == null ? Ui.Muted : Ui.Error; _msg.Text = err ?? "";
        await RefreshAsync();
    }

    private static string Gb(long b) => (b / 1e9).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("es-CO")) + " GB";

    private Control Row(string title, string about, Level level, string detail, params (string Label, Action Do, string Kind)[] buttons)
    {
        var dot = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center,
            Background = level switch { Level.Ok => Ui.Green, Level.Stopped => new SolidColorBrush(Color.Parse("#F2C94C")), Level.Missing => Ui.Error, _ => Ui.Muted } };
        var lv = Ui.Txt(level switch { Level.Ok => "Listo", Level.Stopped => "Apagado", Level.Missing => "Falta", _ => "…" }, 12.5, level == Level.Ok ? Ui.Green : Ui.Muted, FontWeight.SemiBold, false);
        lv.VerticalAlignment = VerticalAlignment.Center;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        head.Children.Add(dot);
        var names = Ui.VStack(0, Ui.Txt(title, 15, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(about, 12.5, Ui.Muted));
        names.Margin = new Thickness(12, 0); Grid.SetColumn(names, 1); head.Children.Add(names);
        Grid.SetColumn(lv, 2); head.Children.Add(lv);
        var col = Ui.VStack(6, head, Ui.Txt(detail, 13, Ui.Muted));
        if (buttons.Length > 0)
        {
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var (label, act, kind) in buttons) { var b = Ui.Btn(label, act, kind); b.IsEnabled = !_busy; b.Margin = new Thickness(0, 0, 8, 4); wrap.Children.Add(b); }
            col.Children.Add(wrap);
        }
        return Ui.Card(col, Ui.Surface, 14, new Thickness(14, 12));
    }

    private void Render()
    {
        _body.Children.Clear();
        var s = _s;
        if (s == null) { _body.Children.Add(Ui.Txt("Comprobando…", 13.5, Ui.Muted)); return; }

        // ── Wichinion ──
        if (!s.MotorFound)
            _body.Children.Add(Row("Wichinion", "El servidor propio de Wichi (puerto " + OwnStack.ServerPort + ").", Level.Missing,
                "No encuentro la carpeta del motor (la que tiene src\\server.js; suele ser D:\\Wichi\\motor). Si está en otro sitio, ábreme con la variable WICHI_MOTOR_DIR apuntando a ella."));
        else if (!s.NodeOk)
            _body.Children.Add(Row("Wichinion", "El servidor propio de Wichi (puerto " + OwnStack.ServerPort + ").", Level.Missing, "Necesita Node.js y no lo encuentro (ver «Carpetas» arriba)."));
        else if (s.ServerUp)
            _body.Children.Add(Row("Wichinion", "El servidor propio de Wichi (puerto " + OwnStack.ServerPort + ").", Level.Ok,
                s.ModelLoaded ? "Activo y con el modelo cargado." : s.ModelLoading ? "Activo. Cargando el modelo: tarda varios minutos (el servidor contesta «503» hasta que termine)." : "Activo.",
                ("Conectar a este motor", () => _ = _c.ConnectOwnAsync(), "primary"),
                ("Apagar", () => _ = RunAsync("Apagando Wichinion…", () => _c.Own.StopServerAsync()), "tonal")));
        else
            _body.Children.Add(Row("Wichinion", "El servidor propio de Wichi (puerto " + OwnStack.ServerPort + ").", Level.Stopped,
                s.ColibriFound ? "Apagado. Al encenderlo usará Colibri como modelo." : "Apagado.",
                ("Encender", () => _ = RunAsync("Encendiendo Wichinion…", () => _c.Own.StartServerAsync()), "primary")));

        // ── Colibri ──
        if (!s.ColibriFound)
        {
            var col2 = Ui.VStack(6,
                Row("Colibri", "El modelo que corre en este PC, gratis y sin clave (puerto " + OwnStack.ColibriPort + ").", Level.Missing,
                    "Todavía no está instalado en este equipo. «Instalar» lo descarga de github.com/JustVugg/colibri (código abierto): elige sola la versión con tu tarjeta gráfica si la detecta, y comprueba que el archivo llegó bien antes de instalarlo. Si ya lo tienes en otra carpeta, ábreme con la variable WICHI_COLIBRI_DIR apuntando a ella en vez de instalar otra copia.",
                    ("Instalar Colibri", () => _ = InstalarColibriAsync(), "primary")));
            if (_instalandoColibri) { col2.Children.Add(_instalandoTxt); col2.Children.Add(_instalandoBarra); }
            _body.Children.Add(col2);
        }
        else if (s.ColibriUp)
            _body.Children.Add(Row("Colibri", "El modelo que corre en este PC (puerto " + OwnStack.ColibriPort + ").", Level.Ok, "Responde en http://127.0.0.1:" + OwnStack.ColibriPort,
                ("Apagar", () => _ = RunAsync("Apagando Colibri…", () => _c.Own.StopColibriAsync()), "tonal")));
        else
        {
            var ready = Directory.Exists(_c.Own.ModelDir) && s.ModelBytes > 0 && !s.ModelDownloading;
            var btns = new List<(string, Action, string)>();
            if (!s.PythonOk) { }
            else if (ready) btns.Add(("Encender Colibri", () => _ = RunAsync("Encendiendo Colibri… (cargar el modelo tarda minutos)", async () => { var e = await _c.Own.StartColibriAsync(); if (e == null) _c.CheckEquipoColibriAviso(); return e; }), "primary"));
            _body.Children.Add(Row("Colibri", "El modelo que corre en este PC (puerto " + OwnStack.ColibriPort + ").", Level.Stopped,
                !s.PythonOk ? "Necesita Python 3 y no lo encuentro." : ready ? "Apagado. Al encenderlo carga el modelo (usa tu tarjeta gráfica si la detecta): puede tardar varios minutos." : "Apagado. Primero hay que descargar el modelo (abajo).",
                btns.ToArray()));
        }

        // ── Modelo ──
        if (s.ColibriFound) _body.Children.Add(ModelRow(s));

        // ── Equipo ──
        if (s.ColibriFound) _body.Children.Add(EquipoRow());
    }

    /// <summary>Ajustes → Colibrí → Equipo: por defecto Colibri atiende una respuesta a la vez (1 cupo), así que el Modo
    /// Equipo trabaja en fila. Subir los cupos deja que varios miembros generen a la vez, pero cada cupo pide su propia
    /// memoria, así que solo conviene con un modelo más pequeño que el que se use con 1 cupo.</summary>
    private Control EquipoRow()
    {
        var actual = _c.Prefs.ColibriEquipoCupos;
        var col = Ui.VStack(8,
            Ui.Txt("Equipo", 15, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Cuántas respuestas puede generar Colibri a la vez. En serie (1, de siempre) el Modo Equipo espera turno, miembro por miembro; más de 1 cupo deja que trabajen a la vez, pero pide más memoria por cupo, así que conviene bajar al modelo de IA a uno más pequeño. El cambio toma efecto la próxima vez que enciendas Colibri.", 12.5, Ui.Muted));
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var n in new[] { 1, 2, 3 })
        {
            var etiqueta = n == 1 ? "1 (en serie, por defecto)" : n.ToString();
            var b = Ui.Btn(etiqueta, () => { _c.Prefs.ColibriEquipoCupos = n; _c.Prefs.Save(); Render(); }, n == actual ? "primary" : "tonal");
            b.Margin = new Thickness(0, 0, 8, 0);
            wrap.Children.Add(b);
        }
        col.Children.Add(wrap);
        return Ui.Card(col, Ui.Surface, 14, new Thickness(14, 12));
    }

    private Control ModelRow(OwnState s)
    {
        var col = Ui.VStack(6);
        string state; Level lv;
        if (s.ModelDownloading) { state = $"Descargando… {Gb(s.ModelBytes)} de ~{Gb(OwnStack.ExpectedModelBytes)}"; lv = Level.Unknown; }
        else if (s.ModelComplete) { state = $"Descargado ({Gb(s.ModelBytes)})"; lv = Level.Ok; }
        else if (s.ModelBytes > 0) { state = $"Incompleto: {Gb(s.ModelBytes)} de ~{Gb(OwnStack.ExpectedModelBytes)}. La descarga se reanuda donde quedó."; lv = Level.Stopped; }
        else { state = $"Sin modelo. Pesa ~{Gb(OwnStack.ExpectedModelBytes)}."; lv = Level.Missing; }
        var btns = new List<(string, Action, string)>();
        if (s.ModelDownloading) btns.Add(("Cancelar descarga", () => _ = RunAsync("Deteniendo la descarga…", () => _c.Own.CancelDownloadAsync()), "danger"));
        else if (!s.ModelComplete) btns.Add((s.ModelBytes > 0 ? "Reanudar descarga" : "Descargar el modelo", () => AskDownload(s), "primary"));
        var row = Row("Modelo de IA (" + OwnStack.ModelId + ")", "Se necesita internet; la descarga se puede reanudar.", lv, state, btns.ToArray());
        col.Children.Add(row);
        if (s.ModelDownloading)
        {
            col.Children.Add(new ProgressBar { Minimum = 0, Maximum = 1, Value = Math.Min(1, s.ModelBytes / (double)OwnStack.ExpectedModelBytes), Foreground = Ui.Primary });
            if (s.DownloadLog.Length > 0)
                col.Children.Add(new Border { Background = Ui.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(10), MaxHeight = 180,
                    Child = new ScrollViewer { Content = new SelectableTextBlock { Text = s.DownloadLog, FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap } } });
        }
        return col;
    }

    /// <summary>Instala el motor de Colibri de un clic: Python si hace falta (con tu permiso), luego el motor desde GitHub con
    /// barra de progreso. Al terminar, la app recuerda esta carpeta (en Ajustes) para no volver a instalarlo cada vez.</summary>
    private async Task InstalarColibriAsync()
    {
        if (_busy || _instalandoColibri) return;
        if (!await _c.Own.HasPythonAsync())
        {
            Overlays.Ask("Falta Python", "Colibri necesita Python 3 (10 o más nuevo) para arrancar y para descargar el modelo; el motor en sí es C, no Python. ¿Lo instalo ahora, solo para tu usuario, sin pedir permisos de administrador (con winget, el instalador de apps de Windows)?",
                "Instalar Python", () => _ = InstalarColibriPaso2Async());
            return;
        }
        await InstalarColibriPaso2Async();
    }

    private async Task InstalarColibriPaso2Async()
    {
        _instalandoColibri = true; _busy = true; Render();
        try
        {
            if (!await _c.Own.HasPythonAsync())
            {
                _instalandoTxt.Text = "Instalando Python…"; _instalandoBarra.IsIndeterminate = true;
                var errPy = await _c.Own.InstallPythonAsync();
                if (errPy != null) { _msg.Foreground = Ui.Error; _msg.Text = errPy; return; }
            }
            var destino = OwnStack.CarpetaInstalacionPorDefecto;
            var progreso = new Progress<InstalarColibriProgreso>(p => Dispatcher.UIThread.Post(() =>
            {
                _instalandoTxt.Text = p.Fase;
                if (p.Fraccion is { } f) { _instalandoBarra.IsIndeterminate = false; _instalandoBarra.Value = f; }
                else _instalandoBarra.IsIndeterminate = true;
            }));
            var err = await _c.Own.InstallEngineAsync(destino, progreso);
            if (err != null) { _msg.Foreground = Ui.Error; _msg.Text = err; return; }
            _c.Prefs.ColibriDir = destino; _c.Prefs.Save();
            _msg.Foreground = Ui.Muted; _msg.Text = "Colibri instalado. Ahora puedes descargar el modelo.";
        }
        catch (Exception e) { _msg.Foreground = Ui.Error; _msg.Text = "No pude instalar Colibri: " + e.Message; }
        finally { _instalandoColibri = false; _busy = false; await RefreshAsync(); }
    }

    private void AskDownload(OwnState s) =>
        Overlays.Ask("¿Descargar el modelo de Colibri?",
            $"El modelo ({OwnStack.ModelId}) pesa unos {Gb(OwnStack.ExpectedModelBytes)}. Necesitas internet y al menos 22 GB libres en el disco donde está Colibri ({_c.Own.ColibriDir}). Tarda según tu conexión, sigue en segundo plano y se puede cancelar y reanudar.",
            s.ModelBytes > 0 ? "Reanudar" : "Descargar",
            () => _ = RunAsync("Iniciando la descarga…", () => _c.Own.StartDownloadAsync()));
}
