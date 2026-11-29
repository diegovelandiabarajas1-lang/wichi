using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Pantalla del chat: mensajes en directo, razonamiento y herramientas plegables, permisos, selector de modelo y cuadro de mensaje.</summary>
public sealed class ChatView : UserControl
{
    private readonly AppController _c;
    private readonly ObservableCollection<ChatItem> _display = new();
    private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
    private readonly TextBlock _title = Ui.Txt("", 16, Ui.Text, FontWeight.SemiBold, false);
    private readonly TextBlock _model = Ui.Txt("", 11.5, Ui.Muted, wrap: false);
    private readonly Button _modelBtn;
    private readonly Border _banner = new() { IsVisible = false, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 6), Margin = new Thickness(18, 0, 18, 6) };
    private readonly TextBlock _bannerText = Ui.Txt("", 12.5, Ui.Error);
    private readonly TextBlock _tokens = Ui.Txt("", 11.5, Ui.Muted, wrap: false);
    private readonly Button _more;
    private bool _stick = true;
    // agentes de la cuenta
    private readonly Button _agentBtn, _approveBtn, _modeBtn, _teamBtn, _spendBtn;
    private List<AgentOption> _agents = new();
    private string _activeAgent = "wichi", _agentsFor = "";
    // ramas (ediciones y reversiones)
    private readonly StackPanel _branchBox = new() { Orientation = Orientation.Horizontal, Spacing = 4, IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _branchPrev, _branchNext, _branchPill;
    private readonly Border _revertBar = new() { IsVisible = false, CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 6), Margin = new Thickness(18, 0, 18, 6), Background = Ui.SurfaceHigh };

    public ChatView(AppController c)
    {
        _c = c;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _model.TextTrimming = TextTrimming.CharacterEllipsis;
        _modelBtn = new Button { Content = "Modelo ▾", Background = Ui.SurfaceTop, Foreground = Ui.Text, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 6), FontSize = 13 };
        _modelBtn.Click += async (_, _) => await ShowModelsAsync();
        var stop = Ui.BtnIcon("detener", "Detener", () => _ = c.InterruptAsync(), "danger", 14);
        stop.Bind(IsVisibleProperty, new Binding(nameof(AppController.Busy)) { Source = c });

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto,Auto"), Margin = new Thickness(22, 12, 18, 8) };
        var titles = Ui.VStack(0, _title, _model);
        head.Children.Add(titles);
        _branchPrev = Ui.Btn("‹", () => StepBranch(-1), "tonal"); _branchPrev.Padding = new Thickness(11, 4); ToolTip.SetTip(_branchPrev, "Rama anterior");
        _branchNext = Ui.Btn("›", () => StepBranch(1), "tonal"); _branchNext.Padding = new Thickness(11, 4); ToolTip.SetTip(_branchNext, "Rama siguiente");
        _branchPill = Ui.Btn("Rama 1/1 ▾", () => { }, "tonal"); _branchPill.Padding = new Thickness(12, 5); _branchPill.FontSize = 12.5;
        _branchPill.Click += (_, _) => ShowBranches(_branchPill);
        _branchBox.Children.Add(_branchPrev); _branchBox.Children.Add(_branchPill); _branchBox.Children.Add(_branchNext);
        Grid.SetColumn(_branchBox, 1); _branchBox.Margin = new Thickness(0, 0, 10, 0); head.Children.Add(_branchBox);
        Grid.SetColumn(stop, 2); stop.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(stop);
        var rename = Ui.BtnIcon("editar", "", () => AskRename(), "tonal", 16); rename.Padding = new Thickness(11, 6); ToolTip.SetTip(rename, "Renombrar la conversación");
        Grid.SetColumn(rename, 3); rename.Margin = new Thickness(0, 0, 8, 0); head.Children.Add(rename);
        _agentBtn = new Button { Content = "Agente ▾", Background = Ui.SurfaceTop, Foreground = Ui.Text, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 6), FontSize = 13, IsVisible = false };
        _agentBtn.Click += (_, _) => ShowAgents();
        _approveBtn = Ui.BtnIcon("check", "Aprobar plan y ejecutar", () => _ = _c.ApprovePlanAsync(), "primary", 15); _approveBtn.IsVisible = false; _approveBtn.Padding = new Thickness(12, 6); _approveBtn.FontSize = 12.5;
        ToolTip.SetTip(_agentBtn, "Cambiar de agente en esta conversación");
        var agentBox = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        // Modo de la conversación: Plan (solo lectura) / Build (el normal) / Auto (ejecuta todo sin preguntar)
        _modeBtn = new Button { Content = "Build ▾", Background = Ui.SurfaceTop, Foreground = Ui.Text, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 6), FontSize = 13, IsVisible = false };
        _modeBtn.Click += (_, _) => ShowModes();
        ToolTip.SetTip(_modeBtn, "Modo: Plan (solo lectura), Build (pregunta lo que no hayas permitido) o Auto (ejecuta todo sin preguntar)");
        // Equipo: un orquestador que reparte el trabajo entre hasta 5 agentes (apagado por defecto: gasta más tokens)
        _teamBtn = new Button { Content = "Equipo", Background = Ui.SurfaceTop, Foreground = Ui.Text, CornerRadius = new CornerRadius(18), Padding = new Thickness(14, 6), FontSize = 13, IsVisible = false };
        _teamBtn.Click += (_, _) => ShowTeam();
        ToolTip.SetTip(_teamBtn, "Equipo: un orquestador reparte un proyecto complejo entre hasta 5 agentes. Gasta bastantes más tokens.");
        agentBox.Children.Add(_teamBtn);
        _spendBtn = Ui.BtnIcon("grafica", "Gasto", () => ShowSpend(), "tonal", 15); _spendBtn.IsVisible = false; _spendBtn.Padding = new Thickness(12, 6); _spendBtn.FontSize = 13;
        ToolTip.SetTip(_spendBtn, "Cuánto ha gastado esta conversación, un límite de gasto y qué cosas no puede hacer el agente");
        agentBox.Children.Add(_spendBtn);
        agentBox.Children.Add(_approveBtn); agentBox.Children.Add(_modeBtn); agentBox.Children.Add(_agentBtn);
        Grid.SetColumn(agentBox, 4); head.Children.Add(agentBox);
        Grid.SetColumn(_modelBtn, 5); head.Children.Add(_modelBtn);

        _more = Ui.Btn("Cargar mensajes anteriores", () => _ = c.LoadOlderAsync(), "text");
        var list = new ItemsControl { ItemsSource = _display, ItemTemplate = new FuncDataTemplate<ChatItem>((it, _) => Template(it), true) };
        var olderList = new ItemsControl { ItemsSource = c.Older, ItemTemplate = new FuncDataTemplate<ChatItem>((it, _) => Template(it), true) };
        var column = new StackPanel { Spacing = 22, Margin = new Thickness(0, 6, 0, 24) };
        column.Children.Add(_more);
        column.Children.Add(olderList);
        column.Children.Add(list);
        _scroll.Content = new Border { MaxWidth = 860, Padding = new Thickness(22, 0), Child = column, HorizontalAlignment = HorizontalAlignment.Center };
        _scroll.ScrollChanged += (_, e) =>
        {
            // si la persona sube a leer, no se le baja a la fuerza; si está abajo, se queda abajo
            if (e.ExtentDelta.Y == 0) _stick = _scroll.Offset.Y >= _scroll.Extent.Height - _scroll.Viewport.Height - 60;
            else if (_stick) _scroll.ScrollToEnd();
        };

        _banner.Child = _bannerText;
        var composer = new Composer(c, t => c.SendAsync(t), "Escribe un mensaje…  (/ para comandos, Enter envía, Mayús+Enter salto de línea)");
        composer.Margin = new Thickness(0, 4, 0, 0);
        var footer = new Border { MaxWidth = 860, Padding = new Thickness(22, 0, 22, 14), HorizontalAlignment = HorizontalAlignment.Center, Child = Ui.VStack(4, composer, _tokens) };

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        root.Children.Add(head);
        var bars = new StackPanel(); bars.Children.Add(_banner); bars.Children.Add(_revertBar);
        Grid.SetRow(bars, 1); root.Children.Add(bars);
        Grid.SetRow(_scroll, 2); root.Children.Add(_scroll);
        Grid.SetRow(footer, 3); root.Children.Add(footer);
        Content = root;

        c.Items.CollectionChanged += OnItems;
        c.PropertyChanged += OnCtl;
        Rebuild();
        Sync();
    }

    private void OnCtl(object? s, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppController.Current) or nameof(AppController.Busy) or nameof(AppController.TokensLine)
            or nameof(AppController.TeamInfo) or nameof(AppController.Offline) or nameof(AppController.OlderCursor) or nameof(AppController.NeedsKey) or nameof(AppController.Sessions)) Sync();
    }

    private void Sync()
    {
        _title.Text = _c.Current?.Title ?? "";
        _model.Text = _c.Current?.Model ?? "";
        _tokens.Text = _c.TokensLine;
        SyncAgent();
        _more.IsVisible = _c.OlderCursor != null;
        if (_c.Offline) { _banner.Background = Ui.ErrorBg; _bannerText.Foreground = Ui.Error; _bannerText.Text = "Sin conexión con el servidor. Reintentando…"; _banner.IsVisible = true; }
        else if (_c.NeedsKey == true) { _banner.Background = Ui.SurfaceHigh; _bannerText.Foreground = Ui.Accent; _bannerText.Text = "Falta la clave de NVIDIA en este servidor: pégala en Ajustes (o escribe aquí la clave nvapi-…) y se envía lo que tengas pendiente."; _banner.IsVisible = true; }
        else _banner.IsVisible = false;
        SyncBranches();
        SyncRevertBar();
    }

    // ───────── Ramas (ediciones y reversiones) ─────────
    private static string BranchKind(SessionInfo s) =>
        s.ForkOf.Length == 0 ? "Original" : s.Title.EndsWith("· edición") ? "✎ Edición" : s.Title.EndsWith("· antes de revertir") ? "↩ Antes de revertir" : "Rama";

    private void SyncBranches()
    {
        var fam = _c.BranchFamily();
        _branchBox.IsVisible = fam.Count > 1;
        if (fam.Count <= 1 || _c.Current == null) return;
        var i = Math.Max(0, fam.ToList().FindIndex(x => x.Id == _c.Current.Id));
        _branchPill.Content = $"{BranchKind(fam[i])} {i + 1}/{fam.Count} ▾";
        _branchPrev.IsEnabled = i > 0; _branchNext.IsEnabled = i < fam.Count - 1;
    }

    private void StepBranch(int d)
    {
        var fam = _c.BranchFamily(); if (_c.Current == null || fam.Count < 2) return;
        var i = fam.ToList().FindIndex(x => x.Id == _c.Current.Id) + d;
        if (i >= 0 && i < fam.Count) _ = _c.SwitchBranchAsync(fam[i]);
    }

    private void ShowBranches(Control anchor)
    {
        var fam = _c.BranchFamily(); if (fam.Count < 2) return;
        var fly = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        var col = new StackPanel { Spacing = 2, Width = 380 };
        col.Children.Add(Ui.Txt("Ramas de esta conversación", 14, Ui.Text, FontWeight.SemiBold));
        col.Children.Add(Ui.Txt("Cada edición o reversión crea una rama; la anterior se conserva.", 12, Ui.Muted));
        int n = 0;
        foreach (var b in fam)
        {
            n++; var branch = b; var cur = b.Id == _c.Current?.Id;
            var t = Ui.Txt($"{n}. {BranchKind(b)}" + (cur ? "  ·  (estás aquí)" : ""), 13.5, cur ? Ui.Primary : Ui.Text, FontWeight.SemiBold, false);
            var sub = Ui.Txt(b.Title, 11.5, Ui.Muted, wrap: false); sub.TextTrimming = TextTrimming.CharacterEllipsis;
            var row = new Border { Child = Ui.VStack(0, t, sub), Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(10), Background = cur ? Ui.SurfaceTop : Ui.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
            row.PointerPressed += (_, _) => { fly.Hide(); if (!cur) _ = _c.SwitchBranchAsync(branch); };
            col.Children.Add(row);
        }
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(12), CornerRadius = new CornerRadius(14), Child = new ScrollViewer { MaxHeight = 360, Content = col } };
        fly.ShowAt(anchor);
    }

    /// <summary>Una reversión que quedó preparada (por ejemplo, desde otro cliente): se puede aplicar o descartar.</summary>
    private void SyncRevertBar()
    {
        var cur = _c.Current;
        if (cur == null || cur.RevertMsg.Length == 0) { _revertBar.IsVisible = false; return; }
        _revertBar.Child = Ui.HStack(10,
            Ui.Txt("↩ Hay una reversión preparada" + (cur.RevertFiles > 0 ? $" ({cur.RevertFiles} archivo(s))" : "") + ": los mensajes desde el que elegiste se quitarán al aplicarla.", 12.5, Ui.Text),
            Ui.Btn("Aplicar", () => _ = _c.CommitRevertAsync(true), "primary"),
            Ui.Btn("Descartar", () => _ = _c.ClearRevertAsync(), "tonal"));
        _revertBar.IsVisible = true;
    }

    // ───────── Lista (con agrupación de razonamiento/herramientas) ─────────
    private void OnItems(object? s, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex == _c.Items.Count - e.NewItems!.Count)
        {
            foreach (ChatItem it in e.NewItems) Append(it);
        }
        else Rebuild();
    }

    private void Append(ChatItem it)
    {
        if (it is ToolItem or ReasoningItem)
        {
            if (_display.LastOrDefault() is WorkGroupItem g) g.Items.Add(it);
            else { var ng = new WorkGroupItem { Key = "grp:" + it.Key }; ng.Items.Add(it); _display.Add(ng); }
        }
        else _display.Add(it);
    }

    private void Rebuild()
    {
        _display.Clear();
        foreach (var it in _c.Items) Append(it);
        _stick = true;
        Dispatcher.UIThread.Post(() => _scroll.ScrollToEnd(), DispatcherPriority.Background);
    }

    // ───────── Plantillas ─────────
    private Control Template(ChatItem it)
    {
        switch (it)
        {
            case UserItem u: return UserBubble(u);
            case TextItem t:
                {
                    var md = new MarkdownView();
                    md.Bind(MarkdownView.MdProperty, new Binding(nameof(TextItem.Text)) { Source = t });
                    var copy = Ui.BtnIcon("copiar", "Copiar", () => Cb.Set(t.Text), "text", 14);
                    copy.Padding = new Thickness(0, 2); copy.Foreground = Ui.Muted; copy.FontSize = 12.5;
                    return Ui.VStack(4, Ui.LogoW(24), md, copy);
                }
            case NoteItem n:
                return Ui.Card(Ui.Txt(n.Text, 13.5, Ui.Error), Ui.ErrorBg, 14);
            case WorkGroupItem g: return Group(g);
        }
        return new Border();
    }

    private static Button Mini(string label, Action go, string tip)
    {
        var b = Ui.Btn(label, go, "text"); b.Padding = new Thickness(8, 2); b.Foreground = Ui.Muted; b.FontSize = 12.5; ToolTip.SetTip(b, tip);
        return b;
    }

    /// <summary>Mensaje del usuario: burbuja + Copiar / Editar / Revertir (+ ramas). «Editar» abre el texto aquí mismo; «Descartar edición» lo deja como estaba.</summary>
    private Control UserBubble(UserItem u)
    {
        var text = u.Text.Split("\n\n[Archivo adjunto:")[0];
        var saved = !u.Key.StartsWith("local:");
        var col = new StackPanel { Spacing = 4 };
        if (text.Length > 0) col.Children.Add(new SelectableTextBlock { Text = text, FontSize = 15.5, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap, LineHeight = 24 });
        foreach (var f in u.Files) col.Children.Add(Ui.Txt("Archivo: " + f, 12.5, Ui.Muted));
        var bubble = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 620, Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(22),
            Padding = new Thickness(18, 11), Child = col,
        };

        // edición en el mismo sitio
        var box = new TextBox { Text = text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 15.5, Background = Ui.Surface, Foreground = Ui.Text, BorderBrush = Ui.Border, CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10), MinWidth = 460, MaxWidth = 620 };
        var editor = new StackPanel { Spacing = 8, IsVisible = false, HorizontalAlignment = HorizontalAlignment.Right };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, HorizontalAlignment = HorizontalAlignment.Right };

        void Close() { editor.IsVisible = false; bubble.IsVisible = true; actions.IsVisible = true; }
        var discard = Ui.Btn("Descartar edición", () => { box.Text = text; Close(); }, "text");
        var send = Ui.Btn("Enviar edición", () =>
        {
            var nuevo = (box.Text ?? "").Trim();
            if (nuevo.Length == 0 || nuevo == text.Trim()) { box.Text = text; Close(); return; }
            Close(); _ = _c.EditMessageAsync(u, nuevo);
        }, "primary");
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Escape) { box.Text = text; Close(); e.Handled = true; }
            else if (e.Key == Avalonia.Input.Key.Enter && e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control)) { send.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); e.Handled = true; }
        };
        editor.Children.Add(box);
        editor.Children.Add(Ui.HStack(8, Ui.Txt("Se crea una rama nueva; la conversación actual se conserva.", 12, Ui.Muted), discard, send));
        ((StackPanel)editor.Children[1]).HorizontalAlignment = HorizontalAlignment.Right;

        actions.Children.Add(Mini("⧉ Copiar", () => Cb.Set(text.Length > 0 ? text : u.Text), "Copiar este mensaje"));
        if (saved && u.Files.Count == 0)
            actions.Children.Add(Mini("✎ Editar", () => { bubble.IsVisible = false; actions.IsVisible = false; editor.IsVisible = true; box.Focus(); box.CaretIndex = (box.Text ?? "").Length; }, "Editar este mensaje (crea una rama)"));
        if (saved)
            actions.Children.Add(Mini("↩ Revertir", () => _ = AskRevertAsync(u), "Volver a antes de este mensaje"));
        var ramas = saved ? _c.BranchesAt(u.Key) : Array.Empty<SessionInfo>();
        if (ramas.Count > 0)
        {
            var pill = Mini($"⑂ {ramas.Count + 1} versiones ▾", () => { }, "Cambiar a otra versión de este mensaje");
            pill.Foreground = Ui.Accent;
            pill.Click += (_, _) => ShowVersions(pill, ramas);
            actions.Children.Add(pill);
        }
        return Ui.VStack(2, bubble, editor, actions);
    }

    /// <summary>Las versiones de un mensaje: la actual y las ramas que nacieron al editarlo.</summary>
    private void ShowVersions(Control anchor, IReadOnlyList<SessionInfo> ramas)
    {
        var fly = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        var col = new StackPanel { Spacing = 2, Width = 340 };
        col.Children.Add(Ui.Txt("Versiones de este mensaje", 14, Ui.Text, FontWeight.SemiBold));
        var here = Ui.Txt("1. Esta (la que ves)", 13.5, Ui.Primary, FontWeight.SemiBold, false); here.Margin = new Thickness(10, 6);
        col.Children.Add(here);
        int n = 1;
        foreach (var b in ramas)
        {
            n++; var branch = b;
            var row = new Border { Child = Ui.VStack(0, Ui.Txt($"{n}. {BranchKind(b)}", 13.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(b.Title, 11.5, Ui.Muted, wrap: false)), Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(10), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), Background = Ui.Transparent };
            row.PointerPressed += (_, _) => { fly.Hide(); _ = _c.SwitchBranchAsync(branch); };
            col.Children.Add(row);
        }
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(12), CornerRadius = new CornerRadius(14), Child = col };
        fly.ShowAt(anchor);
    }

    private async Task AskRevertAsync(UserItem u)
    {
        int n;
        try { n = await _c.StageRevertAsync(u); }
        catch (Exception e) { Overlays.Info("No se pudo revertir", e.Message); return; }
        var que = n == 0 ? "No se deshace ningún archivo." : $"También se deshacen los cambios que hizo el agente en {n} archivo(s).";
        Overlays.Decide("¿Volver a antes de este mensaje?",
            "Se quitan este mensaje y todos los que vienen después. " + que + " La conversación tal como está ahora se guarda como otra rama, así que puedes volver a ella desde «Rama» arriba (ojo: al cambiar de rama vuelven los mensajes, no los archivos).",
            "Revertir", () => _ = _c.CommitRevertAsync(true), () => _ = _c.ClearRevertAsync(), "danger");
    }

    private Control Group(WorkGroupItem g)
    {
        var open = false;
        var arrow = Ui.Txt("▾", 12, Ui.Muted);
        var title = Ui.Txt(g.Title, 13, Ui.Muted, wrap: false);
        title.Bind(TextBlock.TextProperty, new Binding(nameof(WorkGroupItem.Title)) { Source = g });
        var body = new ItemsControl
        {
            ItemsSource = g.Items, IsVisible = false, Margin = new Thickness(0, 8, 0, 0),
            ItemTemplate = new FuncDataTemplate<ChatItem>((x, _) => x is ToolItem tl ? ToolCard(tl) : x is ReasoningItem r ? Reasoning(r) : new Border(), true),
        };
        var head = new Border
        {
            Child = Ui.HStack(8, title, arrow), Padding = new Thickness(14, 7), CornerRadius = new CornerRadius(18),
            BorderBrush = Ui.Border, BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        head.PointerPressed += (_, _) => { open = !open; body.IsVisible = open; arrow.Text = open ? "▴" : "▾"; };
        return Ui.VStack(0, head, body);
    }

    private static Control Reasoning(ReasoningItem r)
    {
        var t = new SelectableTextBlock { FontSize = 13.5, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, LineHeight = 21, Margin = new Thickness(6, 2, 6, 8) };
        t.Bind(TextBlock.TextProperty, new Binding(nameof(ReasoningItem.Text)) { Source = r });
        return t;
    }

    private static Control ToolCard(ToolItem t)
    {
        var name = Ui.Txt(t.Name, 13, Ui.Text, FontWeight.SemiBold, false);
        name.Bind(TextBlock.TextProperty, new Binding(nameof(ToolItem.Name)) { Source = t, StringFormat = "{0}" });
        var sum = Ui.Txt("", 12, Ui.Muted, wrap: false); sum.TextTrimming = TextTrimming.CharacterEllipsis;
        sum.Bind(TextBlock.TextProperty, new Binding(nameof(ToolItem.Summary)) { Source = t });
        var status = Ui.Txt("", 11.5, Ui.Muted, wrap: false);
        status.Bind(TextBlock.TextProperty, new Binding(nameof(ToolItem.Status)) { Source = t });
        var detail = new SelectableTextBlock { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.Muted, TextWrapping = TextWrapping.Wrap, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
        detail.Bind(TextBlock.TextProperty, new Binding(nameof(ToolItem.Detail)) { Source = t });
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        line.Children.Add(name);
        Grid.SetColumn(sum, 1); sum.Margin = new Thickness(10, 0); line.Children.Add(sum);
        Grid.SetColumn(status, 2); line.Children.Add(status);
        var card = new Border
        {
            Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 9), Margin = new Thickness(0, 0, 0, 6),
            Child = Ui.VStack(0, line, detail), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        card.PointerPressed += (_, _) => detail.IsVisible = !detail.IsVisible;
        return card;
    }

    // ───────── Agente de la conversación ─────────
    private void SyncAgent()
    {
        var cur = _c.Current;
        if (cur == null) { _agentBtn.IsVisible = false; _approveBtn.IsVisible = false; _modeBtn.IsVisible = false; _teamBtn.IsVisible = false; _spendBtn.IsVisible = false; return; }
        _spendBtn.IsVisible = true;
        SyncMode(cur.Mode);
        SyncTeam(cur);
        if (_agentsFor != _c.ServerUrl) { _agentsFor = _c.ServerUrl; _ = LoadAgentsAsync(); }
        var id = cur.Agent.Length > 0 ? cur.Agent : _activeAgent;
        _agentBtn.IsVisible = _agents.Count > 0;
        _agentBtn.Content = "Agente: " + (_agents.FirstOrDefault(a => a.Id == id)?.Name ?? id) + " ▾";
        _approveBtn.IsVisible = id == "planificar" && !_c.Busy;
    }

    private async Task LoadAgentsAsync()
    {
        var (list, active) = await _c.LoadAgentsAsync();
        _agents = list; _activeAgent = active;
        Avalonia.Threading.Dispatcher.UIThread.Post(SyncAgent);
    }

    // ───────── Modo de la conversación ─────────
    private static readonly (string Id, string Icon, string Name, string Desc)[] Modes =
    {
        ("plan", "", "Plan", "Solo lectura: explora y propone un plan. No escribe, no ejecuta comandos ni usa la VM o el navegador."),
        ("build", "", "Build", "El normal: ejecuta lo que ya le dijiste «Sí» o «Siempre»; lo demás te lo pregunta."),
        ("auto", "", "Auto", "Ejecuta todo lo que quiera sin preguntarte (comandos, archivos, VM, navegador). Solo pregunta al tocar archivos de configuración del agente."),
    };

    private void SyncMode(string mode)
    {
        var id = mode == "plan" || mode == "auto" ? mode : "build";
        var m = Modes.First(x => x.Id == id);
        _modeBtn.IsVisible = true;
        _modeBtn.Content = m.Name + " ▾";
        _modeBtn.Background = id == "plan" ? new SolidColorBrush(Color.Parse("#1F3A5F")) : id == "auto" ? new SolidColorBrush(Color.Parse("#5A2E1A")) : Ui.SurfaceTop;
        _modeBtn.Foreground = id == "plan" ? new SolidColorBrush(Color.Parse("#9CC4FF")) : id == "auto" ? new SolidColorBrush(Color.Parse("#FFB27A")) : Ui.Text;
    }

    private string? _teamFor;
    private void SyncTeam(SessionInfo cur)
    {
        _teamBtn.IsVisible = cur.Mode != "plan";   // en Plan (solo lectura) no hay equipo
        var n = cur.Team ? _c.TeamInfo.Arr("miembros").Count : 0;
        _teamBtn.Content = cur.Team ? "Equipo" + (n > 0 ? " · " + n : "") : "Equipo";
        _teamBtn.Background = cur.Team ? new SolidColorBrush(Color.Parse("#2A3F2A")) : Ui.SurfaceTop;
        _teamBtn.Foreground = cur.Team ? new SolidColorBrush(Color.Parse("#9EE29E")) : Ui.Text;
        if (cur.Team && _teamFor != cur.Id) { _teamFor = cur.Id; _ = _c.LoadTeamAsync(); }
        if (!cur.Team) _teamFor = null;
    }

    private static string EstadoMiembro(string e) => e switch { "trabajando" => "en curso", "en-cola" => "en cola", "esperando" => "en pausa: esperando respuesta", "listo" => "✓ listo", "fallo" => "✗ falló", "detenido" => "■ detenido", _ => e };

    private void ShowTeam()
    {
        var cur = _c.Current; if (cur == null) return;
        var fly = new Flyout();
        if (!cur.Team)
        {
            Overlays.Confirm("¿Activar el modo Equipo?",
                "Wichi pasa a ser el orquestador: puede lanzar hasta 5 agentes (cada uno con su tarea y su zona de archivos; hasta 3 con su propia pantalla de la VM) y TODO pasa por él: los agentes no se hablan entre sí, le piden las cosas a él y él decide. Úsalo solo en proyectos complejos: un equipo gasta bastantes más tokens que un solo agente (hay un tope de tokens y de rondas). Los miembros heredan tu modo (Plan, Build o Auto) y nunca pueden más que tú.",
                "Sí, activar equipo", () => _ = _c.SetTeamAsync(true));
            return;
        }
        var t = _c.TeamInfo;
        var col = new StackPanel { Spacing = 6 };
        col.Children.Add(Ui.Txt("Equipo de esta conversación", 15, Ui.Text, FontWeight.SemiBold, false));
        var miembros = t.Arr("miembros");
        if (miembros.Count == 0) col.Children.Add(Ui.Txt("Todavía no hay miembros. Pídele a Wichi un proyecto grande y repartirá el trabajo; aquí verás quién hace qué.", 12, Ui.Muted));
        foreach (var m in miembros)
        {
            var linea = m.Str("nombre") + (m.Str("rol").Length > 0 ? " · " + m.Str("rol") : "");
            var extra = EstadoMiembro(m.Str("estado")) + (m.Bool("vm") ? " · VM" : "") + (m.Arr("zona").Count > 0 ? " · zona " + string.Join(", ", m.Arr("zona").Select(z => z?.ToString())) : " · solo lectura") + " · " + (m.Long("tokens") / 1000) + " k tokens";
            col.Children.Add(new Border { Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7), Child = Ui.VStack(1, Ui.Txt(linea, 13.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(extra, 11.5, Ui.Muted)) });
        }
        var pend = t.Arr("pendientes").Count;
        col.Children.Add(Ui.Txt($"Rondas {t.Long("rondas")}/{t.Long("maxRondas")} · tokens {(t.Long("tokens") / 1000)} k de {(t.Long("maxTokens") / 1000)} k · 3 trabajan a la vez{(pend > 0 ? " · " + pend + " petición(es) por evaluar" : "")}{(t.Bool("limite") ? " · tope alcanzado" : "")}", 11.5, Ui.Muted));
        col.Children.Add(Ui.Btn("Apagar el modo Equipo", () => { fly.Hide(); _ = _c.SetTeamAsync(false); }, "text"));
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(12), CornerRadius = new CornerRadius(14), MaxWidth = 460, Child = col };
        fly.ShowAt(_teamBtn);
    }

    private void ShowModes()
    {
        var actual = _c.Current?.Mode is "plan" or "auto" ? _c.Current!.Mode : "build";
        var fly = new Flyout();
        var list = new ListBox { ItemsSource = Modes, Background = Ui.Transparent };
        list.ItemTemplate = new FuncDataTemplate<(string Id, string Icon, string Name, string Desc)>((m, _) =>
            Ui.VStack(2, Ui.Txt(m.Name + (m.Id == actual ? "   ✓" : ""), 14, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(m.Desc, 11.5, Ui.Muted)), true);
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not ValueTuple<string, string, string, string> m) return;
            fly.Hide();
            if (m.Item1 == actual) return;
            if (m.Item1 == "auto")
                Overlays.Confirm("¿Pasar a modo Auto?",
                    "En modo Auto, Wichi podrá ejecutar comandos, crear y borrar archivos, usar la VM y tu navegador SIN preguntarte, incluso después de leer páginas de internet (que podrían intentar engañarlo). Solo seguirá preguntando al escribir archivos de configuración del agente. Úsalo en carpetas que no te importe perder. Puedes volver a Build o Plan cuando quieras.",
                    "Sí, modo Auto", () => _ = _c.SetModeAsync("auto"));
            else _ = _c.SetModeAsync(m.Item1);
        };
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(10), CornerRadius = new CornerRadius(14), MaxWidth = 400, Child = Ui.VStack(8, Ui.Txt("Modo de esta conversación", 15, Ui.Text, FontWeight.SemiBold), list) };
        fly.ShowAt(_modeBtn);
    }

    // ───────── Gasto y permisos de la conversación ─────────
    /// <summary>Qué puede ver y elegir la persona (sin tecnicismos) y a qué categorías del motor corresponde.</summary>
    private static readonly (string Nombre, string[] Cats)[] Prohibiciones =
    {
        ("Ejecutar comandos en el equipo", new[] { "shell" }),
        ("Crear o editar archivos", new[] { "edit" }),
        ("Usar internet (abrir páginas y buscar)", new[] { "webfetch", "websearch" }),
        ("Usar conectores (MCP)", new[] { "mcp" }),
    };

    private static string Miles(long n) => n >= 1_000_000 ? (n / 1_000_000.0).ToString("0.#") + " millones" : n >= 1000 ? (n / 1000.0).ToString("0.#") + " mil" : n.ToString();

    private async void ShowSpend()
    {
        var p = await _c.GetPoliticasAsync();
        if (p == null) return;
        var fly = new Flyout();
        var estado = Ui.Txt("", 12.5, Ui.Accent);
        var rechazar = new List<string>(p.Rechazar);
        long limite = p.Limite;

        var gasto = Ui.Txt($"Esta conversación ha gastado {Miles(p.Gasto)} de tokens.", 13.5, Ui.Text);
        var limTxt = Ui.Txt("", 12.5, Ui.Muted);
        void PintaLimite() => limTxt.Text = limite switch { -1 => "Límite: el que tenga el servidor (si tiene).", 0 => "Límite: ninguno.", _ => $"Límite: {Miles(limite)} de tokens." + (p.Gasto >= limite ? " Ya se alcanzó: el agente se detiene hasta que lo subas." : "") };
        PintaLimite();
        var presets = new WrapPanel { Orientation = Orientation.Horizontal };
        void Preset(string label, long valor)
        {
            var b = Ui.Btn(label, async () => { limite = valor; PintaLimite(); await _c.SetPoliticasAsync(valor, null); estado.Text = "Guardado."; }, "tonal");
            b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(12, 5); b.FontSize = 12.5; presets.Children.Add(b);
        }
        Preset("Sin límite", 0); Preset("100 mil", 100_000); Preset("500 mil", 500_000); Preset("1 millón", 1_000_000); Preset("5 millones", 5_000_000);

        var checks = Ui.VStack(4);
        foreach (var (nombre, cats) in Prohibiciones)
        {
            var cb = new CheckBox { Content = nombre, IsChecked = cats.All(rechazar.Contains), Foreground = Ui.Text };
            cb.IsCheckedChanged += async (_, _) =>
            {
                foreach (var c in cats) rechazar.Remove(c);
                if (cb.IsChecked == true) rechazar.AddRange(cats);
                await _c.SetPoliticasAsync(null, new List<string>(rechazar));
                estado.Text = "Guardado.";
            };
            checks.Children.Add(cb);
        }
        fly.Content = new Border
        {
            Background = Ui.SurfaceHigh, Padding = new Thickness(14), CornerRadius = new CornerRadius(14), MaxWidth = 420,
            Child = Ui.VStack(10,
                Ui.Txt("Gasto y permisos de esta conversación", 15, Ui.Text, FontWeight.SemiBold),
                gasto,
                Ui.Txt("Límite de gasto", 13, Ui.Muted), limTxt, presets,
                Ui.Txt("Cosas que el agente NO podrá hacer aquí (ni en modo Auto):", 13, Ui.Muted), checks,
                estado),
        };
        fly.ShowAt(_spendBtn);
    }

    private async void ShowAgents()
    {
        await LoadAgentsAsync();   // siempre se vuelve a pedir la lista: así aparece el agente que acabas de crear o de editar
        var fly = new Flyout();
        var list = new ListBox { ItemsSource = _agents, MaxHeight = 360, Background = Ui.Transparent };
        list.ItemTemplate = new FuncDataTemplate<AgentOption>((a, _) => Ui.VStack(0, Ui.Txt(a.Name, 14, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(a.Description, 11.5, Ui.Muted)), true);
        list.SelectionChanged += async (_, _) => { if (list.SelectedItem is AgentOption a) { fly.Hide(); await _c.SetAgentAsync(a.Id); } };
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(10), CornerRadius = new CornerRadius(14), MaxWidth = 380, Child = Ui.VStack(8, Ui.Txt("Agente de esta conversación", 15, Ui.Text, FontWeight.SemiBold), list, Ui.Btn("Mi Wichi: editar agentes…", () => { fly.Hide(); _c.OpenSettings("agentes"); }, "text")) };
        fly.ShowAt(_agentBtn);
    }

    // ───────── Modelo y renombrar ─────────
    private async Task ShowModelsAsync()
    {
        await _c.LoadModelsAsync();
        var fly = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        var search = Ui.Input("Buscar modelo…");
        var list = new ListBox { Background = Ui.Transparent, MaxHeight = 340, Width = 380 };
        void Fill()
        {
            var q = search.Text ?? "";
            list.ItemsSource = _c.Models.Where(m => q.Length == 0 || m.Label.Contains(q, StringComparison.OrdinalIgnoreCase) || m.Full.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        search.TextChanged += (_, _) => Fill();
        list.ItemTemplate = new FuncDataTemplate<ModelInfo>((m, _) => Ui.VStack(0, Ui.Txt(m.Label, 14, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(m.Full, 11, Ui.Muted, wrap: false)), true);
        list.SelectionChanged += async (_, _) => { if (list.SelectedItem is ModelInfo m) { fly.Hide(); await _c.SwitchModelAsync(m); } };
        Fill();
        fly.Content = new Border { Background = Ui.SurfaceHigh, Padding = new Thickness(10), CornerRadius = new CornerRadius(14), Child = Ui.VStack(8, Ui.Txt("Elegir modelo", 15, Ui.Text, FontWeight.SemiBold), search, list) };
        fly.ShowAt(_modelBtn);
    }

    private void AskRename()
    {
        if (_c.Current is not { } cur) return;
        Overlays.Prompt("Renombrar la conversación", cur.Title, "Guardar", v => _ = _c.RenameSessionAsync(cur.Id, v));
    }
}
