using System.ComponentModel;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Inicio: saludo, cuadro de mensaje con selector Cowork/Local, sugerencias y las últimas conversaciones.</summary>
public sealed class HomeView : UserControl
{
    public HomeView(AppController c)
    {
        var kind = c.Servers.Any(s => s.Kind == c.ServerKind) ? c.ServerKind : "cowork";
        var modes = new ComboBox
        {
            ItemsSource = new[] { "Cowork", "Local" }, SelectedIndex = kind == "cowork" ? 0 : 1, CornerRadius = new CornerRadius(18),
            Background = Ui.SurfaceTop, BorderThickness = new Thickness(0), Padding = new Thickness(12, 6), FontSize = 13,
        };
        ToolTip.SetTip(modes, "Dónde trabaja el agente: Cowork (servidor en la nube) o Local (tu PC)");
        var composer = new Composer(c, t => c.StartWithAsync(modes.SelectedIndex == 0 ? "cowork" : "local", t), "Pregúntale a Wichi…", modes);
        var chips = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var s in new[] { "Resume un archivo", "Depura un error", "Compara dos opciones", "Planifica mi proyecto", "Explícame este código" })
        {
            var b = Ui.Btn(s, () => { composer.Box.Text = s + ": "; composer.Box.Focus(); composer.Box.CaretIndex = composer.Box.Text.Length; });
            b.Margin = new Thickness(0, 0, 8, 8);
            chips.Children.Add(b);
        }
        var recents = new StackPanel { Spacing = 2 };
        void Fill()
        {
            recents.Children.Clear();
            var top = c.Sessions.Where(s => !s.Archived).Take(4).ToList();
            if (top.Count == 0) return;
            recents.Children.Add(Ui.Txt("Recientes", 13, Ui.Muted));
            foreach (var s in top)
            {
                var sess = s;
                var b = new Button { Content = s.Title, Background = Ui.Transparent, Foreground = Ui.Text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 9), FontSize = 14.5 };
                b.Click += (_, _) => _ = c.OpenSessionAsync(sess);
                b.ContextMenu = Sidebar.SessionMenu(sess);
                recents.Children.Add(b);
            }
            recents.Children.Add(Ui.Btn("Ver todo el historial →", () => c.OpenHistory(), "text"));
        }
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Sessions)) Fill(); };
        Fill();
        var col = Ui.VStack(18, Ui.LogoW(40), Ui.Txt("¿En qué trabajamos hoy?", 32, Ui.Text, FontWeight.Light), composer, chips, recents);
        col.VerticalAlignment = VerticalAlignment.Center;
        Content = new ScrollViewer { Content = new Border { MaxWidth = 780, Padding = new Thickness(28, 60, 28, 28), Child = col, HorizontalAlignment = HorizontalAlignment.Center } };
    }
}

/// <summary>Paso 2 de 2 (primera vez): poner la clave de NVIDIA en el servidor.</summary>
public sealed class WelcomeKeyView : UserControl
{
    public WelcomeKeyView(AppController c)
    {
        var key = Ui.Input("nvapi-…", password: true);
        var msg = Ui.Txt("", 13, Ui.Accent);
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.KeyMsg)) msg.Text = c.KeyMsg ?? ""; };
        var save = Ui.Btn("Guardar clave", () => { var k = key.Text ?? ""; key.Text = ""; _ = c.SaveNvidiaKeyAsync(k); }, "primary");
        Content = Ui.Centered(Ui.VStack(14,
            Ui.LogoW(40),
            Ui.Txt("Paso 2 de 2", 13, Ui.Muted),
            Ui.Txt("Pon tu clave de NVIDIA", 28, Ui.Text, FontWeight.Light),
            Ui.Txt("Es lo que le da cerebro al agente. Es gratis y se guarda solo en tu servidor (en este equipo queda en el almacén seguro del sistema, nunca en texto plano).", 14.5, Ui.Muted),
            Step(1, "Abre la página de claves de NVIDIA", "Entra con tu cuenta (es gratis) y crea una clave nueva («Generate API Key»).", Ui.Btn("Abrir build.nvidia.com", () => Shell.Open("https://build.nvidia.com/settings/api-keys"))),
            Step(2, "Pégala aquí", "Empieza por «nvapi-». Cópiala y pégala en el cuadro.", Ui.VStack(8, key, save)),
            msg,
            Ui.Btn("Ahora no", () => c.WelcomeDismissed = true, "text")));
    }

    public static Control Step(int n, string title, string body, Control extra)
    {
        var badge = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = Ui.SurfaceTop, VerticalAlignment = VerticalAlignment.Top, Child = Ui.Txt(n.ToString(), 13, Ui.Text, FontWeight.Bold, false) };
        ((TextBlock)badge.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)badge.Child).VerticalAlignment = VerticalAlignment.Center;
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        g.Children.Add(badge);
        var col = Ui.VStack(6, Ui.Txt(title, 16, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 13.5, Ui.Muted), extra);
        col.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(col, 1); g.Children.Add(col);
        return Ui.Card(g, Ui.Surface, 16, new Thickness(16));
    }
}

