using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>«Mi PC»: estado y control de Docker, el contenedor de Wichinion, el puente de Chrome y la pasarela NIM, con guía para instalar lo que falte.</summary>
public sealed class LocalStackView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _cards = new() { Spacing = 10 };
    private readonly TextBlock _status = Ui.Txt("Comprobando…", 13.5, Ui.Muted);
    private readonly Button _connect;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(6) };
    private List<ComponentState> _states = new();
    private readonly HashSet<string> _openGuides = new(), _closedGuides = new();
    private bool _busy;
    private bool _first = true;

    public LocalStackView(AppController c)
    {
        _c = c;
        _connect = Ui.Btn("Conectar a Mi PC", () => _ = RunAsync("Conectando…", async () => { await _c.ConnectLocalAsync(); return null; }), "primary");

        var top = new WrapPanel { Orientation = Orientation.Horizontal };
        void Add(Control b) { b.Margin = new Thickness(0, 0, 8, 8); top.Children.Add(b); }
        Add(Ui.Btn("▶ Encender todo", () => _ = StartAllAsync()));
        Add(Ui.Btn("■ Apagar todo", () => _ = StopAllAsync()));
        Add(Ui.Btn("↻ Actualizar estado", () => _ = RefreshAsync()));
        Add(_connect);

        var stackBox = Ui.Input("Se busca sola (p. ej. D:\\ProyectNona\\OpenCode)"); stackBox.Text = c.Prefs.StackRoot;
        var workBox = Ui.Input("Documentos\\Wichi-trabajo"); workBox.Text = c.Prefs.Workspace;
        var dockerBox = Ui.Input("Solo si ya lo tienes en otro lugar: ruta de docker.exe"); dockerBox.Text = c.Prefs.DockerPath;
        var nodeBox = Ui.Input("Solo si ya lo tienes en otro lugar: ruta de node.exe"); nodeBox.Text = c.Prefs.NodePath;
        var saved = Ui.Txt("", 12.5, Ui.Accent);
        var prefs = Ui.Card(Ui.VStack(8,
            Ui.Txt("Carpetas", 16, Ui.Text, FontWeight.SemiBold),
            Ui.Txt("Carpeta del stack: la que contiene tools/chrome-bridge y tools/nim-gateway (el puente y la pasarela).", 13, Ui.Muted), stackBox,
            Ui.Txt("Carpeta de trabajo del agente: lo que el contenedor ve como /workspace (solo al crearlo desde aquí).", 13, Ui.Muted), workBox,
            Ui.Txt("¿Ya tienes Docker o Node instalados en un lugar poco habitual? Indica aquí dónde están y la app los usa; no se instala nada de nuevo.", 13, Ui.Muted), dockerBox, nodeBox,
            Ui.HStack(8, Ui.Btn("Guardar carpetas", () => { c.Prefs.StackRoot = (stackBox.Text ?? "").Trim(); c.Prefs.Workspace = (workBox.Text ?? "").Trim(); c.Prefs.DockerPath = (dockerBox.Text ?? "").Trim(); c.Prefs.NodePath = (nodeBox.Text ?? "").Trim(); c.Prefs.Save(); saved.Text = "Guardado."; _ = RefreshAsync(); }), saved)),
            Ui.SurfaceHigh, 18, new Thickness(18));

        if (LocalStack.PackageDir != null)
        {
            // Modo paquete: solo el modelo MLX y Wichinion; nada de Docker, Node, puente ni pasarela.
            Content = Ui.Centered(Ui.VStack(14,
                Ui.TitleWithIcon("ordenador.png", LocalStack.PackageDir != null ? "Mi Mac" : "Mi PC"),
                Ui.Txt("Wichi trae su propio motor en este equipo: MLX (el motor de Apple) carga el modelo localmente en la GPU del Mac y Wichinion es el servidor al que se conecta la app. La primera vez hay que descargar el modelo, así que puede tardar y ocupar espacio.", 14, Ui.Muted),
                top, _status, _cards, new ModelCard(c)), 800);
        }
        else
        {
            void Build()
            {
                var title = Ui.TitleWithIcon("ordenador.png", "Mi PC");
                if (c.StartMode == "propio")
                    Content = Ui.Centered(Ui.VStack(14, title, ModeBar(),
                        Ui.Txt("Sin Docker: Wichi prende su propio servidor (Wichinion) directo con Node en este PC, con o sin Colibri como modelo. No usa el contenedor de Docker.", 14, Ui.Muted),
                        new OwnStackView(c)), 800);
                else
                {
                    Render();
                    Content = Ui.Centered(Ui.VStack(14, title, ModeBar(),
                        Ui.Txt("Con Docker: Wichinion corre en un contenedor de este equipo, junto al puente de Chrome y la pasarela de NVIDIA NIM. Enciende cada pieza por separado o todas juntas; si falta algo, te explico cómo instalarlo.", 14, Ui.Muted),
                        _dockerBanner, top, _status, _cards, prefs), 800);
                    _ = RefreshAsync();
                }
            }
            _build = Build;
            c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.StartMode)) Build(); };
            Build();
        }

        AttachedToVisualTree += (_, _) => { _timer.Start(); if (_first) { _first = false; _ = RefreshAsync(); } };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => { if (!_busy) _ = RefreshAsync(); };
        Render();
    }

    private readonly Border _dockerBanner = new() { IsVisible = false, CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12), Background = Ui.ErrorBg };
    private Action? _build;

    /// <summary>Selector «Con Docker / Sin Docker»: la elección se recuerda.</summary>
    private Control ModeBar()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        void Opt(string label, string mode)
        {
            var on = _c.StartMode == mode;
            var b = Ui.Btn(label, () => { if (_c.StartMode != mode) _c.StartMode = mode; }, on ? "primary" : "tonal");
            row.Children.Add(b);
        }
        Opt("Con Docker", "docker"); Opt("Sin Docker", "propio");
        return Ui.VStack(4, Ui.Txt("¿Cómo arranca tu servidor?", 13, Ui.Muted), row);
    }

    /// <summary>Si falta Docker o no está activo, lo dice claro y ofrece pasar a «Sin Docker».</summary>
    private void UpdateDockerBanner()
    {
        var d = S("docker");
        if (_c.StartMode != "docker" || LocalStack.PackageDir != null || d == null || d.Level == Level.Ok) { _dockerBanner.IsVisible = false; return; }
        var msg = d.Level == Level.Missing ? "Docker no está instalado en este PC, así que el servidor con contenedor no puede arrancar." : "Docker está instalado pero no está encendido, así que el servidor con contenedor no puede arrancar todavía.";
        _dockerBanner.Child = Ui.VStack(8,
            Ui.Txt(msg, 14, Ui.Error, FontWeight.SemiBold),
            Ui.Txt("Puedes encender Docker aquí abajo, o usar el modo «Sin Docker»: Wichi prende su propio servidor directo con Node, sin instalar nada más.", 13, Ui.Muted),
            Ui.Btn("Cambiar a «Sin Docker»", () => _c.StartMode = "propio", "primary"));
        _dockerBanner.IsVisible = true;
    }

    /// <summary>Solo para pruebas de interfaz: pinta estos estados sin ejecutar nada.</summary>
    public void ShowStates(List<ComponentState> s, string status = "") { _states = s; _status.Text = status; Render(); }

    private async Task RefreshAsync()
    {
        if (_c.StartMode == "propio" && LocalStack.PackageDir == null) return;   // sin Docker no se consulta nada de Docker
        try { _states = await _c.Stack.CheckAsync(); } catch { }
        if (!_busy) _status.Text = _states.Count == 0 ? "No pude comprobar el estado." : "";
        Render();
    }

    private async Task RunAsync(string what, Func<Task<string?>> action)
    {
        if (_busy) return;
        _busy = true; _status.Foreground = Ui.Accent; _status.Text = what; Render();
        string? err = null;
        try { err = await action(); } catch (Exception e) { err = e.Message; }
        _busy = false;
        _status.Foreground = err == null ? Ui.Muted : Ui.Error; _status.Text = err ?? "";
        await RefreshAsync();
    }

    private ComponentState? S(string id) => _states.FirstOrDefault(x => x.Id == id);

    private async Task<string?> StartAllInnerAsync()
    {
        if (LocalStack.PackageDir != null) { _status.Text = "Encendiendo el modelo (MLX) y Wichinion…"; return await _c.Stack.StartPackageAsync(); }
        var st = S("docker");
        if (st?.Level == Level.Missing) { _openGuides.Add("docker"); return "Falta instalar Docker: sigue la guía de abajo."; }
        if (st?.Level == Level.Stopped) { _status.Text = "Encendiendo Docker… (puede tardar hasta 90 s)"; if (await _c.Stack.StartDockerAsync() is { } e1) return e1; }
        var ct = (await _c.Stack.CheckAsync()).FirstOrDefault(x => x.Id == "container");
        if (ct?.Level == Level.Missing) { _openGuides.Add("container"); return "Falta crear el contenedor de Wichinion: pulsa «Crear contenedor»."; }
        if (ct?.Level == Level.Stopped) { _status.Text = "Encendiendo Wichinion…"; if (await _c.Stack.StartContainerAsync() is { } e2) return e2; }
        var all = await _c.Stack.CheckAsync();
        if (all.FirstOrDefault(x => x.Id == "bridge") is { Level: Level.Stopped }) { _status.Text = "Encendiendo el puente de Chrome…"; if (await _c.Stack.StartBridgeAsync() is { } e3) return e3; }
        if (all.FirstOrDefault(x => x.Id == "gateway") is { Level: Level.Stopped }) { _status.Text = "Encendiendo la pasarela NIM…"; if (await _c.Stack.StartGatewayAsync() is { } e4) return e4; }
        // Lo demás es opcional: si algo no se puede encender, se sigue y se ve en su tarjeta.
        if (all.FirstOrDefault(x => x.Id == "entorno") is { Level: Level.Stopped }) { _status.Text = "Encendiendo el entorno de desarrollo…"; await _c.Stack.DevEnvSetAsync(true); }
        if (all.FirstOrDefault(x => x.Id == "vm") is { Level: Level.Stopped }) { _status.Text = "Encendiendo el escritorio virtual…"; await _c.Stack.VmSetAsync(true); }
        if (all.FirstOrDefault(x => x.Id == "tailscale") is { Level: Level.Stopped }) { _status.Text = "Activando el acceso desde fuera de casa…"; await Remoto.RunAsync("publicar"); _c.Stack.ForgetRemoto(); }
        return null;
    }

    /// <summary>Antes de crear el contenedor: si ya hay imagen, lo dice; si no, avisa de que descargará y ocupará disco.</summary>
    private async Task AskCreateContainerAsync()
    {
        var hasImage = await _c.Stack.HasMotorImageAsync();
        var body = hasImage
            ? "Ya tienes la imagen de Wichinion en este PC, así que NO se construye de nuevo: solo se crea el contenedor (casi no ocupa espacio)."
            : "No hay imagen de Wichinion en este PC: se construirá a partir de la carpeta de Wichinion (ocupa espacio en disco; la primera vez puede tardar varios minutos). Se creará también una carpeta de trabajo: " + _c.Stack.WorkspaceDir;
        Overlays.Ask("¿Crear el contenedor de Wichinion?", body, "Crear contenedor", () => _ = RunAsync(hasImage ? "Creando el contenedor…" : "Creando el contenedor (descarga la imagen: puede tardar varios minutos)…", () => _c.Stack.CreateContainerAsync()));
    }

    private Task StartNodeToolAsync(bool needsInstall, string name, string what, Func<Task<string?>> start)
    {
        if (!needsInstall) return RunAsync(what, start);
        var tcs = new TaskCompletionSource();
        Overlays.Ask($"Instalar lo que necesita {name}", "Le faltan sus dependencias (carpeta node_modules): se ejecutará «npm install», que descarga paquetes y ocupa espacio en disco. Solo ocurre la primera vez.", "Instalar y encender", () => { _ = RunAsync(what, start).ContinueWith(_ => tcs.TrySetResult()); });
        return tcs.Task;
    }

    private Task StartAllAsync() => RunAsync("Encendiendo todo…", StartAllInnerAsync);

    private Task StopAllAsync() => RunAsync("Apagando…", async () =>
    {
        if (LocalStack.PackageDir != null) return await _c.Stack.StopPackageAsync();
        var all = await _c.Stack.CheckAsync();
        if (all.FirstOrDefault(x => x.Id == "tailscale")?.IsOk == true) { await Remoto.RunAsync("detener"); _c.Stack.ForgetRemoto(); }
        if (all.FirstOrDefault(x => x.Id == "vm")?.IsOk == true) await _c.Stack.VmSetAsync(false);
        if (all.FirstOrDefault(x => x.Id == "entorno")?.IsOk == true) await _c.Stack.DevEnvSetAsync(false);
        if (all.FirstOrDefault(x => x.Id == "gateway")?.IsOk == true) await _c.Stack.StopGatewayAsync();
        if (all.FirstOrDefault(x => x.Id == "bridge")?.IsOk == true) await _c.Stack.StopBridgeAsync();
        if (all.FirstOrDefault(x => x.Id == "container")?.IsOk == true && await _c.Stack.StopContainerAsync() is { } e) return e;
        if (all.FirstOrDefault(x => x.Id == "docker")?.IsOk == true) return await _c.Stack.StopDockerAsync();
        return null;
    });

    // ───────── Pintado ─────────
    private void Render()
    {
        UpdateDockerBanner();
        _connect.IsEnabled = !_busy && (LocalStack.PackageDir != null ? S("wichinion")?.IsOk == true : S("container")?.IsOk == true);
        _cards.Children.Clear();
        if (_states.Count == 0) { _cards.Children.Add(Ui.Txt("Comprobando…", 14, Ui.Muted)); return; }
        _cards.Children.Add(Group("Necesario", _states.Where(s => !s.Optional)));
        _cards.Children.Add(Group("Opcional", _states.Where(s => s.Optional)));
    }

    private Control Group(string title, IEnumerable<ComponentState> items)
    {
        var col = Ui.VStack(8, Ui.Txt(title, 13, Ui.Muted));
        foreach (var s in items) col.Children.Add(Card(s));
        return col;
    }

    private Control Card(ComponentState s)
    {
        var dot = new Border
        {
            Width = 12, Height = 12, CornerRadius = new CornerRadius(6), VerticalAlignment = VerticalAlignment.Center,
            Background = s.Level switch { Level.Ok => Ui.Green, Level.Stopped => new SolidColorBrush(Color.Parse("#F2C94C")), Level.Missing => Ui.Error, _ => Ui.Muted },
        };
        var level = s.Level switch { Level.Ok => "Encendido", Level.Stopped => "Apagado", Level.Missing => "Falta instalar", _ => "?" };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        head.Children.Add(dot);
        var names = Ui.VStack(0, Ui.Txt(s.Title, 15.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(s.About, 12.5, Ui.Muted));
        names.Margin = new Thickness(12, 0); Grid.SetColumn(names, 1); head.Children.Add(names);
        var lv = Ui.Txt(level, 12.5, s.IsOk ? Ui.Green : Ui.Muted, FontWeight.SemiBold, false); lv.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(lv, 2); head.Children.Add(lv);

        var body = Ui.VStack(8, head, Ui.Txt(s.Detail, 13, Ui.Muted));
        var btns = new WrapPanel { Orientation = Orientation.Horizontal };
        void B(string label, Action a, string kind = "tonal") { var b = Ui.Btn(label, a, kind); b.IsEnabled = !_busy; b.Margin = new Thickness(0, 0, 8, 4); btns.Children.Add(b); }

        switch (s.Id)
        {
            case "colibri":
            case "wichinion":
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando…", () => _c.Stack.StopPackageAsync()));
                else B("Encender", () => _ = RunAsync(s.Id == "colibri" ? "Encendiendo el modelo (MLX) y Wichinion… (la primera vez hay que descargar el modelo)" : "Encendiendo Wichinion…", () => _c.Stack.StartPackageAsync()), "primary");
                break;
            case "docker":
                if (s.Level == Level.Stopped) B("Encender Docker", () => _ = RunAsync("Encendiendo Docker… (puede tardar hasta 90 s)", () => _c.Stack.StartDockerAsync()), "primary");
                else if (s.Level == Level.Ok) B("Apagar Docker", () => _ = RunAsync("Apagando Docker…", () => _c.Stack.StopDockerAsync()));
                break;
            case "container":
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando Wichinion…", () => _c.Stack.StopContainerAsync()));
                else if (s.Level == Level.Stopped && S("docker")?.IsOk == true) B("Encender", () => _ = RunAsync("Encendiendo Wichinion…", () => _c.Stack.StartContainerAsync()), "primary");
                else if (s.Level == Level.Missing) B("Crear contenedor", () => _ = AskCreateContainerAsync(), "primary");
                break;
            case "vscode":
                if (s.Level == Level.Stopped) B("Instalar en VS Code", () => _ = RunAsync("Instalando la extensión en VS Code…", () => _c.Stack.InstallVsCodeAsync()), "primary");
                else if (s.Level == Level.Ok) B("Reinstalar / actualizar", () => _ = RunAsync("Actualizando la extensión en VS Code…", () => _c.Stack.InstallVsCodeAsync()));
                break;
            case "bridge":
                if (s.Level == Level.Ok)
                {
                    B("Emparejar Chrome", () => _ = RunAsync("Abriendo el emparejamiento (60 s)…", () => _c.Stack.OpenBridgePairingAsync()), "primary");
                    if (_c.Stack.BridgeDir is { } ext) B("Copiar ruta de la extensión", () => Cb.Set(Path.Combine(ext, "extension")));
                }
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando el puente…", () => _c.Stack.StopBridgeAsync()));
                else if (s.Level == Level.Stopped) B("Encender", () => _ = StartNodeToolAsync(_c.Stack.BridgeNeedsInstall, "el puente de Chrome", "Encendiendo el puente de Chrome…", () => _c.Stack.StartBridgeAsync()), "primary");
                break;
            case "gateway":
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando la pasarela…", () => _c.Stack.StopGatewayAsync()));
                else if (s.Level == Level.Stopped) B("Encender", () => _ = StartNodeToolAsync(_c.Stack.GatewayNeedsInstall, "la pasarela NIM", "Encendiendo la pasarela NIM…", () => _c.Stack.StartGatewayAsync()), "primary");
                break;
            case "vm":
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando el escritorio virtual…", async () => await _c.Stack.VmSetAsync(false) ? null : "No pude apagar el escritorio virtual."));
                else if (s.Level == Level.Stopped && S("docker")?.IsOk == true) B("Encender", () => _ = RunAsync("Encendiendo el escritorio virtual…", async () => await _c.Stack.VmSetAsync(true) ? null : "No pude encender el escritorio virtual."), "primary");
                else if (s.Level == Level.Missing && S("docker")?.IsOk == true) B("Crear", () => _ = RunAsync("Creando el escritorio virtual…", () => _c.Stack.CrearVmAsync(_c.VmApps.RutaSiHayApps())), "primary");
                if (s.Level != Level.Missing) body.Children.Add(AplicacionesVmBlock());
                break;
            case "entorno":
                if (s.Level == Level.Ok) B("Apagar", () => _ = RunAsync("Apagando el entorno de desarrollo…", () => _c.Stack.DevEnvSetAsync(false)));
                else if (s.Level == Level.Stopped && S("docker")?.IsOk == true) B("Encender", () => _ = RunAsync("Encendiendo el entorno de desarrollo…", () => _c.Stack.DevEnvSetAsync(true)), "primary");
                break;
            case "tailscale":
                if (s.Level == Level.Ok) B("Desactivar acceso desde fuera", () => _ = RunAsync("Desactivando el acceso desde fuera…", async () => { var r = await Remoto.RunAsync("detener"); _c.Stack.ForgetRemoto(); return r.Ok ? null : r.Mensaje; }));
                else if (s.Level == Level.Stopped) B("Activar acceso desde fuera", () => _ = RunAsync("Activando el acceso desde fuera…", async () => { var r = await Remoto.RunAsync("publicar"); _c.Stack.ForgetRemoto(); return r.Ok ? null : r.Mensaje + (string.IsNullOrEmpty(r.AuthUrl) ? "" : " " + r.AuthUrl); }), "primary");
                B("Ajustes y QR del celular", () => _c.OpenSettings("remoto"));
                break;
        }
        var guideId = s.Id == "container" && S("docker")?.Level == Level.Missing ? "docker" : s.Id;
        var hasGuide = s.Level == Level.Missing || (s.Id == "bridge" && s.Level != Level.Ok);
        if (hasGuide)
        {
            // Si falta algo, la guía se abre sola (hasta que la persona la oculte).
            var shown = _openGuides.Contains(s.Id) || (s.Level == Level.Missing && !_closedGuides.Contains(s.Id));
            B(shown ? "Ocultar guía" : "Ver guía de instalación", () =>
            {
                if (shown) { _openGuides.Remove(s.Id); _closedGuides.Add(s.Id); } else { _openGuides.Add(s.Id); _closedGuides.Remove(s.Id); }
                Render();
            }, s.Level == Level.Missing && !shown ? "primary" : "tonal");
            if (shown) foreach (var g in LocalStack.GuideFor(guideId)) body.Children.Add(GuideCard(g));
        }
        if (btns.Children.Count > 0) body.Children.Insert(2, btns);
        return Ui.Card(body, Ui.SurfaceHigh, 16, new Thickness(16, 14));
    }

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
