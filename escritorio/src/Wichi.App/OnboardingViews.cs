using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Primer paso: «Hola, crea una cuenta» (nombre, contraseña, repetir contraseña) o «Iniciar sesión» (nombre y contraseña).</summary>
public sealed class AccountView : UserControl
{
    private readonly AppController _c;
    private bool _login;
    private string _name = "";

    public AccountView(AppController c)
    {
        _c = c;
        _login = false;
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.AccountError)) Build(); };
        Build();
    }

    private void Build()
    {
        var err = Ui.Txt(_c.AccountError ?? "", 13, Ui.Error);
        var name = Ui.Input("Nombre"); name.Text = _name;
        var pw = Ui.Input("Contraseña", password: true);
        var pw2 = Ui.Input("Repetir contraseña", password: true);
        void Submit()
        {
            _name = name.Text ?? "";
            if (_login) _c.SignIn(_name, pw.Text ?? "");
            else _c.CreateAccount(_name, pw.Text ?? "", pw2.Text ?? "");
        }
        foreach (var b in new[] { name, pw, pw2 }) b.KeyDown += (_, e) => { if (e.Key == Key.Enter) Submit(); };

        var fields = Ui.VStack(10, name, pw);
        if (!_login) fields.Children.Add(pw2);

        var title = Ui.Txt(_login ? "Hola, inicia sesión" : "Hola, crea una cuenta", 30, Ui.Text, FontWeight.Light);
        var sub = Ui.Txt(_login
            ? "Escribe el nombre y la contraseña de tu cuenta de Wichi."
            : "Tu nombre y tu contraseña serán también el usuario y la contraseña de tu servidor Wichinion. Se guardan solo en este equipo (la contraseña, en el almacén seguro de Windows).", 14.5, Ui.Muted);
        var hint = Ui.Txt(_login ? "" : $"La contraseña debe tener al menos {AccountStore.MinPassword} caracteres (así lo exige Wichinion).", 12.5, Ui.Muted);
        var main = Ui.Btn(_login ? "Iniciar sesión" : "Crear cuenta", Submit, "primary"); main.Padding = new Thickness(26, 11); main.FontSize = 15;
        var other = Ui.Btn(_login ? "No tengo cuenta → Crear una" : "Ya tengo cuenta → Iniciar sesión", () => { _name = name.Text ?? ""; _login = !_login; _c.AccountError = null; Build(); }, "text");

        Content = Ui.Centered(Ui.VStack(16,
            new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi.png"))), Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left },
            title, sub, fields, hint, err, Ui.HStack(10, main, other)), 520);
        name.Focus();
    }
}

