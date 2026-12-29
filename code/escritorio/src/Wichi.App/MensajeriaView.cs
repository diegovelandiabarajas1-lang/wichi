using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>Pantalla de administración de integraciones de mensajería (Slack, Discord) para la app de escritorio.</summary>
public sealed class MensajeriaView : UserControl
{
    private readonly AppController _c;
    private readonly IMensajeriaService _m;

    // Campos para botones que se capturan en lambdas async
    private Button? _btnGuardarSlack;
    private Button? _btnGuardarDiscord;
    private Button? _btnToggleLeerSlack;
    private Button? _btnToggleLeerDiscord;

    public MensajeriaView(AppController c)
    {
        _c = c;
        _m = c.Mensajeria;

        var title = Ui.Txt("Mensajería", 22, Ui.Text, FontWeight.SemiBold, false);
        var sub = Ui.Txt("Conecta Wichi con Slack y Discord para enviar mensajes y leer conversaciones desde la app de escritorio.",
            13.5, Ui.Muted, wrap: true);

        var aviso = new Border
        {
            Background = Ui.SurfaceHigh,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Child = Ui.VStack(10,
                Ui.HStack(8,
                    Ui.Txt("⚠", 20, Ui.Accent, FontWeight.Bold, false),
                    Ui.Txt("Autorización explícita", 16, Ui.Text, FontWeight.SemiBold, false)),
                Ui.Txt("Wichi nunca envía ni lee mensajes en Slack o Discord sin que tú lo autorices. Cada acción requiere tu confirmación explícita. En Modo Auto no se guarda la autorización permanente: expira al terminar la conversación o a los 25 minutos.",
                    13, Ui.Muted, wrap: true))
        };

        var tarjetaSlack = TarjetaPlataforma("slack", "Slack", "integraciones.png",
            "Envía mensajes a canales o mensajes directos de Slack desde Wichi. Necesitas un token de bot (xoxb-…).",
            _m.EstadoSlack, _m.ConfigSlack,
            () => AbrirConfigSlack(),
            async () => await ProbarSlackAsync(),
            async () => await EnviarSlackAsync(),
            async () => await LeerSlackAsync(),
            async () => await QuitarSlackAsync());

        var tarjetaDiscord = TarjetaPlataforma("discord", "Discord", "integraciones.png",
            "Envía mensajes a servidores y canales de Discord desde Wichi. Necesitas un token de bot.",
            _m.EstadoDiscord, _m.ConfigDiscord,
            () => AbrirConfigDialog(),
            async () => await ProbarDiscordAsync(),
            async () => await EnviarDiscordAsync(),
            async () => await LeerDiscordAsync(),
            async () => await QuitarDiscordAsync());

        var comoObtener = Ui.Card(Ui.VStack(10,
            Ui.Txt("Cómo obtener los tokens", 14, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Slack:", 12.5, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("1. Ve a api.slack.com/apps y crea una app (From scratch).", 12, Ui.Muted, wrap: true),
            Ui.Txt("2. En OAuth & Permissions añade los scopes: chat:write, channels:read, groups:read, im:read, im:write.", 12, Ui.Muted, wrap: true),
            Ui.Txt("3. Instala la app en tu workspace y copia el Bot User OAuth Token (xoxb-…).", 12, Ui.Muted, wrap: true),
            Ui.Txt("Discord:", 12.5, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("1. Ve a discord.com/developers/applications y crea una aplicación.", 12, Ui.Muted, wrap: true),
            Ui.Txt("2. En la sección Bot, agrega un bot y copia su Token.", 12, Ui.Muted, wrap: true),
            Ui.Txt("3. Invita al bot a tu servidor con permisos: Enviar mensajes, Leer historial de mensajes, Ver canales.", 12, Ui.Muted, wrap: true)), Ui.SurfaceHigh, 12);

        var contenido = new StackPanel { Spacing = 16 };
        contenido.Children.Add(title);
        contenido.Children.Add(sub);
        contenido.Children.Add(aviso);
        contenido.Children.Add(tarjetaSlack);
        contenido.Children.Add(tarjetaDiscord);
        contenido.Children.Add(comoObtener);

        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = contenido
        };
        Content = scroll;
    }

    // ───────── Tarjeta de plataforma ─────────
    private Border TarjetaPlataforma(string id, string nombre, string icono, string desc,
        MensajeriaEstado estado, MensajeriaConfig cfg,
        Action configurar,
        Func<Task> probar,
        Func<Task> enviar,
        Func<Task> leer,
        Func<Task> quitar)
    {
        var estadoTexto = estado switch
        {
            MensajeriaEstado.NoConfigurada => "Sin configurar",
            MensajeriaEstado.Configurada => "Configurada",
            MensajeriaEstado.Conectada => "Conectada",
            MensajeriaEstado.Error => "Error de conexión",
            _ => "Desconocida",
        };
        var estadoColor = estado switch
        {
            MensajeriaEstado.NoConfigurada => Ui.Muted,
            MensajeriaEstado.Configurada => Ui.Accent,
            MensajeriaEstado.Conectada => Ui.Green,
            MensajeriaEstado.Error => Ui.Error,
            _ => Ui.Text,
        };

        var chip = new Border
        {
            Background = estadoColor,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 2),
            Child = Ui.Txt(estadoTexto, 10.5, Brushes.White, FontWeight.SemiBold, false),
        };

        var tokenInput = Ui.Input("Token (" + (id == "slack" ? "xoxb-…" : "Bot …") + ")", password: true);
        var canalInput = Ui.Input("Canal o usuario");
        if (cfg.Canal.Length > 0) canalInput.Text = cfg.Canal;
        else canalInput.Watermark = id == "slack" ? "#general" : "nombre-del-canal";

        var msg = Ui.Txt("", 12, Ui.Accent, wrap: true);

        // Botón guardar: se crea sin capturar a sí mismo; el Click se asigna después
        Button btnGuardar = new Button
        {
            Content = "Guardar token",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.Primary,
            Foreground = Ui.OnPrimary,
            FontWeight = FontWeight.SemiBold,
        };
        btnGuardar.Click += async (_, _) =>
        {
            var t = tokenInput.Text?.Trim() ?? "";
            var ch = canalInput.Text?.Trim() ?? "";
            if (t.Length == 0) { msg.Text = "Escribe el token."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                if (id == "slack") await _m.GuardarSlackAsync(t, ch);
                else await _m.GuardarDiscordAsync(t, ch);
                msg.Text = "✓ Token guardado cifrado en el almacén del sistema.";
                btnGuardar.IsEnabled = true;
                tokenInput.Text = "••••••••";
                canalInput.Text = ch;
            }
            catch (Exception e) { msg.Text = "No se pudo guardar: " + e.Message; btnGuardar.IsEnabled = true; }
        };

        // Guardar referencia si es Slack o Discord para acceder desde fuera (no se usa pero se guarda)
        if (id == "slack") _btnGuardarSlack = btnGuardar;
        if (id == "discord") _btnGuardarDiscord = btnGuardar;

        Button btnProbar = new Button
        {
            Content = "Probar conexión",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.SurfaceTop,
            Foreground = Ui.Text,
        };
        btnProbar.Click += async (_, _) => await probar();

        Button btnEnviar = new Button
        {
            Content = "Enviar mensaje de prueba",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.SurfaceTop,
            Foreground = Ui.Text,
        };
        btnEnviar.Click += async (_, _) =>
        {
            var texto = await PedirTexto("Enviar mensaje a " + nombre, "Escribe el mensaje que quieres enviar:");
            if (texto == null) return;
            await enviar();
        };

        Button btnLeer = new Button
        {
            Content = "Leer mensajes recientes",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.SurfaceTop,
            Foreground = Ui.Text,
        };
        btnLeer.Click += async (_, _) => await leer();

        Button btnQuitar = new Button
        {
            Content = "Quitar integración",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.ErrorBg,
            Foreground = Ui.Error,
        };
        btnQuitar.IsVisible = estado != MensajeriaEstado.NoConfigurada;
        btnQuitar.Click += async (_, _) => await quitar();

        var filaAcciones = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        filaAcciones.Children.Add(btnGuardar);
        filaAcciones.Children.Add(btnProbar);
        filaAcciones.Children.Add(btnEnviar);
        filaAcciones.Children.Add(btnLeer);
        if (btnQuitar.IsVisible) filaAcciones.Children.Add(btnQuitar);

        var areaLeidos = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Ui.Muted, IsVisible = false, MaxHeight = 200 };

