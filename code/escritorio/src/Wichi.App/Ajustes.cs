using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Atajos de teclado de Wichi: una sola lista que usan la ventana (para ejecutarlos) y la página «Atajos de teclado» (para mostrarlos).</summary>
public static class Atajos
{
    public sealed record Def(Key Key, string Nombre, string Texto, Action<AppController> Hacer, Key? Otra = null, bool IgnoraShift = false, bool NecesitaServidor = true)
    {
        public bool Coincide(KeyEventArgs e) =>
            (e.Key == Key || (Otra != null && e.Key == Otra)) && (e.KeyModifiers & Mod) != 0 && (e.KeyModifiers & KeyModifiers.Alt) == 0
            && (IgnoraShift || (e.KeyModifiers & KeyModifiers.Shift) == 0);
        public string Etiqueta => ModTxt + " + " + Nombre;
    }

    /// <summary>Ctrl en Windows y Linux; ⌘ en macOS.</summary>
    public static KeyModifiers Mod => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
    public static string ModTxt => OperatingSystem.IsMacOS() ? "⌘" : "Ctrl";

    private static readonly double[] Pasos = { 0.85, 0.9, 1.0, 1.1, 1.25, 1.5 };
    private static double Siguiente(double actual, int dir)
    {
        var i = Array.FindIndex(Pasos, p => Math.Abs(p - actual) < 0.001);
        if (i < 0) i = Array.FindIndex(Pasos, p => p >= actual - 0.001);
        if (i < 0) i = Pasos.Length - 1;
        return Pasos[Math.Clamp(i + dir, 0, Pasos.Length - 1)];
    }

    public static readonly Def[] Lista =
    {
        new(Key.N, "N", "Nueva conversación", c => c.NewChat()),
        new(Key.H, "H", "Historial completo", c => c.OpenHistory()),
        new(Key.B, "B", "Base de conocimiento (bóveda de notas)", c => c.OpenVault()),
        new(Key.U, "U", "Consumo de tokens", c => c.OpenUsage()),
        new(Key.L, "L", "Mi PC (servidor local)", c => c.OpenLocalStack()),
        new(Key.OemComma, ",", "Ajustes", c => c.OpenSettings(), NecesitaServidor: false),
        new(Key.K, "K", "Atajos de teclado (esta lista)", c => c.OpenSettings("atajos"), NecesitaServidor: false),
        new(Key.OemPlus, "+", "Agrandar la interfaz", c => c.UiScale = Siguiente(c.UiScale, +1), Key.Add, IgnoraShift: true, NecesitaServidor: false),
        new(Key.OemMinus, "−", "Achicar la interfaz", c => c.UiScale = Siguiente(c.UiScale, -1), Key.Subtract, NecesitaServidor: false),
        new(Key.D0, "0", "Tamaño normal de la interfaz", c => c.UiScale = 1.0, Key.NumPad0, NecesitaServidor: false),
    };
}

/// <summary>
/// Ajustes: menú de secciones a la izquierda (con buscador) y la página de la sección a la derecha.
/// Lo que está en el panel lateral de la app (nueva conversación, historial, bóveda, consumo, Mi PC) sigue ahí como acceso rápido.
/// </summary>
public sealed class SettingsView : UserControl
{
    private sealed record Sec(string Id, string Titulo, string Icono, string Palabras, int Grupo);

    private static readonly Sec[] Todas =
    {
        new("cuenta", "Cuenta", "cuenta.png", "cuenta usuario contraseña sesión iniciar cerrar nombre", 0),
        new("uso", "Uso", "uso.png", "consumo tokens gasto uso libro", 0),
        new("apariencia", "Apariencia", "apariencia.png", "tema tamaño zoom texto interfaz letra oscuro", 1),
        new("personalizacion", "Personalización", "personalizacion.png", "voz nombre hey personalidad system prompt jarvis llamar", 1),
        new("voz", "Perfiles y voz", "personalizacion.png", "perfil perfiles tarjeta voz micrófono hablante reconocer identidad listener identity", 1),
        new("agentes", "Agentes", "agentes.png", "agente agentes conocimiento instrucciones herramientas conectores plan", 1),
        new("memoria", "Memoria", "memoria.png", "memoria notas recordar recuerdos", 1),
        new("atajos", "Atajos de teclado", "atajos.png", "atajos teclado teclas rápidas ctrl comandos zoom", 1),
        new("notificaciones", "Notificaciones", "notificaciones.png", "avisos notificaciones alertas", 1),
        new("seguridad", "Seguridad", "seguridad.png", "seguridad permisos contraseña claves auditoría protección siempre", 1),
        new("privacidad", "Privacidad", "privacidad.png", "privacidad datos copia local borrar olvidar carpeta", 1),
        new("integraciones", "Integraciones", "integraciones.png", "integraciones slack whatsapp kaggle copilot chrome aplicaciones servicios externos mcp conectores", 2),
        new("mensajeria", "Mensajería", "integraciones.png", "slack discord enviar leer mensajes canales servidores", 2),
        new("remoto", "Acceso desde fuera de casa", "acceso_desde_fuera_de_casa.png", "remoto fuera casa tailscale vpn celular otra red internet qr", 2),
        new("servidores", "Servidores y claves", "servidores_y_claves.png", "servidor nvidia clave render qr cowork vps", 2),
        new("proveedores", "Proveedores de modelos", "proveedores_de_modelos.png", "proveedores modelos nvidia openai anthropic ollama colibri gateway api", 2),
        new("actualizaciones", "Actualizaciones", "actualizaciones.png", "actualizar versión descargar", 2),
        new("acerca", "Acerca de Wichi", "acerca_de.png", "versión acerca licencia github", 2),
    };

    private readonly AppController _c;
    private readonly StackPanel _menu = new() { Spacing = 2 };
    private readonly TextBox _search = Ui.Input("Buscar en Ajustes…");
    private readonly ContentControl _page = new();
    private string _sel;

