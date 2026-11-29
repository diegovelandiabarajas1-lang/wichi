using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Interruptor del servidor Cowork: muestra Encendido (ON) / Apagado (OFF) / Encendiendo… y permite despertarlo.</summary>
public sealed class ServerSwitch : UserControl
{
    private readonly AppController _c;
    private readonly TextBlock _state = Ui.Txt("", 12, Ui.Muted, wrap: false);
    private readonly ToggleSwitch _sw = new() { OnContent = "", OffContent = "", MinWidth = 0 };
    private bool _setting;

    public ServerSwitch(AppController c)
    {
        _c = c;
        _sw.IsCheckedChanged += (_, _) =>
        {
            if (_setting) return;
            if (_sw.IsChecked == true) _ = _c.WakeAsync();
            else { _c.Notice = "El servidor gratuito se duerme solo tras 15 min sin uso (y se mantiene despierto mientras un agente trabaja)."; Update(); }
        };
        Content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children = { Ui.VStack(0, Ui.Txt("Servidor", 14), _state), Place(_sw, 1) },
        };
        c.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(AppController.ServerOn) or nameof(AppController.Waking) or nameof(AppController.Connecting)) Update(); };
        Update();
    }

    private static Control Place(Control x, int col) { Grid.SetColumn(x, col); x.VerticalAlignment = VerticalAlignment.Center; return x; }

    private void Update()
    {
        var busy = _c.Waking || _c.Connecting;
        _setting = true;
        _sw.IsChecked = _c.ServerOn || busy;
        _sw.IsEnabled = !busy;
        _setting = false;
        _state.Text = busy ? "Encendiendo…" : _c.ServerOn ? "Encendido (ON)" : "Apagado (OFF)";
        _state.Foreground = _c.ServerOn && !busy ? Ui.Green : Ui.Muted;
    }
}

/// <summary>Panel lateral: nueva conversación, historial, espacios (Cowork/Local), recientes agrupadas por día con búsqueda, y abajo el servidor activo.</summary>
public sealed class Sidebar : Border
{
    private readonly AppController _c;
    private readonly StackPanel _spaces = new() { Spacing = 2 };
    private readonly StackPanel _recents = new() { Spacing = 2 };
    /// <summary>Chats con sus sesiones «llamadas» (equipo o subagentes) plegadas. Por defecto se ven desplegadas.</summary>
    private readonly HashSet<string> _plegados = new();
    private readonly TextBox _search = Ui.Input("Buscar conversaciones…");
    private readonly TextBlock _serverName = Ui.Txt("", 14, Ui.Text, FontWeight.SemiBold, false);
    private readonly TextBlock _serverKind = Ui.Txt("", 11.5, Ui.Muted, wrap: false);
    private readonly Border _newBtn, _histBtn, _pcBtn, _useBtn, _vaultBtn, _proyBtn;