/// <summary>Historial completo con búsqueda, y renombrar / archivar / eliminar.</summary>
public sealed class HistoryView : UserControl
{
    public HistoryView(AppController c)
    {
        var search = Ui.Input("Buscar en el historial…");
        var list = new StackPanel { Spacing = 2 };
        void Fill()
        {
            list.Children.Clear();
            var q = search.Text ?? "";
            var rows = c.Sessions.Where(s => !s.Archived && (q.Length == 0 || s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Directory.Contains(q, StringComparison.OrdinalIgnoreCase))).ToList();
            if (rows.Count == 0) { list.Children.Add(Ui.Txt(q.Length == 0 ? "Aún no hay conversaciones." : "Nada coincide.", 14, Ui.Muted)); return; }
            foreach (var g in Ui.DayOrder)
            {
                var filas = rows.Where(s => Ui.DayGroup(s.Updated) == g).ToList();
                if (filas.Count == 0) continue;
                var lbl = Ui.Txt(g, 12.5, Ui.Muted); lbl.Margin = new Thickness(4, 14, 0, 4); list.Children.Add(lbl);
                foreach (var s in filas)
                {
                    var sess = s;
                    var open = new Button { Background = Ui.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 9) };
                    open.Content = Ui.VStack(0, Ui.Txt(s.Title, 15, Ui.Text, wrap: false), Ui.Txt(s.Model.Length > 0 ? s.Model + " · " + s.Directory : s.Directory, 11.5, Ui.Muted, wrap: false));
                    open.Click += (_, _) => _ = c.OpenSessionAsync(sess);
                    open.ContextMenu = Sidebar.SessionMenu(sess);
                    var del = Ui.Btn("Eliminar", () => Overlays.Confirm("¿Eliminar la conversación?", $"«{sess.Title}» se borra del servidor y de la copia de este equipo. No se puede deshacer.", "Eliminar", () => _ = c.DeleteSessionAsync(sess.Id)), "text");
                    var arc = Ui.Btn("Archivar", () => _ = c.ArchiveSessionAsync(sess.Id), "text");
                    ToolTip.SetTip(del, "Eliminar"); ToolTip.SetTip(arc, "Archivar");
                    var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
                    row.Children.Add(open); Grid.SetColumn(arc, 1); row.Children.Add(arc); Grid.SetColumn(del, 2); row.Children.Add(del);
                    list.Children.Add(row);
                }
            }
        }
        search.TextChanged += (_, _) => Fill();
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Sessions)) Fill(); };
        Fill();
        Content = Ui.Centered(Ui.VStack(12, Ui.TitleWithIcon("historial.png", "Historial"), search, list), 760);
    }
}