        Button toggleLeer = new Button
        {
            Content = "Ver área de lectura",
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(16, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontSize = 13.5,
            Background = Ui.Transparent,
            Foreground = Ui.Accent,
        };
        toggleLeer.Click += (_, _) =>
        {
            areaLeidos.IsVisible = !areaLeidos.IsVisible;
            toggleLeer.Content = areaLeidos.IsVisible ? "Ocultar área de lectura" : "Ver área de lectura";
        };
        if (id == "slack") _btnToggleLeerSlack = toggleLeer;
        if (id == "discord") _btnToggleLeerDiscord = toggleLeer;

        var interno = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("32,*,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto"),
            Margin = new Thickness(0, 0, 0, 6),
        };

        var rowIcon = new Border { Child = Icons.Make(icono, 20, Ui.Muted), Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetRow(rowIcon, 0); Grid.SetColumn(rowIcon, 0); interno.Children.Add(rowIcon);

        var info = Ui.VStack(4,
            Ui.Txt(nombre, 14.5, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt(desc, 12, Ui.Muted, wrap: true));
        Grid.SetRow(info, 0); Grid.SetColumn(info, 1); Grid.SetColumnSpan(info, 2); interno.Children.Add(info);

        Grid.SetRow(chip, 0); Grid.SetColumn(chip, 3); interno.Children.Add(chip);

        var rowEstado = Ui.HStack(8,
            Ui.Txt("Estado:", 11, Ui.Muted, wrap: false),
            Ui.Txt(estadoTexto, 11, estadoColor, FontWeight.SemiBold, false));
        Grid.SetRow(rowEstado, 1); Grid.SetColumn(rowEstado, 0); Grid.SetColumnSpan(rowEstado, 4); interno.Children.Add(rowEstado);

        var rowCredenciales = Ui.VStack(8,
            Ui.Txt("Token", 11, Ui.Muted, wrap: false), tokenInput,
            Ui.Txt("Canal / usuario", 11, Ui.Muted, wrap: false), canalInput,
            filaAcciones);
        Grid.SetRow(rowCredenciales, 2); Grid.SetColumn(rowCredenciales, 0); Grid.SetColumnSpan(rowCredenciales, 4); interno.Children.Add(rowCredenciales);

        Grid.SetRow(msg, 3); Grid.SetColumn(msg, 0); Grid.SetColumnSpan(msg, 4); interno.Children.Add(msg);

        var rowLeer = Ui.HStack(8, toggleLeer, areaLeidos);
        Grid.SetRow(rowLeer, 4); Grid.SetColumn(rowLeer, 0); Grid.SetColumnSpan(rowLeer, 4); interno.Children.Add(rowLeer);

        return Ui.Card(interno, Ui.Surface, 14, new Thickness(16, 12));
    }

    // ───────── Acciones Slack ─────────
    private async Task ProbarSlackAsync()
    {
        var r = await _m.ProbarSlackAsync();
        if (r.Ok)
            Overlays.Info("Éxito - Slack", r.Mensaje, "Cerrar");
        else
            Overlays.Info("Error - Slack", r.Mensaje, "Cerrar");
    }

    private async Task EnviarSlackAsync()
    {
        var texto = await PedirTexto("Enviar mensaje a Slack", "Escribe el mensaje que quieres enviar:");
        if (texto == null) return;
        var r = await _m.EnviarSlackAsync(texto);
        if (r.Ok)
            Overlays.Info("Éxito - Slack", r.Mensaje, "Cerrar");
        else
            Overlays.Info("Error - Slack", r.Mensaje, "Cerrar");
    }

    private async Task LeerSlackAsync()
    {
        var (ok, mensajes, error) = await _m.LeerSlackAsync(_m.ConfigSlack.Canal, 10);
        if (ok)
            Overlays.Info("Mensajes de Slack", mensajes.Length > 4000 ? mensajes.Substring(0, 4000) + "\n…" : mensajes, "Cerrar");
        else
            Overlays.Info("Error - Slack", error, "Cerrar");
    }

    private async Task QuitarSlackAsync()
    {
        var ok = await PreguntarConfirmacion("¿Quitar Slack?",
            "Se quitará el token de Slack de este equipo y ya no se podrá enviar ni leer mensajes hasta que lo configures de nuevo.");
        if (ok) await _m.QuitarSlackAsync();
    }

    // ───────── Acciones Discord ─────────
    private async Task ProbarDiscordAsync()
    {
        var r = await _m.ProbarDiscordAsync();
        if (r.Ok)
            Overlays.Info("Éxito - Discord", r.Mensaje, "Cerrar");
        else
            Overlays.Info("Error - Discord", r.Mensaje, "Cerrar");
    }

    private async Task EnviarDiscordAsync()
    {
        var texto = await PedirTexto("Enviar mensaje a Discord", "Escribe el mensaje que quieres enviar:");
        if (texto == null) return;
        var r = await _m.EnviarDiscordAsync(texto);
        if (r.Ok)
            Overlays.Info("Éxito - Discord", r.Mensaje, "Cerrar");
        else
            Overlays.Info("Error - Discord", r.Mensaje, "Cerrar");
    }

    private async Task LeerDiscordAsync()
    {
        var (ok, mensajes, error) = await _m.LeerDiscordAsync(_m.ConfigDiscord.Canal, 10);
        if (ok)
            Overlays.Info("Mensajes de Discord", mensajes.Length > 4000 ? mensajes.Substring(0, 4000) + "\n…" : mensajes, "Cerrar");
        else
            Overlays.Info("Error - Discord", error, "Cerrar");
    }

    private async Task QuitarDiscordAsync()
    {
        var ok = await PreguntarConfirmacion("¿Quitar Discord?",
            "Se quitará el token de Discord de este equipo y ya no se podrá enviar ni leer mensajes hasta que lo configures de nuevo.");
        if (ok) await _m.QuitarDiscordAsync();
    }

    // ───────── Diálogos ─────────
    private async Task<string?> PedirTexto(string titulo, string pregunta)
    {
        Grid? layer = null;
        var result = new TaskCompletionSource<string?>();
        var input = Ui.Input(""); input.Watermark = pregunta;
        Action accept = () =>
        {
            var v = (input.Text ?? "").Trim();
            Overlays.Close(layer!);
            result.TrySetResult(v.Length > 0 ? v : null);
        };
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter) accept();
            if (e.Key == Avalonia.Input.Key.Escape) { Overlays.Close(layer!); result.TrySetResult(null); }
        };
        // Declarar dlgLayer ANTES de usarla en el lambda
        Grid? dlgLayer = null;
        var dlg = Ui.VStack(14,
            Ui.Txt(titulo, 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt(pregunta, 13, Ui.Muted, wrap: true),
            input,
            Overlays.Buttons(Ui.Btn("Cancelar", () => { Overlays.Close(dlgLayer!); result.TrySetResult(null); }, "text"),
                Ui.Btn("Aceptar", accept, "primary")));
        dlgLayer = Overlays.Show(dlg, 460);
        input.Focus(); input.SelectAll();
        return await result.Task;
    }