    public SettingsView(AppController c, string? section = null)
    {
        _c = c;
        _sel = Todas.Any(s => s.Id == section) ? section! : "cuenta";

        var title = Ui.Txt("Configuración", 20, Ui.Text, FontWeight.SemiBold, false); title.Margin = new Thickness(18, 18, 18, 8);
        _search.Margin = new Thickness(12, 0, 12, 8);
        _search.TextChanged += (_, _) => RebuildMenu();
        var scroll = new ScrollViewer { Content = new Border { Padding = new Thickness(10, 0), Child = _menu }, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var back = MenuButton("volver.png", "Volver", false, () => c.CloseSettings());
        var disc = MenuButton("desconectar.png", "Desconectar de este servidor", false, () => Overlays.Confirm("¿Desconectar?", "Wichi se desconecta del servidor actual (no se borra nada). Podrás volver a conectarte desde el panel lateral.", "Desconectar", () => c.Disconnect()));
        var foot = new Border { Padding = new Thickness(10, 6, 10, 12), BorderBrush = Ui.Border, BorderThickness = new Thickness(0, 1, 0, 0), Child = Ui.VStack(2, back, disc) };

        var left = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        Grid.SetRow(_search, 1); Grid.SetRow(scroll, 2); Grid.SetRow(foot, 3);
        left.Children.Add(title); left.Children.Add(_search); left.Children.Add(scroll); left.Children.Add(foot);
        var side = new Border { Width = 280, Background = Ui.Side, BorderBrush = Ui.Border, BorderThickness = new Thickness(0, 0, 1, 0), Child = left };

        var root = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        root.Children.Add(side);
        var right = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = new Border { MaxWidth = 780, Padding = new Thickness(30, 26, 30, 40), HorizontalAlignment = HorizontalAlignment.Center, Child = _page } };
        Grid.SetColumn(right, 1); root.Children.Add(right);
        Content = root;

        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.SettingsSection) && _c.SettingsSection is { } s && Todas.Any(x => x.Id == s)) Select(s); };
        RebuildMenu(); ShowPage();
    }

    // «Uso» es lo mismo que «Consumo de tokens» del panel lateral: abre esa pantalla directamente
    private void Select(string id) { if (id == "uso") { _c.OpenUsage(); return; } _sel = id; RebuildMenu(); ShowPage(); }

    private Button MenuButton(string icon, string text, bool selected, Action click)
    {
        var fg = selected ? Ui.Text : Ui.Muted;
        var b = new Button
        {
            Background = selected ? Ui.SurfaceTop : Ui.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(10), Cursor = new Cursor(StandardCursorType.Hand),
            Content = Ui.HStack(12, Ui.Icon(icon, 19), Ui.Txt(text, 14.5, selected ? Ui.Text : Ui.Text, selected ? FontWeight.SemiBold : FontWeight.Normal, false)),
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void RebuildMenu()
    {
        _menu.Children.Clear();
        var q = (_search.Text ?? "").Trim();
        var vistas = Todas.Where(s => q.Length == 0 || s.Titulo.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Palabras.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        int grupo = -1;
        foreach (var s in vistas)
        {
            if (grupo != -1 && s.Grupo != grupo) _menu.Children.Add(new Border { Height = 1, Background = Ui.Border, Margin = new Thickness(8, 8) });
            grupo = s.Grupo;
            var sec = s;
            _menu.Children.Add(MenuButton(s.Icono, s.Titulo, s.Id == _sel, () => Select(sec.Id)));
        }
        if (vistas.Count == 0) _menu.Children.Add(Ui.Txt("Nada coincide con «" + q + "».", 13, Ui.Muted));
    }

    private void ShowPage()
    {
        var s = Todas.First(x => x.Id == _sel);
        Control body;
        try { body = Page(s.Id); }
        catch (Exception e) { body = Ui.Txt("No se pudo mostrar esta sección: " + e.Message, 13.5, Ui.Error); }
        _page.Content = Ui.VStack(18, Ui.HStack(12, Icons.Make(s.Icono, 26, Ui.Primary), Ui.Txt(s.Titulo, 26, Ui.Text, FontWeight.Light, false)), body);
    }

    private static Control Section(string title, params Control[] body) =>
        Ui.Card(Ui.VStack(10, new Control[] { Ui.Txt(title, 16, Ui.Text, FontWeight.SemiBold) }.Concat(body).ToArray()), Ui.SurfaceHigh, 18, new Thickness(18));

    private static Control Note(string t) => Ui.Txt(t, 13.5, Ui.Muted);

    private Control Page(string id) => id switch
    {
        "cuenta" => PCuenta(),
        "uso" => PUso(),
        "apariencia" => PApariencia(),
        "personalizacion" => new PerfilView(_c, "personalizacion"),
        "voz" => new VozView(_c),
        "agentes" => new PerfilView(_c, "agentes"),
        "memoria" => new PerfilView(_c, "memoria"),
        "atajos" => PAtajos(),
        "notificaciones" => PNotificaciones(),
        "seguridad" => PSeguridad(),
        "privacidad" => PPrivacidad(),
        "integraciones" => PIntegraciones(),
        "mensajeria" => new MensajeriaView(_c),
        "remoto" => PRemoto(),
        "servidores" => PServidores(),
        "proveedores" => new ProveedoresModelosView(_c),
        "actualizaciones" => Section("Versión y actualizaciones", UpdateBox()),
        _ => PAcerca(),
    };

    // ───────── Cuenta ─────────
    private Control PCuenta()
    {
        var c = _c;
        var estado = c.Account != null
            ? Ui.VStack(8, Note("Sesión iniciada como «" + c.Account.Name + "». Tu nombre y tu contraseña son también el usuario y la contraseña de tu servidor Wichinion."),
                Ui.HStack(8, Ui.Btn("Personalización", () => Select("personalizacion"), "primary"), Ui.Btn("Agentes", () => Select("agentes")), Ui.Btn("Memoria", () => Select("memoria"))),
                Ui.Btn("Cerrar sesión", () => Overlays.Confirm("¿Cerrar sesión?", "Se olvida la cuenta de este equipo (el nombre y la contraseña). Tus servidores guardados y tus notas no se tocan. Para volver tendrás que iniciar sesión o crear una cuenta.", "Cerrar sesión", () => c.SignOut()), "danger"))
            : Ui.VStack(8, Note("Sin cuenta en este equipo. Tu nombre y tu contraseña serán también el usuario y la contraseña de tu Wichinion."),
                Ui.Btn("Crear cuenta o iniciar sesión", () => c.Screen = AppScreen.Account, "primary"));
        return Ui.VStack(14,
            Section("Tu cuenta de Wichi", estado),
            Section("Servidor actual", Note((c.ServerName.Length > 0 ? c.ServerName : "Sin servidor") + " · " + (c.ServerKind == "cowork" ? "Cowork (en la nube)" : "Local (tu PC)") + (c.ServerUrl.Length > 0 ? "\n" + c.ServerUrl : "")),
                Ui.Btn("Cambiar de servidor…", () => Select("servidores"))));
    }

    // ───────── Uso ─────────
    private Control PUso() => Ui.VStack(14,
        Section("Consumo de tokens", Note("Cuántos tokens gastó cada conversación y cada día, con el libro de consumo guardado en este equipo."), Ui.Btn("Abrir el libro de consumo", () => _c.OpenUsage(), "primary")),
        Section("Acceso rápido", Note("También está en el panel lateral (Consumo de tokens) y con el atajo " + Atajos.ModTxt + " + U.")));

    // ───────── Apariencia ─────────
    private Control PApariencia()
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var p in new[] { 0.85, 0.9, 1.0, 1.1, 1.25, 1.5 })
        {
            var v = p; var on = Math.Abs(_c.UiScale - v) < 0.001;
            var b = Ui.Btn(Math.Round(v * 100) + " %", () => { _c.UiScale = v; ShowPage(); }, on ? "primary" : "tonal");
            b.Margin = new Thickness(0, 0, 8, 8); row.Children.Add(b);
        }
        return Ui.VStack(14,
            Section("Tamaño de la interfaz", Note("Agranda o achica todo lo que ves en Wichi. También con " + Atajos.ModTxt + " + y " + Atajos.ModTxt + " − (y " + Atajos.ModTxt + " + 0 para volver al normal)."), row),
            Section("Tema", Note("Oscuro (negro grisáceo), igual que la app del celular. El tema claro llegará más adelante.")));
    }

    // ───────── Atajos ─────────
    private Control PAtajos()
    {
        var lista = new StackPanel { Spacing = 8 };
        void Fila(string tecla, string texto)
        {
            var chip = new Border { Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5), MinWidth = 120, Child = Ui.Txt(tecla, 13, Ui.Text, FontWeight.SemiBold, false) };
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*") };
            g.Children.Add(chip); var t = Ui.Txt(texto, 14, Ui.Text); t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 1); g.Children.Add(t);
            lista.Children.Add(g);
        }
        foreach (var d in Atajos.Lista) Fila(d.Etiqueta, d.Texto);
        Fila("Esc", "Detener al agente mientras trabaja");
        var composer = new StackPanel { Spacing = 8 };
        void FilaC(string tecla, string texto)
        {
            var chip = new Border { Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5), MinWidth = 120, Child = Ui.Txt(tecla, 13, Ui.Text, FontWeight.SemiBold, false) };
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*") };
            g.Children.Add(chip); var t = Ui.Txt(texto, 14, Ui.Text); t.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(t, 1); g.Children.Add(t);
            composer.Children.Add(g);
        }
        FilaC("Enter", "Enviar el mensaje");
        FilaC("Mayús + Enter", "Salto de línea");
        FilaC("/", "Comandos y skills");
        return Ui.VStack(14,
            Section("En toda la app", Note("Funcionan desde cualquier pantalla (" + Atajos.ModTxt + " = " + (OperatingSystem.IsMacOS() ? "Comando" : "Control") + ")."), lista),
            Section("En el cuadro de mensaje", composer));
    }

    // ───────── Notificaciones ─────────
    private Control PNotificaciones()
    {
        var notif = new ToggleSwitch { IsChecked = _c.NotificationsEnabled, OnContent = "Activados", OffContent = "Desactivados" };
        notif.IsCheckedChanged += (_, _) => _c.NotificationsEnabled = notif.IsChecked == true;
        return Section("Avisos de escritorio", Note("Una notificación cuando el agente termina o pide permiso y la ventana no está al frente."), notif);
    }

    // ───────── Seguridad ─────────
    private Control PSeguridad()
    {
        var c = _c;
        var estado = new StackPanel { Spacing = 6 };
        estado.Children.Add(Note("Revisando el servidor…"));
        var guardados = new StackPanel { Spacing = 6 };
        guardados.Children.Add(Note("Cargando…"));

        async Task CargarEstado()
        {
            var api = c.Api;
            var lineas = new List<Control>();
            try
            {
                if (api == null) throw new InvalidOperationException("Conéctate a un servidor para ver su estado de seguridad.");
                var d = (await api.GetAsync("/api/experimental/security"))?["data"] as JsonArray;
                if (d == null) throw new InvalidOperationException("Este servidor no informa su estado de seguridad (necesita Wichinion).");
                foreach (var o in d.Objects())
                {
                    var nivel = o.Str("level");
                    var (ico, col) = nivel == "ok" ? ("✓", Ui.Green) : nivel == "error" ? ("✗", Ui.Error) : ("!", Ui.Accent);
                    var f = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*") };
                    var i = Ui.Txt(ico, 15, col, FontWeight.Bold, false); f.Children.Add(i);
                    var t = Ui.Txt(o.Str("msg"), 13.5, Ui.Text); Grid.SetColumn(t, 1); f.Children.Add(t);
                    lineas.Add(f);
                }
                if (lineas.Count == 0) lineas.Add(Note("Sin observaciones."));
            }
            catch (Exception e) { lineas.Clear(); lineas.Add(Note(e is ApiError ? "No se pudo leer: " + e.Message : e.Message)); }
            Dispatcher.UIThread.Post(() => { estado.Children.Clear(); foreach (var l in lineas) estado.Children.Add(l); });
        }

        async Task CargarGuardados()
        {
            var api = c.Api;
            var filas = new List<Control>();
            try
            {
                if (api == null) throw new InvalidOperationException("Conéctate a un servidor para ver tus permisos guardados.");
                var d = (await api.GetAsync("/api/permission/saved"))?["data"] as JsonArray;
                foreach (var o in (d ?? new JsonArray()).Objects())
                {
                    var id = o.Str("id");
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                    g.Children.Add(Ui.VStack(0, Ui.Txt(o.Str("action"), 13.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(o.Str("resource"), 12, Ui.Muted, wrap: false)));
                    var q = Ui.Btn("Quitar", () => _ = Quitar(id), "danger"); Grid.SetColumn(q, 1); g.Children.Add(q);
                    filas.Add(g);
                }
                if (filas.Count == 0) filas.Add(Note("No has marcado «Siempre» en ningún permiso: Wichi te pregunta cada vez."));
            }
            catch (Exception e) { filas.Clear(); filas.Add(Note(e.Message)); }
            Dispatcher.UIThread.Post(() => { guardados.Children.Clear(); foreach (var f in filas) guardados.Children.Add(f); });
        }
        async Task Quitar(string id)
        {
            try { await c.Api!.DeleteAsync("/api/permission/saved/" + Uri.EscapeDataString(id)); } catch (Exception e) { c.Notice = "No se pudo quitar el permiso: " + e.Message; }
            await CargarGuardados();
        }
        _ = CargarEstado(); _ = CargarGuardados();

        return Ui.VStack(14,
            Section("Estado de seguridad del servidor", Note("Una revisión automática de la configuración del servidor al que estás conectado (no incluye secretos)."), estado, Ui.Btn("Volver a revisar", () => { estado.Children.Clear(); estado.Children.Add(Note("Revisando…")); _ = CargarEstado(); })),
            Section("Permisos que dijiste «Siempre»", Note("Wichi pregunta antes de editar, ejecutar comandos o salir a internet. Si alguna vez elegiste «Siempre», aquí lo puedes quitar."), guardados),
            Section("Contraseñas y claves de este equipo", Note("Se guardan con: " + c.SecretStoreName + ". Nunca van en archivos de texto ni se envían a nadie más que a tu servidor.")),
            Section("Sesión", Ui.HStack(8,
                c.Account != null ? Ui.Btn("Cerrar sesión", () => Overlays.Confirm("¿Cerrar sesión?", "Se olvida la cuenta de este equipo (el nombre y la contraseña). Tus servidores guardados no se tocan.", "Cerrar sesión", () => c.SignOut()), "danger") : Ui.Btn("Crear cuenta…", () => c.Screen = AppScreen.Account, "primary"),
                Ui.Btn("Desconectar del servidor", () => c.Disconnect(), "danger"))));
    }

    // ───────── Privacidad ─────────
    private Control PPrivacidad()
    {
        var c = _c;
        return Ui.VStack(14,
            Section("Qué guarda Wichi en este equipo", Note("• Los datos de la app (ajustes, copia de tus conversaciones y libro de consumo) en una carpeta tuya.\n• Tus contraseñas en el almacén seguro del sistema.\n• Nada se envía a terceros: tus mensajes van a tu servidor, y este los manda a NVIDIA con tu clave."),
                Ui.Btn("Abrir la carpeta de datos de Wichi", () => Shell.Open(AppPaths.Root))),
            Section("Copia local de conversaciones", Note("Si tu servidor gratuito se reinicia y pierde las conversaciones, la app las devuelve desde esta copia. Se borra al olvidar el servidor.")),
            Section("Borrar mis datos de este equipo", Note("Olvida todos los servidores guardados, con sus contraseñas y la copia local de sus conversaciones. El servidor en sí y tus notas no se tocan."),
                Ui.Btn("Olvidar todos los servidores…", () => Overlays.Confirm("¿Olvidar todos los servidores?", $"Se quitan {c.Servers.Count} servidor(es) de este equipo, con su contraseña y la copia de sus conversaciones. Los servidores no se tocan.", "Olvidar todos", () => { foreach (var s in c.Servers.ToList()) c.ForgetServer(s); }), "danger")));
    }

    // ───────── Integraciones ─────────
    private Control PIntegraciones()
    {
        var c = _c;
        var conectores = new StackPanel { Spacing = 6 };
        conectores.Children.Add(Note("Cargando…"));
        async Task Cargar()
        {
            var filas = new List<Control>();
            try
            {
                if (c.Api == null) throw new InvalidOperationException("Conéctate a un servidor para ver sus conectores.");
                var d = (await c.Api.GetAsync("/api/mcp"))?["data"] as JsonArray;
                foreach (var o in (d ?? new JsonArray()).Objects())
                {
                    var st = o["status"] is JsonObject so ? so.Str("status") : "";
                    var ok = st == "connected";
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*,Auto") };
                    g.Children.Add(Ui.Txt(ok ? "●" : "○", 14, ok ? Ui.Green : Ui.Muted, wrap: false));
                    var n = Ui.Txt(o.Str("name"), 14, Ui.Text, FontWeight.SemiBold, false); Grid.SetColumn(n, 1); g.Children.Add(n);
                    var e = Ui.Txt(st switch { "connected" => "conectado", "disabled" => "apagado", "failed" => "falló", "disconnected" => "desconectado", _ => st }, 12.5, ok ? Ui.Green : Ui.Muted, wrap: false); Grid.SetColumn(e, 2); g.Children.Add(e);
                    filas.Add(g);
                }
                if (filas.Count == 0) filas.Add(Note("Este servidor no tiene conectores. Se añaden al servidor (por ejemplo, desde la app del celular o la PWA)."));
            }
            catch (Exception e) { filas.Clear(); filas.Add(Note(e.Message)); }
            Dispatcher.UIThread.Post(() => { conectores.Children.Clear(); foreach (var f in filas) conectores.Children.Add(f); });
        }
        _ = Cargar();

        // ───────── Advertencia de extensiones de terceros ─────────
        var aviso = new Border
        {
            Background = Ui.SurfaceHigh,
            BorderBrush = Ui.Accent,
            BorderThickness = new Thickness(0, 0, 0, 0),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Child = Ui.VStack(10,
                Ui.HStack(8,
                    Ui.Txt("⚠", 20, Ui.Accent, FontWeight.Bold, false),
                    Ui.Txt("Extensiones de terceros", 16, Ui.Text, FontWeight.SemiBold, false)),
                Ui.Txt("Las integraciones con aplicaciones externas (Slack, WhatsApp, Kaggle, Google Maps, Discord, GitHub Copilot, Chrome y otras) son creadas por Wichi o por terceros. Pueden leer o escribir datos en tu servidor, en tus archivos o en cuentas externas. Wichi no las audita ni se hace responsable de su uso: activa solo las que conozcas y confíes. Puedes desactivar cualquier integración en cualquier momento.", 13, Ui.Muted, wrap: true))
        };

        // ───────── Lista de integraciones disponibles ─────────
        var lista = new StackPanel { Spacing = 10 };

        void Integracion(string id, string nombre, string desc, string estado, Color colorEstado, Action accion, string txtAccion)
        {
            var chip = new Border
            {
                Background = estado == "disponible" ? new SolidColorBrush(Colors.Green) : estado == "en-desarrollo" ? new SolidColorBrush(Colors.Orange) : new SolidColorBrush(Colors.Gray),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 2),
                Child = Ui.Txt(estado == "disponible" ? "Disponible" : estado == "en-desarrollo" ? "En desarrollo" : "No disponible", 10, Brushes.White, FontWeight.SemiBold, false)
            };
            var btn = Ui.Btn(txtAccion, accion, "primary");
            if (accion == null) btn.IsEnabled = false;
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("32,*,Auto,Auto,Auto"),
                Margin = new Thickness(0, 0, 0, 4)
            };
            row.Children.Add(Icons.Make("puzzle", 20, Ui.Muted));
            var info = Ui.VStack(4,
                Ui.Txt(nombre, 14, Ui.Text, FontWeight.SemiBold, false),
                Ui.Txt(desc, 12, Ui.Muted, wrap: true));
            Grid.SetColumn(info, 1); row.Children.Add(info);
            row.Children.Add(chip); Grid.SetColumn(chip, 2);
            row.Children.Add(btn); Grid.SetColumn(btn, 3);
            var estadoTxt = Ui.Txt(estado == "disponible" ? "Listo para conectar" : estado == "en-desarrollo" ? "Llegará en una próxima versión" : "", 11, Ui.Muted);
            Grid.SetColumn(estadoTxt, 4); row.Children.Add(estadoTxt);
            lista.Children.Add(Ui.Card(row, Ui.Surface, 12, new Thickness(14, 10)));
        }

        // WhatsApp — disponible
        Integracion("whatsapp", "WhatsApp", "Enlaza Wichi con WhatsApp para enviar y recibir mensajes desde tus conversaciones. Se configura con un código QR y tu número de teléfono.", "disponible", Colors.Green,
            () => AbrirConfigWhatsApp(c), "Configurar");

        // Slack — disponible
        Integracion("slack", "Slack", "Lleva las respuestas de Wichi a un canal o mensaje directo de Slack. Usa un bot de Slack y un token de la aplicación.", "disponible", Colors.Green,
            () => AbrirConfigSlack(c), "Configurar");

        // Kaggle — disponible
        Integracion("kaggle", "Kaggle", "Ejecuta notebooks y consulta datasets de Kaggle desde Wichi. Requiere tu clave de API de Kaggle (kaggle.json).", "disponible", Colors.Green,
            () => AbrirConfigKaggle(c), "Configurar");

        // Copilot — disponible
        Integracion("copilot", "GitHub Copilot", "Usa Wichi como asistente dentro de GitHub Copilot en VS Code o GitHub.com.", "disponible", Colors.Green,
            () => AbrirConfigCopilot(c), "Configurar");

        // Google Maps — disponible
        Integracion("googlemaps", "Google Maps", "Consulta ubicaciones, traza rutas y obtiene información de lugares desde Wichi usando la API de Google Maps.", "disponible", Colors.Green,
            () => AbrirConfigGoogleMaps(c), "Configurar");

        // Discord — disponible
        Integracion("discord", "Discord", "Envía las respuestas de Wichi a un canal o mensaje directo de Discord usando un bot y un webhook o token.", "disponible", Colors.Green,
            () => AbrirConfigDiscord(c), "Configurar");

        // Chrome — ya existe como conector MCP
        Integracion("chrome", "Puente de Chrome", "Controla el navegador Chrome desde el agente (abrir pestañas, hacer clic, escribir, capturas). Ya está disponible como conector MCP del servidor.", "disponible", Colors.Green,
            () => c.OpenLocalStack(), "Ver en Mi PC");

        return Ui.VStack(14,
            aviso,
            Section("Conectores (MCP)", Note("Herramientas extra que el agente puede usar: el escritorio virtual, tu Chrome, apps con API…"), conectores,
                Ui.HStack(8, Ui.Btn("Encender piezas en Mi PC…", () => c.OpenLocalStack()), Ui.Btn("Actualizar", () => { conectores.Children.Clear(); conectores.Children.Add(Note("Cargando…")); _ = Cargar(); }, "text"))),
            Section("Integraciones con apps y servicios", Note("Cada una se añade poco a poco. WhatsApp, Kaggle, Slack, Google Maps y Copilot se irán habilitando una a una."), lista),
            new PerfilView(_c, "integraciones"));
    }

    private void AbrirConfigWhatsApp(AppController c)
    {
        // Abre un diálogo para configurar la integración con WhatsApp
        var tel = Ui.Input("Tu número con código de país (ej. +57 300 000 0000)");
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnQr = null!;
        btnQr = Ui.Btn("Generar código QR", async () =>
        {
            var numero = tel.Text?.Trim() ?? "";
            if (numero.Length == 0) { msg.Text = "Escribe tu número de teléfono."; return; }
            btnQr.IsEnabled = false; msg.Text = "Generando enlace de WhatsApp…";
            try
            {
                var enlace = $"https://wa.me/{numero.TrimStart('+', ' ')}?text=Hola%20Wichi";
                Shell.Open(enlace);
                msg.Text = "Se abrió WhatsApp. Escanea el código QR si usas WhatsApp Web o continúa en la app.";
            }
            catch (Exception e) { msg.Text = "No se pudo abrir: " + e.Message; btnQr.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("¿Cómo funciona?", () => Shell.Open("https://faq.whatsapp.com/"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar WhatsApp", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Escribe tu número de teléfono (con código de país, ej. +57 300 000 0000). Se abrirá un chat de WhatsApp donde puedes empezar a hablar con Wichi.", 13, Ui.Muted, wrap: true),
            Ui.Txt("Número de teléfono", 12, Ui.Muted), tel,
            Ui.HStack(8, btnQr, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var layer = Overlays.Show(dlg, 460);
        btnCerrar.Click += (_, _) => Overlays.Close(layer!);
    }

    private void AbrirConfigKaggle(AppController c)
    {
        var user = Ui.Input("Tu nombre de usuario de Kaggle");
        var key = Ui.Input("Tu clave de API de Kaggle", password: true);
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar credenciales", async () =>
        {
            var u = user.Text?.Trim() ?? "";
            var k = key.Text?.Trim() ?? "";
            if (u.Length == 0 || k.Length == 0) { msg.Text = "Completa usuario y clave."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                // Guarda en el servidor (se envía como integración de perfil / conectores)
                await c.Api!.CallAsync("PUT", "/api/wichi/integracion/kaggle", JsonNode.Parse($"{{\"usuario\":\"{u}\",\"clave\":\"{k}\"}}"));
                msg.Text = "✓ Credenciales de Kaggle guardadas.";
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Conseguir clave de API", () => Shell.Open("https://www.kaggle.com/settings"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Kaggle", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Kaggle te permite ejecutar notebooks y consultar datasets desde Wichi. Necesitas tu nombre de usuario y tu clave de API (la bajas de kaggle.com/settings → «Create New API Token»).", 13, Ui.Muted, wrap: true),
            Ui.Txt("Nombre de usuario", 12, Ui.Muted), user,
            Ui.Txt("Clave de API", 12, Ui.Muted), key,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var l = Overlays.Show(dlg, 460);
        btnCerrar.Click += (_, _) => Overlays.Close(l!);
    }

    private void AbrirConfigSlack(AppController c)
    {
        var token = Ui.Input("Token de tu bot de Slack (xoxb-…)", password: true);
        var canal = Ui.Input("Canal o usuario (ej. #general o @usuario)");
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar credenciales", async () =>
        {
            var t = token.Text?.Trim() ?? "";
            var ch = canal.Text?.Trim() ?? "";
            if (t.Length == 0 || ch.Length == 0) { msg.Text = "Completa el token y el canal."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await c.Api!.CallAsync("PUT", "/api/wichi/integracion/slack", JsonNode.Parse($"{{\"token\":\"{t}\",\"canal\":\"{ch}\"}}"));
                msg.Text = "✓ Credenciales de Slack guardadas.";
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Crear un bot en Slack", () => Shell.Open("https://api.slack.com/apps"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Slack", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Slack te permite enviar las respuestas de Wichi a un canal o mensaje directo. Necesitas crear un bot en api.slack.com, instalarlo en tu workspace y copiar su token (xoxb-…).", 13, Ui.Muted, wrap: true),
            Ui.Txt("Token del bot", 12, Ui.Muted), token,
            Ui.Txt("Canal o usuario", 12, Ui.Muted), canal,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var layer = Overlays.Show(dlg, 480);
        btnCerrar.Click += (_, _) => Overlays.Close(layer!);
    }

    private void AbrirConfigCopilot(AppController c)
    {
        var token = Ui.Input("Token de GitHub (ghp_…)", password: true);
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar credenciales", async () =>
        {
            var t = token.Text?.Trim() ?? "";
            if (t.Length == 0) { msg.Text = "Escribe tu token de GitHub."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await c.Api!.CallAsync("PUT", "/api/wichi/integracion/copilot", JsonNode.Parse($"{{\"token\":\"{t}\"}}"));
                msg.Text = "✓ Credenciales de GitHub Copilot guardadas.";
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Crear token en GitHub", () => Shell.Open("https://github.com/settings/tokens"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar GitHub Copilot", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Usa Wichi como asistente dentro de GitHub Copilot en VS Code o GitHub.com. Necesitas un token de acceso personal de GitHub con permisos de lectura y escritura de repositorios.", 13, Ui.Muted, wrap: true),
            Ui.Txt("Token de GitHub", 12, Ui.Muted), token,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var l = Overlays.Show(dlg, 480);
        btnCerrar.Click += (_, _) => Overlays.Close(l!);
    }

    private void AbrirConfigGoogleMaps(AppController c)
    {
        var apiKey = Ui.Input("API Key de Google Maps (AIza…)", password: true);
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar credenciales", async () =>
        {
            var k = apiKey.Text?.Trim() ?? "";
            if (k.Length == 0) { msg.Text = "Escribe tu API Key de Google Maps."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await c.Api!.CallAsync("PUT", "/api/wichi/integracion/googlemaps", JsonNode.Parse($"{{\"apiKey\":\"{k}\"}}"));
                msg.Text = "✓ Credenciales de Google Maps guardadas.";
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Conseguir API Key", () => Shell.Open("https://console.cloud.google.com/apis/credentials"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Google Maps", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Google Maps te permite consultar ubicaciones, trazar rutas y obtener información de lugares desde Wichi. Necesitas una API Key de Google Cloud Console con las APIs de Maps y Places activadas.", 13, Ui.Muted, wrap: true),
            Ui.Txt("API Key de Google Maps", 12, Ui.Muted), apiKey,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var l2 = Overlays.Show(dlg, 480);
        btnCerrar.Click += (_, _) => Overlays.Close(l2!);
    }

    private void AbrirConfigDiscord(AppController c)
    {
        var token = Ui.Input("Token del bot de Discord (Bot xxxx…) o URL de webhook", password: true);
        var canal = Ui.Input("Canal o ID (ej. #general o 123456789012345678)");
        var msg = Ui.Txt("", 13, Ui.Accent);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar credenciales", async () =>
        {
            var t = token.Text?.Trim() ?? "";
            var ch = canal.Text?.Trim() ?? "";
            if (t.Length == 0) { msg.Text = "Escribe el token o webhook de Discord."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await c.Api!.CallAsync("PUT", "/api/wichi/integracion/discord", JsonNode.Parse($"{{\"token\":\"{t}\",\"canal\":\"{ch}\"}}"));
                msg.Text = "✓ Credenciales de Discord guardadas.";
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Crear bot en Discord", () => Shell.Open("https://discord.com/developers/applications"), "text");
        var btnCerrar = Ui.Btn("Cerrar", () => { }, "text");
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Discord", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Discord te permite enviar las respuestas de Wichi a un servidor o canal. Necesitas un bot de Discord (discord.com/developers/applications) o una URL de webhook del canal.", 13, Ui.Muted, wrap: true),
            Ui.Txt("Token o webhook", 12, Ui.Muted), token,
            Ui.Txt("Canal o ID", 12, Ui.Muted), canal,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Ui.HStack(8, btnCerrar));
        var layer = Overlays.Show(dlg, 480);
        btnCerrar.Click += (_, _) => Overlays.Close(layer!);
    }

    // ───────── Acceso desde fuera de casa (Tailscale) ─────────
    private Control PRemoto()
    {
        var c = _c;
        var estado = Ui.Txt("Comprobando…", 14.5, Ui.Text, FontWeight.SemiBold);
        var detalle = Ui.Txt("", 13.5, Ui.Muted);
        var acciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        string? url = null;
        Button? bQr = null;

        void Pintar(RemotoInfo r)
        {
            Dispatcher.UIThread.Post(() =>
            {
                estado.Text = r.Mensaje.Length > 0 ? r.Mensaje : "Sin información.";
                estado.Foreground = r.Ok && r.Publicado ? Ui.Primary : r.Ok ? Ui.Text : Ui.Error;
                detalle.Text = r.Aviso.Length > 0 ? r.Aviso : "";
                url = r.Publicado && r.Url.Length > 0 ? r.Url : null;
                acciones.Children.Clear();
                void Add(string t, Action a, string kind = "tonal") => acciones.Children.Add(Ui.Btn(t, a, kind));
                if (r.Estado == "sin-instalar") Add("Descargar Tailscale", () => Shell.Open(r.Ayuda.Length > 0 ? r.Ayuda : "https://tailscale.com/download"), "primary");
                else if (r.Estado == "sin-sesion") Add("Entrar a Tailscale", async () => { var x = await Remoto.RunAsync("iniciar-sesion"); if (x.Ok && x.Url.Length > 0) Shell.Open(x.Url); else Pintar(x); }, "primary");
                else if (r.Estado == "conectado" && !r.Publicado) Add("Activar acceso desde fuera", async () => { estado.Text = "Activando…"; Pintar(await Remoto.RunAsync("publicar")); }, "primary");
                else if (r.Estado == "conectado" && r.Publicado)
                {
                    Add("Copiar dirección", () => Cb.Set(url!));
                    Add("QR para el celular", () => MostrarQr(c, url!), "primary");
                    Add("Desactivar", async () => { await Remoto.RunAsync("detener"); Pintar(await Remoto.RunAsync("estado")); });
                }
                if (r.Codigo == "https-desactivado" && r.Ayuda.Length > 0) Add("Activar HTTPS en Tailscale", () => Shell.Open(r.Ayuda), "primary");
                Add("Volver a comprobar", async () => { estado.Text = "Comprobando…"; Pintar(await Remoto.RunAsync("estado")); });
            });
        }
        _ = Task.Run(async () => Pintar(await Remoto.RunAsync("estado")));

        return Ui.VStack(14,
            Section("Estado", estado, detalle, acciones),
            Section("Cómo funciona",
                Note("Tailscale crea una red privada entre tus dispositivos. Con ella, tu celular llega a Wichi en este PC desde cualquier red (datos móviles, otra casa) sin abrir puertos del router y sin que el servidor quede público: solo entran tus dispositivos."),
                Note("1. Instala Tailscale en este PC y en el celular, y entra con la misma cuenta.\n2. Pulsa «Activar acceso desde fuera» aquí (una sola vez, hace falta que HTTPS esté activo en tu cuenta de Tailscale).\n3. En el celular: toca «QR para el celular» o agrega un servidor con la dirección que sale aquí y la contraseña de este servidor."),
                Note("El Motor sigue pidiendo contraseña. Si no la tiene, Wichi no lo publica.")));
    }

    private static void MostrarQr(AppController c, string url)
    {
        // Mismo enlace que «QR» de Servidores, pero con la dirección privada de Tailscale en lugar de la local
        Overlays.ShowQr(new Server("Mi PC (Tailscale)", url, c.Password, "vps", c.ServerUser));
    }

    // ───────── Servidores y claves ─────────
    private Control PServidores()
    {
        var c = _c;
        var key = Ui.Input("nvapi-…", password: true);
        var msg = Ui.Txt("", 13, Ui.Accent);
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.KeyMsg)) Dispatcher.UIThread.Post(() => msg.Text = c.KeyMsg ?? ""); };
        msg.Text = c.KeyMsg ?? "";
        var keyState = Ui.Txt(c.NeedsKey == false ? "✓ Este servidor ya tiene una clave de NVIDIA." : c.NeedsKey == true ? "Este servidor aún no tiene clave de NVIDIA." : "", 13.5, c.NeedsKey == false ? Ui.Green : Ui.Muted);

        // ── Claves de API de proveedores de modelos ──
        var claves = new StackPanel { Spacing = 8 };
        claves.Children.Add(Note("Cargando proveedores…"));
        async Task CargarClaves()
        {
            try
            {
                await _c.LoadProveedoresAsync();
                claves.Children.Clear();
                if (_c.Proveedores.Count == 0)
                {
                    claves.Children.Add(Note("No hay proveedores de modelos configurados."));
                }
                else
                {
                    foreach (var p in _c.Proveedores)
                    {
                        var pp = p;
                        var rowClave = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
                        rowClave.Children.Add(Ui.VStack(0,
                            Ui.Txt(p.Nombre, 14.5, Ui.Text, FontWeight.SemiBold, false),
                            Ui.Txt(p.BaseUrl, 11.5, Ui.Muted, wrap: false)));
                        var keyInput = Ui.Input(p.TieneKey ? "••••••••" : "", password: true);
                        var btnGuardarClave = Ui.Btn("Guardar", async () =>
                        {
                            var k = keyInput.Text ?? "";
                            if (k == "••••••••") k = ""; // no cambiar si no se modificó
                            await _c.ActualizarProveedorAsync(pp.Id, pp.Nombre, pp.BaseUrl, pp.Descripcion, k, pp.Activado, pp.Confianza);
                            keyInput.Text = k.Length > 0 ? "••••••••" : "";
                            msg.Text = "Clave de «" + pp.Nombre + "» guardada.";
                        }, "primary");
                        var btnQuitar = Ui.Btn("Quitar clave", async () =>
                        {
                            await _c.ActualizarProveedorAsync(pp.Id, pp.Nombre, pp.BaseUrl, pp.Descripcion, null, pp.Activado, pp.Confianza);
                            keyInput.Text = "";
                            msg.Text = "Clave de «" + pp.Nombre + "» eliminada.";
                        }, "text");
                        rowClave.Children.Add(keyInput); Grid.SetColumn(keyInput, 1);
                        rowClave.Children.Add(btnGuardarClave); Grid.SetColumn(btnGuardarClave, 2);
                        claves.Children.Add(Ui.Card(rowClave, Ui.SurfaceHigh, 10, new Thickness(14, 8)));
                    }
                }
            }
            catch (Exception e) { claves.Children.Clear(); claves.Children.Add(Note("No se pudieron cargar los proveedores: " + e.Message)); }
        }
        _ = CargarClaves();

        var servers = new StackPanel { Spacing = 8 };
        foreach (var s in c.Servers)
        {
            var srv = s;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
            row.Children.Add(Ui.VStack(0, Ui.Txt(s.Name, 14.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(s.Url, 11.5, Ui.Muted, wrap: false)));
            var go = Ui.Btn("Conectar", () => _ = c.PickServerAsync(srv)); Grid.SetColumn(go, 1); go.Margin = new Thickness(6, 0); row.Children.Add(go);
            var qr = Ui.Btn("QR", () => Overlays.ShowQr(srv)); Grid.SetColumn(qr, 2); qr.Margin = new Thickness(0, 0, 6, 0); row.Children.Add(qr);
            var del = Ui.Btn("Olvidar", () => Overlays.Confirm("¿Olvidar este servidor?", $"«{srv.Name}» se quita de la lista y se borran de este equipo su contraseña y la copia de sus conversaciones. El servidor en sí no se toca.", "Olvidar", () => c.ForgetServer(srv)), "danger");
            Grid.SetColumn(del, 3); row.Children.Add(del);
            servers.Children.Add(Ui.Card(row, Ui.Surface, 14, new Thickness(14, 10)));
        }
        if (c.Servers.Count == 0) servers.Children.Add(Note("No hay servidores guardados."));

        return Ui.VStack(14,
            Section("Mi clave de NVIDIA", Note("Se guarda en el servidor al que estás conectado («" + (c.ServerName.Length > 0 ? c.ServerName : c.ServerUrl) + "»). Si Render lo reinicia y la pierde, la app se la devuelve sola."),
                keyState, key,
                Ui.HStack(8, Ui.Btn("Guardar clave", () => { var k = key.Text ?? ""; key.Text = ""; _ = c.SaveNvidiaKeyAsync(k); }, "primary"), Ui.Btn("Conseguir una clave", () => Shell.Open("https://build.nvidia.com/settings/api-keys"))),
                msg),
            Section("Claves de proveedores de modelos", Note("Aquí configuras la clave de API de cada proveedor (OpenAI, Anthropic, Ollama, Kaggle, etc.). La clave se guarda en este equipo y se envía al servidor cuando Wichi necesita usar ese proveedor."), claves),
            Section("Servidores guardados", servers,
                Ui.HStack(8, Ui.Btn("Añadir o conectar otro servidor…", () => c.Screen = AppScreen.Connect), Ui.Btn("Crear mi servidor en Render…", () => { c.SetupKind = "cowork"; c.Screen = AppScreen.Setup; }))));
    }

    // ───────── Acerca de ─────────
    private Control PAcerca() => Ui.VStack(14,
        Section("Wichi", Note("Versión " + Updater.CurrentText + "\nTu asistente de IA en el PC, el celular y VS Code."),
            Ui.HStack(8, Ui.Btn("Ver en GitHub", () => Shell.Open("https://github.com/" + Updater.Repo)), Ui.Btn("Notas de las versiones", () => Shell.Open("https://github.com/" + Updater.Repo + "/releases")))),
        Section("Tus datos", Note(AppPaths.Root), Ui.Btn("Abrir la carpeta", () => Shell.Open(AppPaths.Root))),
        Section("Licencias", Note("Los iconos de Ajustes son de Material Design (Apache 2.0). Wichi usa .NET (MIT) y Avalonia (MIT).")));

    // ───────── Actualizaciones (la misma caja de siempre) ─────────
    private static Control UpdateBox()
    {
        var state = Ui.Txt("Versión instalada: " + Updater.CurrentText, 13.5, Ui.Muted);
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, IsVisible = false, Foreground = Ui.Primary };
        // En Windows y en macOS (si la .app está en una carpeta con permiso de escritura) la app se descarga y se instala sola; si no, abre la página de la Release.
        var act = Ui.Btn(Updater.CanSelfUpdate ? "Actualizar" : "Abrir la descarga", () => { }, "primary"); act.IsVisible = false;
        var check = Ui.Btn("Buscar actualización", () => { }, "tonal");
        UpdateInfo? found = null;
        async Task Check()
        {
            check.IsEnabled = false; state.Text = "Buscando…"; act.IsVisible = false;
            try
            {
                found = await Updater.CheckAsync();
                if (found == null) state.Text = "Ya tienes la última versión (" + Updater.CurrentText + ").";
                else { state.Text = $"Hay una versión nueva: {found.Version} (tienes {Updater.CurrentText})."; act.IsVisible = true; }
            }
            catch (Exception e) { state.Text = "No se pudo buscar: " + (e is HttpRequestException ? "no hay una versión publicada o no hay internet." : e.Message); }
            check.IsEnabled = true;
        }
        async Task Apply()
        {
            if (found == null) return;
            if (!Updater.CanSelfUpdate)
            {
                Shell.Open(found.Page.Length > 0 ? found.Page : "https://github.com/" + Updater.Repo + "/releases");
                state.Text = "Se abrió la página de la versión " + found.Version + ": descarga " + Updater.AssetName + " y reemplaza la app." + (OperatingSystem.IsMacOS() && Updater.MacBlocker() is { } why ? " (No se puede actualizar sola: " + why + ")" : "");
                return;
            }
            act.IsEnabled = check.IsEnabled = false; bar.IsVisible = true; state.Text = "Descargando " + found.Version + "…";
            try
            {
                var script = await Updater.DownloadAsync(found, new Progress<double>(p => bar.Value = p));
                state.Text = "Listo: Wichi se cierra y vuelve a abrirse con la versión nueva…";
                Updater.Launch(script);
                await Task.Delay(800);
                Environment.Exit(0);
            }
            catch (Exception e) { state.Text = "No se pudo actualizar: " + e.Message; bar.IsVisible = false; act.IsEnabled = check.IsEnabled = true; }
        }
        check.Click += (_, _) => _ = Check();
        act.Click += (_, _) => _ = Apply();

        // Historial de versiones: TODAS las notas publicadas (sin el tope de 10 del aviso al abrir), de la más nueva a la más vieja.
        var histState = Ui.Txt("Cargando el historial de versiones…", 13, Ui.Muted);
        var histList = Ui.VStack(16);
        async Task LoadHistory()
        {
            try
            {
                var todas = await Updater.GetAllReleasesCachedAsync();
                histList.Children.Clear();
                foreach (var r in todas) histList.Children.Add(HistoryItem(r));
                histState.IsVisible = todas.Count > 0 ? false : true;
                if (todas.Count == 0) histState.Text = "Todavía no hay versiones publicadas.";
            }
            catch (Exception e) { histState.Text = "No se pudo cargar el historial: " + (e is HttpRequestException ? "no hay internet." : e.Message); }
        }
        _ = LoadHistory();

        return Ui.VStack(8, state, bar, Ui.HStack(8, check, act),
            new Border { Height = 1, Background = Ui.Border, Margin = new Thickness(0, 10) },
            Ui.Txt("Historial de versiones", 16, Ui.Text, FontWeight.SemiBold),
            histState, histList);
    }

    private static Control HistoryItem(ReleaseNote r)
    {
        var fecha = r.Published == DateTimeOffset.MinValue ? "" : r.Published.ToLocalTime().ToString("yyyy-MM-dd");
        var titulo = Ui.Txt("Versión " + r.Version + (fecha.Length > 0 ? "  ·  " + fecha : ""), 14.5, Ui.Text, FontWeight.SemiBold);
        var md = new MarkdownView { Md = r.Notes.Length > 0 ? r.Notes : "_(sin notas)_" };
        return Ui.VStack(6, titulo, md);
    }
}

