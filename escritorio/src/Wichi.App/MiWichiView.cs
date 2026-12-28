using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>«Mi Wichi»: un solo botón para prender y apagar todo, el progreso por etapas, los errores con su solución
/// y «Conectar mi Wichi» (el QR para vincular el celular).</summary>
public sealed class MiWichiView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _estado = new() { Spacing = 12 };
    private readonly StackPanel _vincular = new() { Spacing = 10 };
    private readonly StackPanel _extras = new() { Spacing = 10 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _aviso = "";
    private CodigoVinculo? _codigo;
    private string _enlace = "", _direcciones = "";
    private int _tic;

    public MiWichiView(AppController c)
    {
        _c = c;
        var paquete = LocalStack.PackageDir != null;
        var cuerpo = Ui.VStack(16, Ui.TitleWithIcon("ordenador.png", "Mi Wichi"), _estado, _vincular);
        if (paquete) cuerpo.Children.Add(new ModelCard(c));
        cuerpo.Children.Add(_extras);
        cuerpo.Children.Add(Ui.HStack(8,
            Ui.Btn("Cambiar la clave de API", () => c.Screen = AppScreen.ApiKey, "text"),
            Ui.Btn("Prefiero un servidor en la nube", () => c.ChooseMode("cloud"), "text")));
        Content = Ui.Centered(cuerpo, 800);

        void Cambio() => Dispatcher.UIThread.Post(Pintar);
        AttachedToVisualTree += (_, _) => { c.Wichi.Cambio += Cambio; _timer.Start(); Pintar(); _ = c.Wichi.ReconocerAsync(); if (!paquete) _ = PintarExtrasAsync(); };
        DetachedFromVisualTree += (_, _) => { c.Wichi.Cambio -= Cambio; _timer.Stop(); };
        _timer.Tick += (_, _) => _ = CadaSegundoAsync();
        Pintar();
    }

    // ───────── Encendido ─────────
    private async Task PrenderAsync()
    {
        _aviso = ""; _codigo = null;
        var ok = await _c.Wichi.EncenderAsync(PermitirInstalarAsync);
        Avisar(ok ? "Wichi está encendido." : _c.Wichi.Fallo?.Causa ?? "No se pudo encender.");
        if (ok && LocalStack.PackageDir == null) await PintarExtrasAsync();
    }

    private static Task<bool> PermitirInstalarAsync()
    {
        var r = new TaskCompletionSource<bool>();
        Dispatcher.UIThread.Post(() =>
        {
            Grid? capa = null;
            void Responder(bool si) { Overlays.Close(capa!); r.TrySetResult(si); }
            capa = Overlays.Show(Ui.VStack(12,
                Ui.Txt("Falta instalar Docker", 18, Ui.Text, FontWeight.SemiBold),
                Ui.Txt("Wichi lo necesita para funcionar en este equipo. Se descarga e instala solo; el sistema puede pedirte permiso y quizá reiniciar. Al instalarlo aceptas las condiciones de Docker.", 13.5, Ui.Muted),
                Overlays.Buttons(Ui.Btn("Cancelar", () => Responder(false), "text"), Ui.Btn("Instalar", () => Responder(true), "primary"))), 440);
        });
        return r.Task;
    }

    /// <summary>Aviso dentro de la app y del sistema (si la persona dejó las notificaciones activadas).</summary>
    private void Avisar(string texto)
    {
        _c.Notice = texto;
        if (_c.NotificationsEnabled && !_c.IsWindowActive()) _c.Notifier?.Notify("Wichi", texto);
    }

    private void Pintar()
    {
        var w = _c.Wichi;
        _estado.Children.Clear();

        var (titulo, color) = w.Estado switch
        {
            EstadoWichi.CheckingEnv => ("Revisando tu equipo…", Ui.Accent),
            EstadoWichi.Installing => ("Instalando lo que falta…", Ui.Accent),
            EstadoWichi.RebuildingDocker => ("Preparando Wichi…", Ui.Accent),
            EstadoWichi.Starting => ("Encendiendo…", Ui.Accent),
            EstadoWichi.Ready => ("Wichi está encendido", Ui.Green),
            EstadoWichi.Paired => ("Wichi está encendido y vinculado", Ui.Green),
            EstadoWichi.Error => ("No se pudo encender", Ui.Error),
            _ => ("Wichi está apagado", Ui.Muted),
        };
        _estado.Children.Add(Ui.Txt(titulo, 22, color, FontWeight.SemiBold));

        if (w.Ocupado)
        {
            _estado.Children.Add(new ProgressBar { IsIndeterminate = true, Foreground = Ui.Primary });
            for (var i = 0; i < w.Etapas.Count; i++)
                _estado.Children.Add(Ui.Txt((i == w.Etapas.Count - 1 ? "• " : "✓ ") + w.Etapas[i], 13.5, i == w.Etapas.Count - 1 ? Ui.Text : Ui.Muted));
        }
        else if (w.Encendido)
        {
            if (w.Detalle.Length > 0) _estado.Children.Add(Ui.Txt(w.Detalle, 13.5, Ui.Muted));
            _estado.Children.Add(Ui.HStack(10,
                Ui.Btn("Abrir el chat", () => _ = _c.ConnectLocalAsync(), "primary"),
                Ui.Btn("■ Apagar Wichi", () => _ = w.ApagarAsync())));
        }
        else
        {
            if (w.Fallo is { } f)
            {
                var pasos = Ui.VStack(4);
                for (var i = 0; i < f.Pasos.Count; i++) pasos.Children.Add(Ui.Txt($"{i + 1}. {f.Pasos[i]}", 13.5, Ui.Text));
                _estado.Children.Add(Ui.Card(Ui.VStack(8,
                    Ui.Txt(f.Causa, 14, Ui.Error, FontWeight.SemiBold),
                    Ui.Txt("Qué hacer:", 13, Ui.Muted), pasos,
                    Ui.Btn("Copiar el detalle", () => Cb.Set(f.Causa), "text")), Ui.ErrorBg, 16, new Thickness(16)));
            }
            var prender = Ui.Btn("▶ Iniciar / Prender Wichi", () => _ = PrenderAsync(), "primary");
            prender.Padding = new Thickness(30, 14); prender.FontSize = 17;
            _estado.Children.Add(prender);
            _estado.Children.Add(Ui.Txt("Un solo botón: revisa tu equipo, instala lo que falte (preguntando antes), prepara Wichi y comprueba que funcione.", 12.5, Ui.Muted));
        }
        PintarVincular();
    }

    // ───────── Conectar mi Wichi (QR) ─────────
    private void PintarVincular()
    {
        _vincular.Children.Clear();
        if (!_c.Wichi.Encendido || LocalStack.PackageDir != null) return;
        var col = Ui.VStack(10,
            Ui.Txt("Conectar mi Wichi", 17, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("En el celular abre Wichi → «Conectar mi Wichi» y escanea el código.", 13.5, Ui.Muted));
        var vivo = _codigo != null && _codigo.Vence > DateTimeOffset.Now;
        if (vivo && _c.Wichi.Estado != EstadoWichi.Paired && Qr.Make(_enlace) is { } bmp)
        {
            col.Children.Add(new Border { Background = Brushes.White, Padding = new Thickness(10), CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Left, Child = new Image { Source = bmp, Width = 260, Height = 260 } });
            col.Children.Add(Ui.Txt($"Caduca en {(int)Math.Max(0, (_codigo!.Vence - DateTimeOffset.Now).TotalSeconds)} s · sirve una sola vez · {_direcciones}", 12.5, Ui.Muted));
        }
        else if (_codigo != null && _c.Wichi.Estado != EstadoWichi.Paired)
            col.Children.Add(Ui.Txt("El código caducó.", 13, Ui.Muted));
        if (_aviso.Length > 0) col.Children.Add(Ui.Txt(_aviso, 13, Ui.Error));
        col.Children.Add(Ui.Btn(_codigo == null ? "Mostrar el código QR" : "Generar otro código", () => _ = NuevoCodigoAsync(), "primary"));

        var red = new CheckBox { IsChecked = _c.Prefs.RedLocal, Content = Ui.Txt("Permitir la conexión por el Wi-Fi de casa (sin cifrar: actívalo solo en tu propia red)", 13, Ui.Muted) };
        red.IsCheckedChanged += (_, _) => _ = CambiarRedAsync(red.IsChecked == true);
        col.Children.Add(red);
        _vincular.Children.Add(Ui.Card(col, Ui.SurfaceHigh, 16, new Thickness(16)));
    }

    private async Task NuevoCodigoAsync()
    {
        _aviso = ""; _codigo = null;
        var dirs = new List<string>();
        var remoto = await Remoto.RunAsync("estado");
        if (remoto.Ok && remoto.Publicado && remoto.Url.Length > 0) dirs.Add(remoto.Url);
        if (_c.Prefs.RedLocal) dirs.AddRange(Emparejamiento.DireccionesRedLocal(LocalStack.ServerPort));
        if (dirs.Count == 0) _aviso = "El celular todavía no puede llegar a este equipo. Activa Tailscale en el PC y en el celular, o marca la casilla del Wi-Fi.";
        else if (await _c.Stack.CrearCodigoVinculoAsync() is not { } codigo) _aviso = "No pude crear el código. Apaga Wichi y vuelve a prenderlo.";
        else
        {
            _codigo = codigo;
            _enlace = Emparejamiento.Enlace(codigo, "Mi Wichi", dirs);
            _direcciones = dirs[0].StartsWith("https") ? "por Tailscale (cifrado)" : "por el Wi-Fi de casa";
        }
        PintarVincular();
    }

    private async Task CambiarRedAsync(bool permitir)
    {
        if (_c.Prefs.RedLocal == permitir) return;
        _c.Prefs.RedLocal = permitir; _c.Prefs.Save(); _codigo = null;
        _aviso = "Aplicando el cambio…"; PintarVincular();
        _aviso = await _c.Stack.RehacerContenedorAsync() ?? "";
        PintarVincular();
    }

    private async Task CadaSegundoAsync()
    {
        if (_codigo == null || _c.Wichi.Estado != EstadoWichi.Ready) return;
        PintarVincular();
        if (++_tic % 2 != 0) return;
        if (await _c.Stack.VinculoCanjeadoAsync() is { } dispositivo) { _codigo = null; _c.Wichi.MarcarVinculado(dispositivo); Avisar("Celular vinculado."); }
    }

    // ───────── Extras (no encienden ni apagan nada) ─────────
    private async Task PintarExtrasAsync()
    {
        List<ComponentState> estados;
        try { estados = await _c.Stack.CheckAsync(); } catch { return; }
        _extras.Children.Clear();
        bool Hay(string id, Level l) => estados.Any(x => x.Id == id && x.Level == l);
        var botones = new WrapPanel { Orientation = Orientation.Horizontal };
        void B(string texto, Action a) { var b = Ui.Btn(texto, a); b.Margin = new Thickness(0, 0, 8, 6); botones.Children.Add(b); }
        if (Hay("bridge", Level.Ok)) B("Emparejar Chrome", () => _ = _c.Stack.OpenBridgePairingAsync());
        if (Hay("vscode", Level.Stopped)) B("Instalar la extensión de VS Code", () => _ = _c.Stack.InstallVsCodeAsync());
        B("Ajustes de acceso desde fuera", () => _c.OpenSettings("remoto"));
        _extras.Children.Add(botones);
        if (estados.Any(x => x.Id == "vm" && x.Level != Level.Missing)) _extras.Children.Add(AplicacionesVmBlock());
        else if (Hay("docker", Level.Ok))
            _extras.Children.Add(Ui.Btn("Crear el escritorio virtual", () => _ = RunAsync("Creando el escritorio virtual…", () => _c.Stack.CrearVmAsync(_c.VmApps.RutaSiHayApps()))));
    }

    private async Task RunAsync(string que, Func<Task<string?>> accion)
    {
        Avisar(que);
        string? error;
        try { error = await accion(); } catch (Exception e) { error = e.Message; }
        Avisar(error ?? "Listo.");
        await PintarExtrasAsync();
    }

    private void Render() => _ = PintarExtrasAsync();
    /// <summary>Lista de apps del catálogo propio de la VM (VmCatalogo), con «Quitar» por cada una, «+ Agregar» y, si hay
    /// alguna, el botón para recrear la VM y que las tome (el montaje del catálogo se fija al crear el contenedor).</summary>
    private Control AplicacionesVmBlock()
    {
        var apps = _c.VmApps.Cargar();
        var col = Ui.VStack(8, Ui.Txt("Aplicaciones instalables (el agente solo puede abrir las de esta lista; tú decides cuáles hay)", 13, Ui.Muted, FontWeight.SemiBold, false));
        foreach (var a in apps)
        {
            var fila = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            fila.Children.Add(Ui.VStack(0, Ui.Txt(a.Nombre, 13.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(a.Descripcion.Length > 0 ? a.Descripcion : a.Url, 12, Ui.Muted)));
            var quitar = Ui.Btn("Quitar", () => { _c.VmApps.Quitar(a.Id); Render(); }, "text"); Grid.SetColumn(quitar, 1);
            fila.Children.Add(quitar);
            col.Children.Add(Ui.Card(fila, Ui.Surface, 10, new Thickness(10, 8)));
        }
        if (apps.Count == 0) col.Children.Add(Ui.Txt("Ninguna agregada todavía: solo Thunderbird y Godot (las que trae Wichi de fábrica).", 12.5, Ui.Muted));
        var agregar = Ui.Btn("+ Agregar aplicación", AbrirFormularioAppVm, "tonal"); agregar.Margin = new Thickness(0, 4, 0, 0);
        col.Children.Add(agregar);
        if (apps.Count > 0)
        {
            var aplicar = Ui.Btn("Aplicar cambios (recrea la VM)", () => _ = RunAsync("Recreando el escritorio virtual con tus aplicaciones…", () => _c.Stack.CrearVmAsync(_c.VmApps.RutaSiHayApps())), "primary");
            aplicar.Margin = new Thickness(8, 4, 0, 0);
            col.Children.Add(aplicar);
            col.Children.Add(Ui.Txt("«Aplicar» reinicia la VM desde cero (lo que el agente hubiera cambiado DENTRO del escritorio virtual se pierde; tus archivos del PC no se tocan).", 11.5, Ui.Muted));
        }
        return Ui.Card(col, Ui.Surface, 14, new Thickness(14, 10));
    }

    /// <summary>Formulario para agregar una app al catálogo propio: solo pide lo que la persona de verdad sabe (nombre, dirección,
    /// qué archivo abrir). La huella SHA-256 la calcula la propia app descargando el archivo una vez; nunca se la pide a nadie.</summary>
    private void AbrirFormularioAppVm()
    {
        Grid? layer = null;
        var nombre = Ui.Input("Por ejemplo: VLC");
        var descripcion = Ui.Input("Para qué sirve (opcional)");
        var url = Ui.Input("https://… (el archivo .zip, .tar.gz o .tar.xz para Linux x86_64)");
        var ejecutable = Ui.Input("Archivo del programa dentro del paquete, p. ej. carpeta/programa");
        var argumentos = Ui.Input("Argumentos al abrirlo, separados por espacio (opcional)");
        var tamano = Ui.Input("300"); tamano.Text = "300";
        var estado = Ui.Txt("", 12.5, Ui.Muted);
        var barra = new ProgressBar { Minimum = 0, Maximum = 1, Foreground = Ui.Primary, IsVisible = false };
        Control Campo(string etiqueta, TextBox caja) => Ui.VStack(3, Ui.Txt(etiqueta, 12, Ui.Muted), caja);

        Button? btnAgregar = null;
        async void Enviar()
        {
            if (btnAgregar != null) btnAgregar.IsEnabled = false;
            barra.IsVisible = true; barra.IsIndeterminate = true; estado.Foreground = Ui.Muted; estado.Text = "Comprobando…";
            var args = (argumentos.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var maxMB = int.TryParse(tamano.Text, out var m) ? m : 300;
            var progreso = new Progress<CatalogoProgreso>(p => Dispatcher.UIThread.Post(() =>
            {
                estado.Text = p.Fase;
                if (p.Fraccion is { } f) { barra.IsIndeterminate = false; barra.Value = f; } else barra.IsIndeterminate = true;
            }));
            var (app, error) = await _c.VmApps.AgregarAsync(nombre.Text ?? "", descripcion.Text ?? "", url.Text ?? "", ejecutable.Text ?? "", args, maxMB, progreso);
            if (error != null) { estado.Foreground = Ui.Error; estado.Text = error; barra.IsVisible = false; if (btnAgregar != null) btnAgregar.IsEnabled = true; return; }
            Overlays.Close(layer!);
            Render();
        }
        btnAgregar = Ui.Btn("Agregar", Enviar, "primary");
        var col = Ui.VStack(10,
            Ui.Txt("Agregar aplicación al escritorio virtual", 18, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("Solo para paquetes de Linux x86_64 (el escritorio virtual es Linux). La dirección debe ser https; la huella de seguridad (SHA-256) se calcula sola al descargarlo, no hace falta que la sepas.", 13, Ui.Muted),
            Campo("Nombre", nombre), Campo("Descripción", descripcion), Campo("Dirección (https://…)", url),
            Campo("Ejecutable dentro del paquete", ejecutable), Campo("Argumentos (opcional)", argumentos), Campo("Tamaño máximo en MB (hasta 600)", tamano),
            estado, barra,
            Overlays.Buttons(Ui.Btn("Cancelar", () => Overlays.Close(layer!), "text"), btnAgregar));
        layer = Overlays.Show(col, 480);
    }

    private static Control GuideCard(GuideStep g)
    {
        var col = Ui.VStack(6, Ui.Txt(g.Title, 14, Ui.Text, FontWeight.SemiBold), Ui.Txt(g.Body, 13, Ui.Muted));
        if (g.Actions.Count > 0)
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var a in g.Actions)
            {
                var act = a;
                var b = Ui.Btn(act.Label, () => { if (act.Kind == "url") Shell.Open(act.Value); else Cb.Set(act.Value); });
                b.Margin = new Thickness(0, 0, 8, 4);
                row.Children.Add(b);
            }
            col.Children.Add(row);
        }
        return Ui.Card(col, Ui.Surface, 12, new Thickness(14, 10));
    }
}