    private async Task<bool> PreguntarConfirmacion(string titulo, string cuerpo)
    {
        Grid? dlgLayer = null;
        var tcs = new TaskCompletionSource<bool>();
        dlgLayer = Overlays.Show(Ui.VStack(14,
            Ui.Txt(titulo, 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt(cuerpo, 13, Ui.Muted, wrap: true),
            Overlays.Buttons(
                Ui.Btn("Cancelar", () => { Overlays.Close(dlgLayer!); tcs.TrySetResult(false); }, "text"),
                Ui.Btn("Quitar", () => { Overlays.Close(dlgLayer!); tcs.TrySetResult(true); }, "danger"))), 440);
        return await tcs.Task;
    }

    private async Task AbrirConfigSlack()
    {
        var token = Ui.Input("Token de bot de Slack (xoxb-…)", password: true);
        var canal = Ui.Input("Canal o usuario (ej. #general o @usuario)");
        var msg = Ui.Txt("", 12.5, Ui.Accent, wrap: true);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar y probar", async () =>
        {
            var t = token.Text?.Trim() ?? "";
            var ch = canal.Text?.Trim() ?? "";
            if (t.Length == 0) { msg.Text = "Escribe el token."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await _m.GuardarSlackAsync(t, ch);
                msg.Text = "✓ Guardado. Probando conexión…";
                var r = await _m.ProbarSlackAsync();
                msg.Text = (r.Ok ? "✓ " : "⚠ ") + r.Mensaje;
                msg.Foreground = r.Ok ? Ui.Green : Ui.Error;
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "Error: " + e.Message; msg.Foreground = Ui.Error; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Crear bot en Slack", () => Shell.Open("https://api.slack.com/apps"), "text");
        Grid? dlgLayer = null;
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Slack", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Slack te permite enviar mensajes a canales o mensajes directos desde Wichi. Crea un bot en api.slack.com/apps, instálalo en tu workspace y copia el token (xoxb-…).", 13, Ui.Muted, wrap: true),
            Ui.Txt("Token del bot", 11, Ui.Muted), token,
            Ui.Txt("Canal o usuario", 11, Ui.Muted), canal,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Overlays.Buttons(Ui.Btn("Cerrar", () => Overlays.Close(dlgLayer!), "primary")));
        dlgLayer = Overlays.Show(dlg, 520);
    }

    private async Task AbrirConfigDialog()
    {
        var token = Ui.Input("Token de bot de Discord", password: true);
        var canal = Ui.Input("Canal o ID (ej. #general o 123456789012345678)");
        var msg = Ui.Txt("", 12.5, Ui.Accent, wrap: true);
        Button btnGuardar = null!;
        btnGuardar = Ui.Btn("Guardar y probar", async () =>
        {
            var t = token.Text?.Trim() ?? "";
            var ch = canal.Text?.Trim() ?? "";
            if (t.Length == 0) { msg.Text = "Escribe el token."; return; }
            btnGuardar.IsEnabled = false; msg.Text = "Guardando…";
            try
            {
                await _m.GuardarDiscordAsync(t, ch);
                msg.Text = "✓ Guardado. Probando conexión…";
                var r = await _m.ProbarDiscordAsync();
                msg.Text = (r.Ok ? "✓ " : "⚠ ") + r.Mensaje;
                msg.Foreground = r.Ok ? Ui.Green : Ui.Error;
                btnGuardar.IsEnabled = true;
            }
            catch (Exception e) { msg.Text = "Error: " + e.Message; msg.Foreground = Ui.Error; btnGuardar.IsEnabled = true; }
        }, "primary");
        var btnInfo = Ui.Btn("Crear bot en Discord", () => Shell.Open("https://discord.com/developers/applications"), "text");
        Grid? dlgLayer = null;
        var dlg = Ui.VStack(12,
            Ui.Txt("Conectar Discord", 18, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt("Discord te permite enviar mensajes a servidores y canales desde Wichi. Crea un bot en discord.com/developers/applications, invítalo a tu servidor y copia el token.", 13, Ui.Muted, wrap: true),
            Ui.Txt("Token del bot", 11, Ui.Muted), token,
            Ui.Txt("Canal o ID", 11, Ui.Muted), canal,
            Ui.HStack(8, btnGuardar, btnInfo),
            msg,
            Overlays.Buttons(Ui.Btn("Cerrar", () => Overlays.Close(dlgLayer!), "primary")));
        dlgLayer = Overlays.Show(dlg, 520);
    }
}