/// <summary>Pantalla de bienvenida / conectar: tres caminos con botones grandes (mi PC, mi Cowork, crear servidor) y, escondido, el formulario avanzado.</summary>
public sealed class ConnectView : UserControl
{
    private static Control Option(string icon, string title, string body, params Control[] extra)
    {
        var col = Ui.VStack(8, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 13.5, Ui.Muted));
        foreach (var e in extra) col.Children.Add(e);
        return Ui.Card(col, Ui.SurfaceHigh, 18, new Thickness(20, 16));
    }

    public ConnectView(AppController c)
    {
        var err = Ui.Txt("", 13, Ui.Error);
        void ShowErr() => err.Text = c.Error ?? "";
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Error)) ShowErr(); };
        ShowErr();

        // Servidores que ya conoce la app: un clic
        var saved = new StackPanel { Spacing = 8 };
        if (c.Servers.Count > 0)
        {
            saved.Children.Add(Ui.Txt("Tus servidores", 13, Ui.Muted));
            foreach (var s in c.Servers)
            {
                var srv = s;
                var b = new Button { Background = Ui.SurfaceHigh, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 12) };
                b.Content = Ui.VStack(0, Ui.Txt(s.Name + "  — pulsa para conectar", 15.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(s.Url, 12, Ui.Muted, wrap: false));
                b.Click += (_, _) => _ = c.PickServerAsync(srv);
                saved.Children.Add(b);
            }
        }

        // Opción 1: mi PC
        var optPc = Option("", "Usar mi PC", "Wichinion, el servidor de este equipo. Wichi puede encenderlo por ti y conectarse solo; no tienes que escribir nada.",
            Ui.Btn("Abrir «Mi PC»", () => c.OpenLocalStack(), "primary"));

        // Opción 2: mi Cowork con enlace
        var link = Ui.Input("Pega aquí tu enlace de conexión (empieza por opencodemovil://)");
        var optCowork = Option("", "Usar mi Cowork (servidor en la nube)", "Un servidor gratuito en Render que sigue disponible aunque tu PC esté apagado. Pega el enlace de conexión que te dio la app móvil (Ajustes → Servidores guardados → QR → Copiar enlace) o quien creó el servidor.",
            link,
            Ui.Btn("Conectar con el enlace", () =>
            {
                if (!c.HandleLink(link.Text ?? "")) c.Error = "Ese enlace no es de Wichi (debe empezar por opencodemovil://conectar).";
                link.Text = "";
            }, "primary"));

        // Opción 3: crear servidor
        var optNew = Option("", "Crear mi propio servidor gratis", "Te guío paso a paso para crear tu servidor en Render (no pide tarjeta, tarda unos 5 minutos).",
            Ui.Btn("Empezar", () => { c.SetupKind = "cowork"; c.Screen = AppScreen.Setup; }));

        // Avanzado: formulario manual (escondido)
        var name = Ui.Input("Nombre (opcional)"); name.Text = c.ServerName;
        var url = Ui.Input("Dirección, p. ej. http://localhost:4097 o https://algo.onrender.com"); url.Text = c.ServerUrl;
        var pw = Ui.Input("Contraseña del servidor", password: true); pw.Text = c.Password;
        var kind = new ComboBox { ItemsSource = new[] { "Cowork (nube)", "Local (mi PC)" }, SelectedIndex = c.ServerKind == "cowork" ? 0 : 1, Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(12) };
        var connect = Ui.Btn("Conectar", () =>
        {
            c.ServerName = name.Text ?? ""; c.ServerUrl = (url.Text ?? "").Trim(); c.Password = (pw.Text ?? "").Trim(); c.ServerKind = kind.SelectedIndex == 0 ? "cowork" : "local";
            _ = c.ConnectAsync();
        }, "primary");
        connect.Bind(IsEnabledProperty, new Avalonia.Data.Binding(nameof(AppController.Connecting)) { Source = c, Converter = Avalonia.Data.Converters.BoolConverters.Not });
        var advanced = new Expander
        {
            Header = "Avanzado: escribir dirección y contraseña a mano", Foreground = Ui.Muted, HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = Ui.VStack(10,
                Ui.Txt("Solo si ya sabes la dirección y la contraseña de un servidor Wichinion.", 13, Ui.Muted), name, url, pw, kind, connect),
        };

        Content = Ui.Centered(Ui.VStack(16,
            new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi.png"))), Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Left },
            Ui.Txt(c.Servers.Count > 0 ? "Conectar" : "Bienvenido a Wichi", 28, Ui.Text, FontWeight.Light),
            Ui.Txt("Wichi necesita un «cerebro» (un servidor Wichinion) al que conectarse. Elige una opción:", 14.5, Ui.Muted),
            saved, optPc, optCowork, optNew, err, advanced), 760);
    }
}

/// <summary>Paso 1 de 2 (primera vez): crear su propio servidor gratuito en Render, guiado y sin tecnicismos.</summary>
public sealed class SetupView : UserControl
{
    private static readonly Regex Addr = new(@"https://[A-Za-z0-9-]+\.onrender\.com");