/// <summary>Segundo paso: «¿En qué modo comenzarás? Local o Cloud» con dos botones grandes con su icono.</summary>
public sealed class ModeView : UserControl
{
    public ModeView(AppController c)
    {
        var question = new TextBlock { FontSize = 30, FontWeight = FontWeight.Light, TextWrapping = TextWrapping.Wrap, Foreground = Ui.Text };
        question.Inlines!.Add(new Run("¿"));
        question.Inlines.Add(new Run("En qué modo comenzarás") { Foreground = Ui.Primary, FontWeight = FontWeight.SemiBold });
        question.Inlines.Add(new Run("?"));

        Control Big(string icon, string title, string body, string mode)
        {
            var col = Ui.VStack(6, Ui.Icon(icon, 84), Ui.Txt(title, 22, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(body, 13, Ui.Muted));
            ((Image)col.Children[0]).HorizontalAlignment = HorizontalAlignment.Left;
            var b = new Button
            {
                Content = col, Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(20), Padding = new Thickness(22, 18),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Cursor = new Cursor(StandardCursorType.Hand),
            };
            b.Click += (_, _) => c.ChooseMode(mode);
            return b;
        }
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
        var local = Big("ordenador.png", "Local", "En este PC: Wichi prende Wichinion aquí (y, si quieres, un modelo propio con Colibri). Nada sale de tu equipo.", "local");
        var cloud = Big("nube.png", "Cloud", "En la nube: tu propio servidor gratis en Render, disponible aunque tu PC esté apagado.", "cloud");
        Grid.SetColumn(cloud, 2); grid.Children.Add(local); grid.Children.Add(cloud);

        Content = Ui.Centered(Ui.VStack(18,
            new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi.png"))), Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left },
            Ui.Txt(c.Account != null ? $"Hola, {c.Account.Name}" : "Hola", 16, Ui.Muted),
            question, grid,
            Ui.Txt("¿No sabes cuál elegir? Elige Cloud: no necesita instalar nada más en tu PC y te guiamos paso a paso.", 13, Ui.Primary),
            Ui.Txt("Puedes cambiar de modo cuando quieras desde la barra lateral.", 12.5, Ui.Muted)), 820);
    }
}

/// <summary>Tarjeta grande con icono, título y descripción (la usan las pantallas de elección).</summary>
internal static class ChoiceUi
{
    public static Control Big(string icon, string title, string body, Action click, bool smallIcon = false)
    {
        var col = Ui.VStack(6, Ui.Icon(icon, smallIcon ? 64 : 84), Ui.Txt(title, 22, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(body, 13, Ui.Muted));
        ((Image)col.Children[0]).HorizontalAlignment = HorizontalAlignment.Left;
        var b = new Button
        {
            Content = col, Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(20), Padding = new Thickness(22, 18),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        b.Click += (_, _) => click();
        return b;
    }

    public static Control Pair(Control left, Control right)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
        Grid.SetColumn(right, 2); g.Children.Add(left); g.Children.Add(right);
        return g;
    }

    public static Image Logo() => new() { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi.png"))), Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Left };

    public static Control Back(AppController c, AppScreen to) => Ui.Btn("← Volver", () => c.Screen = to, "text");
}

/// <summary>Local → «¿Modo Docker o Sin Docker?» con una breve descripción de cada uno.</summary>
public sealed class LocalChoiceView : UserControl
{
    public LocalChoiceView(AppController c)
    {
        var q = new TextBlock { FontSize = 30, FontWeight = FontWeight.Light, TextWrapping = TextWrapping.Wrap, Foreground = Ui.Text };
        q.Inlines!.Add(new Run("¿"));
        q.Inlines.Add(new Run("Modo Docker o Sin Docker") { Foreground = Ui.Primary, FontWeight = FontWeight.SemiBold });
        q.Inlines.Add(new Run("?"));
        var docker = ChoiceUi.Big("docker.png", "Docker",
            "Es seguro: ejecutará tu agente en un contenedor de Linux, priorizando la seguridad. A cambio usará más RAM y tendrá menos acceso a tu dispositivo, porque lo encierra en una carpeta. Es complejo de instalar.",
            () => c.ChooseLocalKind("docker"));
        var propio = ChoiceUi.Big("ordenador.png", "Sin Docker",
            "Es directo y liviano: Wichinion corre como un programa más de tu PC con Node.js, usa poca RAM y es fácil de instalar. A cambio tiene menos aislamiento: lo que el agente ejecute corre en tu propio equipo (limitado a su carpeta de trabajo).",
            () => c.ChooseLocalKind("propio"));
        Content = Ui.Centered(Ui.VStack(18, ChoiceUi.Logo(), q, ChoiceUi.Pair(docker, propio),
            Ui.Txt("Puedes cambiar de modo cuando quieras en «Mi PC».", 12.5, Ui.Muted), ChoiceUi.Back(c, AppScreen.Mode)), 860);
    }
}

/// <summary>Cloud → hace falta un equipo que sí hospede a Wichinion: Render (con su logo) o un VPS propio.</summary>
public sealed class CloudChoiceView : UserControl
{
    public CloudChoiceView(AppController c)
    {
        var render = ChoiceUi.Big("render.png", "Render", "Gratis y sin tarjeta, listo en unos 5 minutos. Se duerme tras 15 minutos sin uso y tarda cerca de 1 minuto en despertar.", () => c.ChooseCloudHost("render"));
        var vps = ChoiceUi.Big("vps.png", "Configurar VPS propio", "Tu propio servidor Linux: siempre encendido y con más control. Requiere un poco más de configuración; te guío paso a paso.", () => c.ChooseCloudHost("vps"));
        Content = Ui.Centered(Ui.VStack(18, ChoiceUi.Logo(),
            Ui.Txt("Bueno, debido a que no usarás tu dispositivo actual para hostear el modelo o a Wichinion, necesitamos uno que sí.", 22, Ui.Text, FontWeight.Light),
            Ui.Txt("¿Dónde lo hospedamos?", 15, Ui.Muted),
            ChoiceUi.Pair(render, vps), ChoiceUi.Back(c, AppScreen.Mode)), 860);
    }
}

/// <summary>Guía paso a paso para configurar un VPS propio (Ubuntu/Debian): Node, código, servicio y HTTPS. Los comandos se copian; nunca se muestran (llevan tu contraseña).</summary>
public sealed class VpsView : UserControl
{
    public VpsView(AppController c)
    {
        var ip = Ui.Input("IP del VPS (p. ej. 203.0.113.10)");
        var user = Ui.Input("Usuario SSH"); user.Text = "root";
        var domain = Ui.Input("Tu dominio (p. ej. wichi.midominio.com)");
        var err = Ui.Txt("", 13, Ui.Error);
        var addr = Ui.Input("https://wichi.midominio.com");
        domain.TextChanged += (_, _) => { if (VpsGuide.ValidDomain(domain.Text) && string.IsNullOrWhiteSpace(addr.Text)) addr.Text = "https://" + domain.Text!.Trim(); };

        bool Tokens() { if (!VpsGuide.SafeToken(ip.Text) || !VpsGuide.SafeToken(user.Text)) { err.Text = "Escribe la IP del VPS y el usuario SSH (solo letras, números, punto y guion)."; return false; } err.Text = ""; return true; }
        var acc = c.Account;
        Control CopyBtn(string label, Func<string?> make, string kind = "tonal") =>
            Ui.Btn(label, () => { if (make() is { } s) Cb.Set(s); }, kind);

        var s1 = WelcomeKeyView.Step(1, "Consigue un VPS", "Cualquier proveedor sirve: pide un servidor con Ubuntu 22.04 o 24.04, al menos 1 GB de RAM y acceso SSH (root o un usuario con sudo). Anota su IP. Aquí abajo escribe la IP y el usuario para que los comandos salgan completos.",
            Ui.VStack(8, ip, user, err));
        var s2 = WelcomeKeyView.Step(2, "Entra al VPS e instala Node.js", "Abre PowerShell en tu PC, pega «Conectar» (te pedirá la contraseña del VPS) y, ya dentro, pega «Instalar Node.js».",
            Ui.HStack(8, CopyBtn("Copiar «Conectar»", () => Tokens() ? VpsGuide.SshCommand(user.Text, ip.Text) : null), CopyBtn("Copiar «Instalar Node.js»", () => VpsGuide.NodeInstall())));
        var motor = c.Own.MotorDir;
        var s3 = WelcomeKeyView.Step(3, "Copia Wichinion al VPS", motor != null ? $"Sal del VPS (escribe exit) y, desde PowerShell en tu PC, pega este comando: copia solo el código de Wichinion de {motor} (nunca tus datos ni claves)." : "Sal del VPS (escribe exit) y, desde PowerShell en tu PC, copia la carpeta «src» y «package.json» de Wichinion al VPS con este comando (ajusta la ruta si tu carpeta de Wichinion no es D:\\Wichi\\motor).",
            CopyBtn("Copiar comando de copia", () => Tokens() ? VpsGuide.ScpCommand(motor, user.Text, ip.Text) : null));
        var s4 = WelcomeKeyView.Step(4, "Instala Wichinion como servicio", acc != null
                ? $"Vuelve a entrar al VPS con «Conectar» y pega este script: instala Wichinion con tu usuario «{acc.Name}» y la contraseña de tu cuenta (va dentro del script, por eso no se muestra). Queda encendido siempre y solo escucha dentro del VPS."
                : "Primero inicia sesión en Wichi (el script usa tu nombre y contraseña).",
            CopyBtn("Copiar script de instalación", () => acc == null ? null : VpsGuide.InstallScript(acc.Name, acc.Password), "primary"));
        var s5 = WelcomeKeyView.Step(5, "Pon HTTPS (candado) con tu dominio", "Necesitas un dominio (o subdominio) que apunte a la IP del VPS; sin HTTPS tu contraseña viajaría sin cifrar. Escribe el dominio y pega el script: instala Caddy, saca el certificado gratis y abre los puertos 80 y 443.",
            Ui.VStack(8, domain, CopyBtn("Copiar script de HTTPS", () => { if (!VpsGuide.ValidDomain(domain.Text)) { err.Text = "Escribe un dominio válido, como wichi.midominio.com."; return null; } err.Text = ""; return VpsGuide.CaddyScript(domain.Text); })));
        var s6 = WelcomeKeyView.Step(6, "Conecta Wichi", "Escribe (o confirma) la dirección de tu servidor. Después de conectar, pega tu clave de NVIDIA en Ajustes para que el agente pueda responder.",
            Ui.VStack(8, addr, Ui.Btn("Conectar", () =>
            {
                var u = (addr.Text ?? "").Trim();
                if (!u.StartsWith("https://") || u.Length < 12) { err.Text = "La dirección debe empezar por https://"; return; }
                if (acc == null) { err.Text = "Inicia sesión primero."; return; }
                err.Text = ""; _ = c.FinishSetupAsync("cowork", u, acc.Password, "Mi VPS", acc.Name);
            }, "primary")));

        Content = Ui.Centered(Ui.VStack(14, Ui.Icon("vps.png", 64), Ui.Txt("Configurar VPS propio", 28, Ui.Text, FontWeight.Light),
            Ui.Txt("Una guía de 6 pasos. Es la opción con más control: tu servidor, siempre encendido. Todos los comandos se copian con un botón.", 14.5, Ui.Muted),
            s1, s2, s3, s4, s5, s6, ChoiceUi.Back(c, AppScreen.CloudChoice)), 760);
    }
}