    public Sidebar(AppController c)
    {
        _c = c;
        Background = Ui.Side; BorderBrush = Ui.Border; BorderThickness = new Thickness(0, 0, 1, 0); Width = 300;

        var logo = new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi.png"))), Width = 34, Height = 34 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(18, 16, 18, 10) };
        head.Children.Add(logo);
        var name = Ui.Txt("Wichi", 20, Ui.Text, FontWeight.SemiBold, false); name.Margin = new Thickness(10, 0, 0, 0); name.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(name, 1); head.Children.Add(name);

        _newBtn = Row("✎  Nueva conversación", () => c.NewChat());
        _histBtn = Row("Historial completo", () => c.OpenHistory(), icon: "historial.png");
        _pcBtn = Row(LocalStack.PackageDir != null ? "Mi Mac (MLX y Wichinion)" : "Mi PC (servidor local)", () => c.OpenLocalStack(), icon: "ordenador.png");
        _useBtn = Row("Consumo de tokens", () => c.OpenUsage(), icon: "consumo.png");
        _vaultBtn = Row("Base de conocimiento", () => c.OpenVault(), icon: "conocimientos.png");
        _proyBtn = Row("Proyectos (retomar)", () => c.OpenProyectos());
        _search.Margin = new Thickness(12, 4); _search.TextChanged += (_, _) => RebuildRecents();

        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 8, 12, 4) };
        var sw = new ServerSwitch(c); foot.Children.Add(sw);

        var who = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(14, 6, 14, 14) };
        var badge = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Ui.Primary, Child = Ui.Txt("W", 15, Ui.OnPrimary, FontWeight.Bold, false) };
        ((TextBlock)badge.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)badge.Child).VerticalAlignment = VerticalAlignment.Center;
        who.Children.Add(badge);
        var names = Ui.VStack(0, _serverName, _serverKind); names.Margin = new Thickness(10, 0); names.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(names, 1); who.Children.Add(names);
        var cog = new Button { Content = Icons.Make("ajustes", 22, Ui.Muted), Background = Ui.Transparent, Padding = new Thickness(9, 7), CornerRadius = new CornerRadius(10), Cursor = new Cursor(StandardCursorType.Hand) };
        ToolTip.SetTip(cog, "Ajustes (" + Atajos.ModTxt + " + ,)"); cog.Click += (_, _) => c.OpenSettings();
        Grid.SetColumn(cog, 2); who.Children.Add(cog);

        var recentsScroll = new ScrollViewer { Content = new Border { Padding = new Thickness(10, 0), Child = _recents }, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*,Auto,Auto") };
        void Put(Control x, int row) { Grid.SetRow(x, row); root.Children.Add(x); }
        Put(head, 0);
        Put(new Border { Margin = new Thickness(10, 0), Child = Ui.VStack(2, _newBtn, _histBtn, _vaultBtn, _proyBtn, _useBtn, _pcBtn) }, 1);
        Put(Label("Espacios"), 2);
        Put(new Border { Margin = new Thickness(10, 0), Child = _spaces }, 3);
        Put(Label("Recientes"), 4);
        var mid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        mid.Children.Add(_search); Grid.SetRow(recentsScroll, 1); mid.Children.Add(recentsScroll);
        Put(mid, 5);
        Put(new Border { Height = 1, Background = Ui.Border }, 6);
        var bottom = Ui.VStack(0, foot, who);
        Put(bottom, 7);
        Child = root;

        c.PropertyChanged += OnCtl;
        c.Items.CollectionChanged += (_, _) => { };
        RebuildSpaces(); RebuildRecents(); UpdateWho(); UpdateSel();
    }

    private static string Estado(string e) => e switch { "trabajando" => "en curso", "en-cola" => "en cola", "esperando" => "en pausa", "listo" => "✓", "fallo" => "✗", "detenido" => "■", _ => "•" };

    private static TextBlock Label(string t) => new() { Text = t, FontSize = 12, Foreground = Ui.Muted, Margin = new Thickness(26, 10, 0, 2) };

    private void OnCtl(object? s, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppController.Sessions): case nameof(AppController.Current): RebuildRecents(); break;
            case nameof(AppController.Servers): case nameof(AppController.ServerUrl): RebuildSpaces(); UpdateWho(); break;
            case nameof(AppController.ServerName): case nameof(AppController.ServerKind): UpdateWho(); break;
            case nameof(AppController.Screen): UpdateSel(); RebuildRecents(); break;
        }
    }

    private void UpdateWho()
    {
        _serverName.Text = _c.ServerName.Length > 0 ? _c.ServerName : "Servidor";
        _serverKind.Text = _c.ServerKind == "cowork" ? "Cowork (en la nube)" : "Local (tu PC)";
    }

    private void UpdateSel()
    {
        Paint(_newBtn, _c.Screen == AppScreen.Home);
        Paint(_histBtn, _c.Screen == AppScreen.History);
        Paint(_pcBtn, _c.Screen == AppScreen.LocalStack);
        Paint(_useBtn, _c.Screen == AppScreen.Usage);
        Paint(_vaultBtn, _c.Screen == AppScreen.Vault);
        Paint(_proyBtn, _c.Screen == AppScreen.Proyectos);
    }

    private static Border Row(string text, Action click, bool selected = false, string? hint = null, string? icon = null, double size = 14.5, double indent = 0)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var t = Ui.Txt(text, size, indent > 0 ? Ui.Muted : Ui.Text, wrap: false); t.TextTrimming = TextTrimming.CharacterEllipsis;
        if (icon != null)
        {
            var img = new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/" + icon))), Width = 28, Height = 28, Margin = new Thickness(-4, -4, 8, -4), VerticalAlignment = VerticalAlignment.Center };
            g.ColumnDefinitions = new ColumnDefinitions("*,Auto");
            g.Children.Add(Ui.HStack(0, img, t));
        }
        else g.Children.Add(t);
        if (hint != null) { var h = Ui.Txt(hint, 11, Ui.Muted, wrap: false); Grid.SetColumn(h, 1); g.Children.Add(h); }
        var b = new Border { Child = g, Padding = new Thickness(14 + indent, indent > 0 ? 6 : 9, 14, indent > 0 ? 6 : 9), CornerRadius = new CornerRadius(20), Cursor = new Cursor(StandardCursorType.Hand), Background = Ui.Transparent };
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) click(); };
        b.PointerEntered += (_, _) => { if (b.Tag as string != "sel") b.Background = Ui.SurfaceHigh; };
        b.PointerExited += (_, _) => { if (b.Tag as string != "sel") b.Background = Ui.Transparent; };
        Paint(b, selected);
        return b;
    }

    private static void Paint(Border b, bool selected)
    {
        b.Tag = selected ? "sel" : null;
        b.Background = selected ? Ui.SurfaceTop : Ui.Transparent;
    }

    private void RebuildSpaces()
    {
        _spaces.Children.Clear();
        foreach (var s in _c.Servers)
        {
            var active = s.Url.TrimEnd('/') == _c.ServerUrl.TrimEnd('/') && _c.Api != null;
            var srv = s;
            _spaces.Children.Add(Row(s.Name, () => { if (!active) _ = _c.PickServerAsync(srv); }, active, active ? "activo" : null));
        }
    }

    private void RebuildRecents()
    {
        _recents.Children.Clear();
        var q = _search.Text ?? "";
        var lista = _c.Sessions.Where(s => !s.Archived && (q.Length == 0 || s.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || s.Directory.Contains(q, StringComparison.OrdinalIgnoreCase))).Take(80).ToList();
        if (lista.Count == 0) { _recents.Children.Add(Ui.Txt(q.Length == 0 ? "Aún no hay conversaciones." : "Nada coincide.", 13, Ui.Muted)); _recents.Children[0].Margin = new Thickness(14, 8); return; }
        // las sesiones «llamadas» (miembros del equipo y subagentes) van anidadas bajo el chat que las llamó; si el chat no está en la lista, salen sueltas
        var ids = lista.Select(x => x.Id).ToHashSet();
        var hijosDe = lista.Where(x => x.ParentId.Length > 0 && ids.Contains(x.ParentId)).GroupBy(x => x.ParentId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Created).ToList());
        lista = lista.Where(x => !(x.ParentId.Length > 0 && ids.Contains(x.ParentId))).ToList();
        foreach (var g in Ui.DayOrder)
        {
            var filas = lista.Where(s => Ui.DayGroup(s.Updated) == g).ToList();
            if (filas.Count == 0) continue;
            var lbl = Ui.Txt(g, 11.5, Ui.Muted); lbl.Margin = new Thickness(16, 10, 0, 2); _recents.Children.Add(lbl);
            foreach (var s in filas)
            {
                var sess = s;
                var hijos = hijosDe.TryGetValue(s.Id, out var hs) ? hs : null;
                var row = Row(s.Title, () => _ = _c.OpenSessionAsync(sess), _c.Current?.Id == s.Id);
                row.ContextMenu = SessionMenu(sess);
                if (hijos == null) { _recents.Children.Add(row); continue; }
                // chat con sesiones llamadas (modo Equipo / subagentes): flecha para plegar y, debajo, sus sesiones sangradas
                var plegado = _plegados.Contains(s.Id) && _c.Current?.Id != s.Id && !hijos.Any(h => h.Id == _c.Current?.Id);
                var flecha = Ui.Txt(plegado ? "▸" : "▾", 13, Ui.Muted, wrap: false);
                flecha.Padding = new Thickness(8, 8, 2, 8); flecha.Cursor = new Cursor(StandardCursorType.Hand); flecha.VerticalAlignment = VerticalAlignment.Center;
                ToolTip.SetTip(flecha, plegado ? "Mostrar las sesiones llamadas por este chat" : "Ocultar las sesiones llamadas por este chat");
                flecha.PointerPressed += (_, e) => { e.Handled = true; if (!_plegados.Remove(s.Id)) _plegados.Add(s.Id); RebuildRecents(); };
                var fila = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
                fila.Children.Add(flecha); Grid.SetColumn(row, 1); fila.Children.Add(row);
                _recents.Children.Add(fila);
                if (plegado) continue;
                var estados = _c.Current?.Id == s.Id ? _c.TeamInfo.Arr("miembros").ToDictionary(m => m.Str("sessionID"), m => m.Str("estado")) : new Dictionary<string, string>();
                foreach (var h in hijos)
                {
                    var hh = h;
                    var icono = estados.TryGetValue(h.Id, out var est) ? Estado(est) + " " : (h.Member.Length > 0 ? "equipo " : "↳ ");
                    var nombre = h.Title.StartsWith("Equipo: ") ? h.Title["Equipo: ".Length..] : h.Title;
                    var rh = Row(icono + nombre, () => _ = _c.OpenSessionAsync(hh), _c.Current?.Id == h.Id, size: 13, indent: 34);
                    rh.ContextMenu = SessionMenu(hh);
                    _recents.Children.Add(rh);
                }
            }
        }
    }

    public static ContextMenu SessionMenu(SessionInfo s)
    {
        var c = (Application.Current as App)!.Controller;
        var m = new ContextMenu();
        var ren = new MenuItem { Header = "Renombrar" }; ren.Click += (_, _) => Overlays.Prompt("Renombrar la conversación", s.Title, "Guardar", v => _ = c.RenameSessionAsync(s.Id, v));
        var arc = new MenuItem { Header = "Archivar" }; arc.Click += (_, _) => _ = c.ArchiveSessionAsync(s.Id);
        var del = new MenuItem { Header = "Eliminar…" }; del.Click += (_, _) => Overlays.Confirm("¿Eliminar la conversación?", $"«{s.Title}» se borra del servidor y de la copia de este equipo. No se puede deshacer.", "Eliminar", () => _ = c.DeleteSessionAsync(s.Id));
        m.Items.Add(ren); m.Items.Add(arc); m.Items.Add(del);
        return m;
    }
}