    public static string GeneratePassword(int n = 20)
    {
        const string abc = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, n).Select(_ => abc[RandomNumberGenerator.GetInt32(abc.Length)]).ToArray());
    }

    public SetupView(AppController c)
    {
        var pass = c.Account?.Password ?? GeneratePassword();   // con cuenta, la contraseña de Wichinion en la nube es la de tu cuenta
        var opened = false;
        var addr = Ui.Input("https://…onrender.com");
        var warn = Ui.Txt("", 13, Ui.Error);

        // Al volver de Render: si se copió la dirección del servidor, la detecta sola.
        if (Cb.Main != null)
            Cb.Main.Activated += async (_, _) =>
            {
                if (opened && string.IsNullOrEmpty(addr.Text) && Addr.Match(await Cb.GetAsync()) is { Success: true } m) addr.Text = m.Value;
            };

        var make = Ui.Btn("Abrir Render", () => { Cb.Set(pass); opened = true; Shell.Open(AppController.RenderTemplate); }, "primary");
        var passBox = new SelectableTextBlock { Text = c.Account != null ? "Es la contraseña de tu cuenta (no se muestra aquí)." : "Tu contraseña: " + pass, FontFamily = Ui.Mono, FontSize = 14, Foreground = Ui.Text };

        Control Ayuda(string titulo, string texto) => Ui.VStack(2, Ui.Txt(titulo, 13.5, Ui.Text, FontWeight.SemiBold), Ui.Txt(texto, 13, Ui.Muted));
        Content = Ui.Centered(Ui.VStack(14,
            Ui.LogoW(40),
            Ui.Txt("Crea tu servidor gratis", 28, Ui.Text, FontWeight.Light),
            Ui.Txt("Un servidor es una computadora en internet que trabaja por ti aunque tu PC esté apagado. Render lo presta gratis y no pide tarjeta. Son 4 pasos y tarda unos 5 minutos.", 14.5, Ui.Muted),
            WelcomeKeyView.Step(1, "Crear tu cuenta en Render", "Haz clic en «Abrir Render». Se abre una página web. Entra con tu cuenta de Google o de GitHub (es lo más rápido) o con tu correo. Ya te copié tu contraseña de Wichi: la vas a necesitar en el paso 2.", make),
            WelcomeKeyView.Step(2, "Poner tu contraseña", "Render te muestra una página con un casillero que pide una contraseña. Haz clic en ese casillero y pega con Ctrl+V. La contraseña que pegas es la de tu cuenta de Wichi, no tienes que inventar otra. ¿No aparece nada pegado? Haz clic en «Copiar otra vez» y vuelve a pegar.",
                Ui.VStack(4, c.Account != null ? new Border() : passBox, Ui.Btn("Copiar otra vez", () => Cb.Set(pass), "text"))),
            WelcomeKeyView.Step(3, "Crear el servidor", "Baja hasta el final de la página y haz clic en el botón grande que dice «Deploy Blueprint». Render empieza a armar tu servidor. Espera unos minutos hasta que veas la palabra «Live» en verde: significa que ya está listo. No cierres la página mientras tanto.", new Border()),
            WelcomeKeyView.Step(4, "Traer la dirección a Wichi", "Arriba, bajo el nombre de tu servidor, hay una dirección que termina en .onrender.com. Haz clic en ella o en el ícono de copiar. Vuelve a Wichi: la dirección se pega sola y solo tienes que pulsar «Conectar».",
                Ui.VStack(8, addr,
                    Ui.HStack(8,
                        Ui.Btn("Pegar", async () => { var m = Addr.Match(await Cb.GetAsync()); if (m.Success) addr.Text = m.Value; else warn.Text = "No veo ninguna dirección copiada todavía."; }),
                        Ui.Btn("Conectar", () =>
                        {
                            var m = Addr.Match(addr.Text ?? "");
                            if (!m.Success) warn.Text = "La dirección debe verse como https://algo.onrender.com";
                            else { warn.Text = ""; _ = c.FinishSetupAsync("cowork", m.Value, pass, "Mi servidor"); }
                        }, "primary")),
                    warn)),
            Ui.Card(Ui.VStack(10,
                Ui.Txt("Si algo no sale", 16, Ui.Text, FontWeight.SemiBold),
                Ayuda("«Se queda en proceso»", "Es normal: la primera vez tarda hasta 10 minutos. Espera y no lo repitas."),
                Ayuda("«Me pide una tarjeta»", "No debería. Si pasa, cierra la página y avísame, para revisarlo."),
                Ayuda("«Me equivoqué o salí de la página»", "Puedes empezar otra vez desde el paso 1; no se crea nada doble."),
                Ayuda("«Mi servidor tarda en responder»", "El servidor gratis se duerme si no lo usas 15 minutos y tarda cerca de 1 minuto en despertar. No es un error.")),
                Ui.SurfaceHigh, 16, new Thickness(16, 14)),
            Ui.Btn("Ya tengo un servidor o quiero usar mi PC", () => { c.SetupKind = null; c.Screen = AppScreen.Connect; }, "text")));
    }
}
