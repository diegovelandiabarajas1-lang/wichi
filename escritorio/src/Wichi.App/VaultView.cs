using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>«Base de conocimiento»: usar una bóveda de Obsidian que ya tienes, importar una (.zip/.7z/carpeta) o crear una nueva.
/// Con la bóveda abierta: árbol de carpetas y archivos (izquierda), herramientas y «enlazador» (arriba), el archivo con vista con formato / código (centro) y metadatos Tema · Proyecto · Tipo (abajo a la derecha).</summary>
public sealed class VaultView : UserControl
{
    private readonly AppController _c;
    private Vault? _v;
    private string? _open;            // archivo abierto (ruta relativa a la bóveda)
    private FileKind _kind = FileKind.Markdown;
    private bool _preview = true;     // true = vista con formato (ojo); false = código/edición
    private bool _loading;
    private string _loadedText = "";
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(700) };
    private readonly TextBox _editor = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = Ui.Mono, FontSize = 13.5, Background = Ui.Surface, Foreground = Ui.Text, BorderBrush = Ui.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(14), MinHeight = 300 };
    private readonly MarkdownView _previewView = new();
    private readonly ScrollViewer _previewScroll = new() { IsVisible = false };
    private readonly HtmlView _htmlView = new();
    private readonly ScrollViewer _htmlScroll = new() { IsVisible = false, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ScrollViewer _codeScroll = new() { IsVisible = false, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly ScrollViewer _imageScroll = new() { IsVisible = false, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly StackPanel _info = new() { Spacing = 10, IsVisible = false, Margin = new Thickness(24), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly StackPanel _list = new() { Spacing = 1 };
    private readonly TextBox _search = Ui.Input("Buscar en las notas…");
    private readonly TextBlock _title = Ui.Txt("", 15, Ui.Text, FontWeight.SemiBold, false);
    private readonly TextBlock _status = Ui.Txt("", 12, Ui.Muted, wrap: false);
    private readonly StackPanel _complete = new() { Spacing = 0, IsVisible = false };
    private readonly Border _completeBox;
    // árbol
    private readonly HashSet<string> _expanded = new(StringComparer.OrdinalIgnoreCase);
    private List<string> _ignore = new();
    // barra de herramientas
    private Button _btnRename = null!, _btnTrash = null!, _btnEdit = null!, _btnExternal = null!;
    private Button _btnEye = null!, _btnSrc = null!;
    private readonly Border _badge = new() { CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2), Background = Ui.SurfaceTop, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = Ui.Accent, FontFamily = Ui.Mono } };
    private readonly StackPanel _toggle = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    // enlazador (bocadillo)
    private readonly StackPanel _bubbleHost = new() { IsVisible = false, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _bubbleBtn = new() { Background = Ui.Transparent, Foreground = Ui.Text, Padding = new Thickness(12, 6), Cursor = new Cursor(StandardCursorType.Hand), FontSize = 13 };
    private readonly StackPanel _bubbleList = new() { Spacing = 2 };
    private Flyout? _bubbleFlyout;
    // metadatos
    private readonly Border _metaCard = new() { IsVisible = false };
    private AutoCompleteBox _mTema = null!, _mProyecto = null!, _mTipo = null!;
    private readonly WrapPanel _mTags = new();
    private bool _metaLoading;
    private static readonly string[] TiposBase = { "Enlazador", "Documentador", "Explicatorio", "Referencia", "Registro", "Decisión", "Guía", "Otro" };

    public VaultView(AppController c)
    {
        _c = c;
        _v = c.CurrentVault;
        _completeBox = new Border { Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(10), Padding = new Thickness(4), IsVisible = false, Child = _complete, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 420, Margin = new Thickness(10, 0, 0, 6) };
        _save.Tick += (_, _) => { _save.Stop(); SaveNow(); };
        _editor.TextChanged += (_, _) => { if (_loading || _open == null || (_editor.Text ?? "") == _loadedText) return; _status.Text = "Escribiendo…"; _save.Stop(); _save.Start(); if (_kind == FileKind.Markdown) UpdateComplete(); };
        _editor.KeyUp += (_, e) => { if (e.Key == Key.Escape) _completeBox.IsVisible = false; };
        _search.TextChanged += (_, _) => RebuildList();
        _htmlView.OnLink = OnHtmlLink;
        void changed() => Dispatcher.UIThread.Post(() => { _v = _c.CurrentVault; Build(); });
        AttachedToVisualTree += (_, _) => { c.VaultChanged += changed; MarkdownView.LinkHandler = OnLink; };
        DetachedFromVisualTree += (_, _) => { c.VaultChanged -= changed; if (MarkdownView.LinkHandler == (Func<string, bool>)OnLink) MarkdownView.LinkHandler = null; SaveNow(); };
        Build();
    }

    private void Build()
    {
        Content = _v == null ? SetupView() : EditorView();
        if (_v == null) return;
        LoadIgnore();
        RebuildList();
        if (_open == null || !File.Exists(_v.Full(_open))) OpenNote(_v.Exists("Bienvenida.md") ? "Bienvenida.md" : _v.Notes.FirstOrDefault()?.Rel); else OpenNote(_open);
    }

    /// <summary>Carpetas que la bóveda de Obsidian pide ignorar («Archivos y vínculos → Filtros excluidos»).</summary>
    private void LoadIgnore()
    {
        _ignore = new();
        try
        {
            var f = Path.Combine(_v!.Root, ".obsidian", "app.json");
            if (File.Exists(f) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(f)) is { } n && n["userIgnoreFilters"] is System.Text.Json.Nodes.JsonArray a)
                _ignore = a.Select(x => (x?.GetValue<string>() ?? "").Trim().Trim('/').Replace('\\', '/')).Where(x => x.Length > 0).ToList();
        }
        catch { }
    }

    // ═════════════ Pantalla de inicio (sin bóveda) ═════════════
    private Control SetupView()
    {
        var err = Ui.Txt("", 13, Ui.Error);
        void Fail(Exception e) => err.Text = e is VaultException or ImportException ? e.Message : "No se pudo: " + e.Message;

        // 1) La que ya tengo
        var cands = new StackPanel { Spacing = 6 };
        foreach (var p in _c.VaultList.Concat(Vault.Candidates()).Distinct(StringComparer.OrdinalIgnoreCase).Take(8))
        {
            var path = p;
            var b = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 9),
                Content = Ui.VStack(0, Ui.Txt(Path.GetFileName(path.TrimEnd('\\', '/')), 14.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(path, 11.5, Ui.Muted, wrap: false)) };
            b.Click += (_, _) => { try { _c.UseVault(path); } catch (Exception e) { Fail(e); } };
            cands.Children.Add(b);
        }
        var use = Opt("", "Usar la que ya tengo", "Elige la carpeta de tu bóveda de Obsidian (la que tiene la carpeta .obsidian). Wichi la abre tal cual, sin cambiar nada de ella. Estas son las que encontré en este equipo:",
            cands.Children.Count > 0 ? cands : Ui.Txt("(no encontré ninguna; elige la carpeta tú)", 13, Ui.Muted),
            Ui.Btn("Elegir otra carpeta…", () => _ = PickVaultFolderAsync(Fail), "primary"));

        // 2) Importar
        var import = Opt("", "Importar una", "Desde un archivo .zip o .7z que traiga la carpeta .obsidian (aunque esté dentro de una subcarpeta) o desde una carpeta. Se copia a una carpeta NUEVA que tú eliges; no se sobrescribe nada y no se ejecuta nada de lo que traiga (los plugins se copian pero no se activan).",
            Ui.HStack(8, Ui.Btn("Elegir .zip o .7z…", () => _ = ImportAsync(false, Fail), "primary"), Ui.Btn("Elegir una carpeta…", () => _ = ImportAsync(true, Fail))));

        // 3) Crear nueva
        var name = Ui.Input("Nombre de la base (p. ej. Mi base)"); name.Text = "Mi base";
        var parent = Ui.Input("Carpeta donde crearla"); parent.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Wichi-bovedas");
        var create = Opt("", "Crear una nueva", "Empieza una base vacía con notas enlazadas, en Markdown y compatible con Obsidian. Se crea una carpeta nueva con una nota de bienvenida.",
            name, parent, Ui.Btn("Crear mi base", () =>
            {
                try { var v = Vault.CreateNew((parent.Text ?? "").Trim(), (name.Text ?? "").Trim()); _c.UseVault(v.Root); } catch (Exception e) { Fail(e); }
            }, "primary"));

        return Ui.Centered(Ui.VStack(14,
            Ui.TitleWithIcon("conocimientos.png", "Mi base de conocimiento"),
            Ui.Txt("Notas en Markdown que se enlazan entre sí, como en Obsidian. Viven solo en este equipo: Wichi no sube nada. Elige cómo empezar.", 14, Ui.Muted),
            err, use, import, create), 760);
    }

    private static Control Opt(string icon, string title, string body, params Control[] extra)
    {
        var col = Ui.VStack(8, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 13.5, Ui.Muted));
        foreach (var e in extra) col.Children.Add(e);
        return Ui.Card(col, Ui.SurfaceHigh, 18, new Thickness(20, 16));
    }

    private async Task PickVaultFolderAsync(Action<Exception> fail)
    {
        var top = TopLevel.GetTopLevel(this); if (top == null) return;
        var r = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Carpeta de tu bóveda", AllowMultiple = false });
        var path = r.FirstOrDefault()?.TryGetLocalPath(); if (string.IsNullOrEmpty(path)) return;
        try { _c.UseVault(path); } catch (Exception e) { fail(e); }
    }

    private async Task ImportAsync(bool folder, Action<Exception> fail)
    {
        var top = TopLevel.GetTopLevel(this); if (top == null) return;
        string? src;
        if (folder) src = (await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Carpeta a importar", AllowMultiple = false })).FirstOrDefault()?.TryGetLocalPath();
        else src = (await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Archivo .zip o .7z", AllowMultiple = false, FileTypeFilter = new[] { new FilePickerFileType("Bóveda comprimida") { Patterns = new[] { "*.zip", "*.7z" } } } })).FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrEmpty(src)) return;
        var dest = (await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "¿Dónde copio la bóveda? (se crea una carpeta nueva dentro)", AllowMultiple = false })).FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrEmpty(dest)) return;
        var baseName = Path.GetFileNameWithoutExtension(src.TrimEnd('\\', '/')); if (baseName.Length == 0) baseName = "Bóveda importada";
        var target = Path.Combine(dest, baseName); int n = 2;
        while (Directory.Exists(target)) target = Path.Combine(dest, baseName + " " + n++);   // nunca se usa una carpeta que ya existe
        try
        {
            ImportResult res = await Task.Run(() => VaultImporter.Import(src, target));
            _c.UseVault(res.VaultRoot);
            Notify($"Importada: {res.Files} archivos ({res.Bytes / 1048576} MB) en {res.VaultRoot}." + (res.Warnings.Count > 0 ? " Avisos: " + string.Join("; ", res.Warnings.Take(3)) : ""));
        }
        catch (Exception e) { fail(e); }
    }

    /// <summary>Abre un archivo de la bóveda (despliega sus carpetas en el árbol).</summary>
    public void OpenFile(string rel) => Go(rel);

    private void Notify(string text) => _c.Notice = text;

    // ═════════════ Vista de la base abierta ═════════════
    private Button T(string text, Action go, string kind = "tonal") { var b = Ui.Btn(text, go, kind); b.Padding = new Thickness(12, 6); b.FontSize = 13; return b; }

    /// <summary>Los controles de esta vista se reutilizan al reconstruirla (al cambiar de base o volver a la pantalla): hay que soltarlos de su contenedor anterior.</summary>
    private static void Unparent(Control c)
    {
        switch (c.Parent)
        {
            case Panel p: p.Children.Remove(c); break;
            case Decorator d: d.Child = null; break;
            case ContentControl cc: cc.Content = null; break;
            case ContentPresenter cp: cp.Content = null; break;
        }
    }

    private Control EditorView()
    {
        foreach (var b in _bubbleHost.Children.OfType<Border>()) b.Child = null;
        _bubbleHost.Children.Clear();
        foreach (Control c in new Control[] { _search, _list, _title, _status, _completeBox, _editor, _previewScroll, _htmlScroll, _codeScroll, _imageScroll, _info, _badge, _toggle, _bubbleHost, _bubbleBtn, _bubbleList, _metaCard, _mTags, _previewView, _htmlView })
            Unparent(c);
        var rootTxt = Ui.Txt(_v!.Root + (_v.IsObsidianVault ? "" : "  ·  sin .obsidian"), 10.5, Ui.Muted, wrap: false); rootTxt.TextTrimming = TextTrimming.CharacterEllipsis;
        var vname = Ui.Txt(Path.GetFileName(_v.Root.TrimEnd('\\', '/')), 15, Ui.Text, FontWeight.SemiBold, false); vname.TextTrimming = TextTrimming.CharacterEllipsis;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var logo = Ui.Icon("conocimientos.png", 30); logo.Margin = new Thickness(0, 0, 8, 0);
        var names = Ui.VStack(0, vname, rootTxt); Grid.SetColumn(names, 1);
        head.Children.Add(logo); head.Children.Add(names);

        // ── Izquierda (verde): directorio de la bóveda ──
        var listScroll = new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 8, 0, 0) };
        var leftGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        _search.Margin = new Thickness(0, 10, 0, 0);
        leftGrid.Children.Add(head); Grid.SetRow(_search, 1); leftGrid.Children.Add(_search); Grid.SetRow(listScroll, 2); leftGrid.Children.Add(listScroll);
        var left = new Border { Width = 270, Background = Ui.Surface, CornerRadius = new CornerRadius(16), Padding = new Thickness(12), Child = leftGrid };

        // ── Arriba (azul): herramientas para editar ──
        _btnRename = T("✎ Nombre", () => { if (_open != null) Overlays.Prompt("Nuevo nombre (puedes usar carpeta/Nombre)", _kind == FileKind.Markdown ? _open[..^3] : _open, "Renombrar", n => Rename(n)); });
        _btnTrash = T("Papelera", () => { if (_open != null) Overlays.Confirm("¿Mandar el archivo a la papelera?", $"«{_open}» se mueve a la carpeta .trash de tu bóveda (no se borra de verdad; Obsidian la muestra como papelera).", "A la papelera", () => TrashOpen()); }, "danger");
        _btnEdit = T("Editar", () => { SaveNow(); _preview = !_preview; ApplyMode(); });
        _btnExternal = T("Abrir fuera", () => { if (_v != null && _open != null) Shell.Open(_kind == FileKind.Html ? new Uri(_v.Full(_open)).AbsoluteUri : _v.Full(_open)); });
        var tools = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new Control[]
        {
            T("＋ Nota", () => Overlays.Prompt("Nombre de la nota nueva", "", "Crear", name => { try { var folder = _open != null ? (Path.GetDirectoryName(_open.Replace('/', Path.DirectorySeparatorChar)) ?? "").Replace('\\', '/') : ""; var n = _v!.Create(folder, name); Go(n.Rel); } catch (Exception e) { Notify(e.Message); } }), "primary"),
            _btnRename, _btnEdit, _btnExternal, _btnTrash,
            T("⟳", () => { SaveNow(); _v!.Rescan(); RebuildList(); RefreshLinks(); RefreshMeta(); }),
            T("Agente", () => AgentDialog(), _c.VaultAgentAccess ? "primary" : "tonal"),
            T("Cambiar de base", () => _c.CloseVault(), "text"),
        }) { b.Margin = new Thickness(0, 2, 6, 2); tools.Children.Add(b); }
        var toolsCard = new Border { Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(14), Padding = new Thickness(8, 4), Child = tools, VerticalAlignment = VerticalAlignment.Center };

        // ── Enlazador (bocadillo verde): a dónde enlaza este archivo ──
        _bubbleBtn.Flyout = _bubbleFlyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, Content = new Border { MaxWidth = 380, MaxHeight = 440, Child = new ScrollViewer { Content = _bubbleList } } };
        var bubble = new Border { Background = Ui.SurfaceTop, BorderBrush = Ui.Primary, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(18), Child = _bubbleBtn };
        var tail = new Avalonia.Controls.Shapes.Polygon { Points = new Points { new Point(0, 0), new Point(14, 0), new Point(0, 9) }, Fill = Ui.SurfaceTop, Stroke = Ui.Primary, StrokeThickness = 1.5, Margin = new Thickness(16, -1.5, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        _bubbleHost.Children.Add(bubble); _bubbleHost.Children.Add(tail);
        var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 10) };
        topRow.Children.Add(toolsCard); _bubbleHost.Margin = new Thickness(12, 0, 0, 0); Grid.SetColumn(_bubbleHost, 1); topRow.Children.Add(_bubbleHost);

        // ── Centro (negro): el archivo ──
        _btnEye = T("Ver", () => { SaveNow(); _preview = true; ApplyMode(); });
        _btnSrc = T("</>", () => { SaveNow(); _preview = false; ApplyMode(); });
        _btnEye.FontSize = 15; _btnSrc.FontFamily = Ui.Mono;
        _toggle.Children.Clear(); _toggle.Children.Add(_btnEye); _toggle.Children.Add(_btnSrc);
        var titles = Ui.VStack(0, _title, _status); titles.VerticalAlignment = VerticalAlignment.Center;
        var fh = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(12, 8, 12, 8) };
        fh.Children.Add(_badge); fh.Children.Add(_toggle); fh.Children.Add(titles);
        _previewScroll.Content = new Border { Padding = new Thickness(18), Child = _previewView };
        _htmlScroll.Content = _htmlView;
        var area = new Grid();
        foreach (Control c in new Control[] { _editor, _previewScroll, _htmlScroll, _codeScroll, _imageScroll, _info }) area.Children.Add(c);
        var fileGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        fileGrid.Children.Add(fh); Grid.SetRow(_completeBox, 1); fileGrid.Children.Add(_completeBox); Grid.SetRow(area, 2); fileGrid.Children.Add(area);
        var file = new Border { Background = Ui.Bg, BorderBrush = Ui.Border, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(14), ClipToBounds = true, Child = fileGrid };

        // ── Abajo a la derecha (amarillo): metadatos ──
        AutoCompleteBox Meta(string mark, string key)
        {
            var a = new AutoCompleteBox { MinimumPrefixLength = 0, Watermark = mark, Width = 160, FilterMode = AutoCompleteFilterMode.Contains, Background = Ui.Surface, Foreground = Ui.Text, BorderBrush = Ui.Border };
            a.GotFocus += (_, _) => { if (!_metaLoading) a.IsDropDownOpen = true; };
            a.LostFocus += (_, _) => SetMeta(key, (a.Text ?? "").Trim());
            a.KeyDown += (_, e) => { if (e.Key == Key.Enter) SetMeta(key, (a.Text ?? "").Trim()); };
            a.SelectionChanged += (_, _) => { if (!_metaLoading) Dispatcher.UIThread.Post(() => SetMeta(key, (a.Text ?? "").Trim())); };
            return a;
        }
        _mTema = Meta("p. ej. JIT de Ñ Web", "tema"); _mProyecto = Meta("p. ej. Ñ, Rubidium, Carros", "proyecto"); _mTipo = Meta("p. ej. Explicatorio", "tipo");
        Control Field(string label, Control c) { return Ui.VStack(2, Ui.Txt(label, 11.5, Ui.Muted, FontWeight.SemiBold, false), c); }
        var fields = Ui.HStack(10, Field("Tema", _mTema), Field("Proyecto", _mProyecto), Field("Tipo", _mTipo));
        _mTags.Margin = new Thickness(0, 6, 0, 0);
        _metaCard.Background = Ui.SurfaceHigh; _metaCard.BorderBrush = Ui.Border; _metaCard.BorderThickness = new Thickness(1); _metaCard.CornerRadius = new CornerRadius(14); _metaCard.Padding = new Thickness(12, 8);
        _metaCard.HorizontalAlignment = HorizontalAlignment.Right; _metaCard.Margin = new Thickness(0, 10, 0, 0);
        _metaCard.Child = Ui.VStack(0, fields, _mTags);

        var main = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Margin = new Thickness(14, 0, 0, 0) };
        main.Children.Add(topRow); Grid.SetRow(file, 1); main.Children.Add(file); Grid.SetRow(_metaCard, 2); main.Children.Add(_metaCard);
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(22, 16, 22, 16) };
        body.Children.Add(left); Grid.SetColumn(main, 1); body.Children.Add(main);
        return body;
    }

    private void ApplyMode()
    {
        _editor.IsVisible = _previewScroll.IsVisible = _htmlScroll.IsVisible = _codeScroll.IsVisible = _imageScroll.IsVisible = _info.IsVisible = false;
        if (_v == null) return;
        var ext = _open != null ? Path.GetExtension(_open) : "";
        var text = _editor.Text ?? "";
        switch (_kind)
        {
            case FileKind.Markdown:
                if (_preview && _open != null) { _previewScroll.IsVisible = true; _previewView.Md = NoteParser.ToPreviewMarkdown(BodyOnly(text), t => _v.Resolve(t, _open) != null); } else _editor.IsVisible = true;
                break;
            case FileKind.Html:
                if (_preview && _open != null) { _htmlScroll.IsVisible = true; _htmlView.BaseDir = Path.GetDirectoryName(_v.Full(_open)); _htmlView.Show(text); } else _editor.IsVisible = true;
                break;
            case FileKind.Code:
                if (_preview) { _codeScroll.Content = new Border { Padding = new Thickness(14), Child = Highlighter.Build(text, ext.Length > 0 ? ext : ".txt") }; _codeScroll.IsVisible = true; } else _editor.IsVisible = true;
                break;
            case FileKind.Text:
                if (_preview) { _codeScroll.Content = new Border { Padding = new Thickness(14), Child = new SelectableTextBlock { Text = text.Length > 400_000 ? text[..400_000] + "\n… (archivo largo: se muestra el principio)" : text, FontFamily = Ui.Mono, FontSize = 13, Foreground = Ui.Text, LineHeight = 20 } }; _codeScroll.IsVisible = true; } else _editor.IsVisible = true;
                break;
            case FileKind.Image: _imageScroll.IsVisible = true; break;
            default: _info.IsVisible = true; break;
        }
        bool formatted = FileKinds.HasFormatted(_kind), editable = _kind is FileKind.Markdown or FileKind.Html or FileKind.Code or FileKind.Text;
        _toggle.IsVisible = formatted;
        Ui.Style(_btnEye, formatted && _preview ? "primary" : "tonal"); Ui.Style(_btnSrc, formatted && !_preview ? "primary" : "tonal");
        _btnEdit.IsVisible = editable && !formatted; _btnEdit.Content = _preview ? "Editar" : "Ver";
        _btnExternal.IsVisible = _kind is FileKind.Html or FileKind.Image or FileKind.Binary;
        _btnExternal.Content = _kind == FileKind.Html ? "Abrir en el navegador" : "↗ Abrir con el sistema";
        _btnRename.IsVisible = _btnTrash.IsVisible = _open != null;
        if (!_preview || !(_kind is FileKind.Markdown)) _completeBox.IsVisible = false;
    }

    /// <summary>El texto sin su encabezado YAML (esos datos ya se ven en la tarjeta de metadatos).</summary>
    private static string BodyOnly(string text)
    {
        var t = text.Replace("\r\n", "\n");
        if (!t.StartsWith("---\n")) return text;
        int close = t.IndexOf("\n---", 3, StringComparison.Ordinal);
        if (close <= 3) return text;
        int end = t.IndexOf('\n', close + 1);
        return end < 0 ? "" : t[(end + 1)..];
    }

    // ── Directorio (árbol) ──
    private static readonly string[] SkipDirs = { ".obsidian", ".trash", ".git", "node_modules", ".wichi" };

    private void RebuildList()
    {
        if (_v == null) return;
        _list.Children.Clear();
        var q = (_search.Text ?? "").Trim();
        if (q.Length > 0)
        {
            var hits = _v.Search(q, 60);
            if (hits.Count == 0) _list.Children.Add(Ui.Txt("Nada coincide.", 13, Ui.Muted));
            foreach (var h in hits) _list.Children.Add(Row((h.Line > 0 ? h.Rel + ":" + h.Line : h.Rel), h.Line > 0 ? h.Snippet : null, h.Rel));
            return;
        }
        AddDir("", 0);
        if (_list.Children.Count == 0) _list.Children.Add(Ui.Txt("Carpeta vacía. Crea la primera nota con «＋ Nota».", 13, Ui.Muted));
    }

    private bool Ignored(string rel) => _ignore.Any(f => rel.Equals(f, StringComparison.OrdinalIgnoreCase) || rel.StartsWith(f + "/", StringComparison.OrdinalIgnoreCase));

    private void AddDir(string rel, int depth)
    {
        List<string> dirs, files;
        try
        {
            var dir = rel.Length == 0 ? _v!.Root : _v!.Full(rel);
            var di = new DirectoryInfo(dir);
            dirs = di.EnumerateDirectories().Where(d => !d.Name.StartsWith('.') && !SkipDirs.Contains(d.Name, StringComparer.OrdinalIgnoreCase) && (d.Attributes & FileAttributes.ReparsePoint) == 0).Select(d => d.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            files = di.EnumerateFiles().Where(f => !f.Name.StartsWith('.') && !f.Name.EndsWith(".wichi-tmp")).Select(f => f.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch { return; }
        int shown = 0;
        foreach (var d in dirs)
        {
            var childRel = rel.Length == 0 ? d : rel + "/" + d;
            if (Ignored(childRel)) continue;
            if (++shown > 400) break;
            bool open = _expanded.Contains(childRel);
            _list.Children.Add(TreeRow(depth, (open ? "▾  " : "▸  ") + d, () => { if (!_expanded.Remove(childRel)) _expanded.Add(childRel); RebuildList(); }, false));
            if (open) AddDir(childRel, depth + 1);
        }
        foreach (var f in files)
        {
            var fileRel = rel.Length == 0 ? f : rel + "/" + f;
            if (++shown > 400) { _list.Children.Add(Ui.Txt("   … hay más archivos en esta carpeta", 11.5, Ui.Muted)); break; }
            var kind = FileKinds.Of(Path.Combine(_v!.Root, fileRel.Replace('/', Path.DirectorySeparatorChar)));
            bool sel = fileRel.Equals(_open, StringComparison.OrdinalIgnoreCase);
            _list.Children.Add(TreeRow(depth, "     " + FileKinds.Icon(kind, f) + "  " + f, () => { SaveNow(); OpenNote(fileRel); RebuildList(); }, sel));
        }
    }

    private Control TreeRow(int depth, string text, Action click, bool sel)
    {
        var t = Ui.Txt(text, 13, Ui.Text, wrap: false); t.TextTrimming = TextTrimming.CharacterEllipsis;
        var b = new Border { Child = t, Padding = new Thickness(8 + depth * 14, 5, 8, 5), CornerRadius = new CornerRadius(9), Background = sel ? Ui.SurfaceTop : Ui.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) click(); };
        b.PointerEntered += (_, _) => { if (!sel) b.Background = Ui.SurfaceHigh; };
        b.PointerExited += (_, _) => { if (!sel) b.Background = Ui.Transparent; };
        return b;
    }

    private Control Row(string text, string? sub, string rel)
    {
        var sel = rel.Equals(_open, StringComparison.OrdinalIgnoreCase);
        var col = Ui.VStack(0, Ui.Txt(text, 13.5, Ui.Text, wrap: false));
        ((TextBlock)col.Children[0]).TextTrimming = TextTrimming.CharacterEllipsis;
        if (sub != null) { var s = Ui.Txt(sub, 11.5, Ui.Muted, wrap: false); s.TextTrimming = TextTrimming.CharacterEllipsis; col.Children.Add(s); }
        var b = new Border { Child = col, Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(10), Background = sel ? Ui.SurfaceTop : Ui.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        b.PointerPressed += (_, e) => { if (e.GetCurrentPoint(b).Properties.IsLeftButtonPressed) { SaveNow(); OpenNote(rel); RebuildList(); } };
        b.PointerEntered += (_, _) => { if (!sel) b.Background = Ui.SurfaceHigh; };
        b.PointerExited += (_, _) => { if (!sel) b.Background = Ui.Transparent; };
        return b;
    }

    /// <summary>Abre un archivo desde un enlace: despliega sus carpetas en el árbol y lo muestra.</summary>
    private void Go(string rel) { SaveNow(); OpenNote(rel); RebuildList(); }

    private void ExpandParents(string rel)
    {
        var parts = rel.Replace('\\', '/').Split('/'); var acc = "";
        for (int i = 0; i < parts.Length - 1; i++) { acc = acc.Length == 0 ? parts[i] : acc + "/" + parts[i]; _expanded.Add(acc); }
    }

    private void OpenNote(string? rel)
    {
        if (_v == null) return;
        _open = rel; _preview = true; _loading = true; _loadedText = ""; _editor.Text = ""; _status.Text = ""; _completeBox.IsVisible = false;
        _info.Children.Clear(); _imageScroll.Content = null;
        if (rel == null) { _kind = FileKind.Text; _title.Text = "Sin archivos"; ((TextBlock)_badge.Child!).Text = "—"; _editor.IsEnabled = false; _loading = false; ApplyMode(); RefreshLinks(); RefreshMeta(); return; }
        ExpandParents(rel);
        string full;
        try { full = _v.Full(rel); } catch (Exception e) { Notify(e.Message); _loading = false; return; }
        _kind = FileKinds.Of(full);
        _title.Text = rel; ((TextBlock)_badge.Child!).Text = FileKinds.Label(full);
        long size = 0; try { size = new FileInfo(full).Length; } catch { }
        if (_kind is FileKind.Markdown or FileKind.Html or FileKind.Code or FileKind.Text && size > 3_000_000) _kind = FileKind.Binary;
        _editor.IsEnabled = _kind is FileKind.Markdown or FileKind.Html or FileKind.Code or FileKind.Text;
        try
        {
            if (_editor.IsEnabled) { _loadedText = File.ReadAllText(full); _editor.Text = _loadedText; }
            else if (_kind == FileKind.Image) _imageScroll.Content = new Image { Source = new Bitmap(full), Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(16) };
        }
        catch (Exception e) { _kind = FileKind.Binary; _info.Children.Add(Ui.Txt("No pude abrir el archivo: " + e.Message, 13, Ui.Error)); }
        if (_kind == FileKind.Binary)
        {
            _info.Children.Add(Ui.Txt("Este archivo no se puede mostrar aquí", 16, Ui.Text, FontWeight.SemiBold));
            _info.Children.Add(Ui.Txt($"{Path.GetFileName(full)} · {(size >= 1048576 ? (size / 1048576.0).ToString("0.0") + " MB" : (size / 1024.0).ToString("0.0") + " KB")}", 13, Ui.Muted));
            _info.Children.Add(Ui.Btn("Abrir con el sistema", () => Shell.Open(full), "primary"));
        }
        _loading = false;
        ApplyMode(); RefreshLinks(); RefreshMeta();
    }

    private void SaveNow()
    {
        _save.Stop();
        if (_v == null || _open == null || _loading || !(_kind is FileKind.Markdown or FileKind.Html or FileKind.Code or FileKind.Text)) return;
        try
        {
            var text = _editor.Text ?? ""; var full = _v.Full(_open);
            if (File.Exists(full) && File.ReadAllText(full) == text) return;
            if (_kind == FileKind.Markdown) _v.Write(_open, text); else File.WriteAllText(full, text, new UTF8Encoding(false));
            _loadedText = text; _status.Foreground = Ui.Muted; _status.Text = "Guardado " + DateTime.Now.ToString("h:mm:ss tt", System.Globalization.CultureInfo.GetCultureInfo("es-CO")).Replace("AM", "a. m.").Replace("PM", "p. m.");
            RefreshLinks();
        }
        catch (Exception e) { _status.Foreground = Ui.Error; _status.Text = "No se pudo guardar: " + e.Message; }
    }

    // ── Enlazador: a dónde enlaza el archivo y quién enlaza a él (solo se ve si hay algo) ──
    private static readonly Regex HrefRx = new(@"(?:href|src)\s*=\s*[""']([^""'#?]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private Control LinkRow(string text, Action go, bool broken = false, string? sub = null, Action? create = null)
    {
        var t = Ui.Txt(text, 13, broken ? Ui.Error : Ui.Accent, wrap: false); t.TextTrimming = TextTrimming.CharacterEllipsis;
        var col = Ui.VStack(0, t);
        if (!string.IsNullOrEmpty(sub)) { var s = Ui.Txt(sub, 11.5, Ui.Muted, wrap: false); s.TextTrimming = TextTrimming.CharacterEllipsis; col.Children.Add(s); }
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }; grid.Children.Add(col);
        var b = new Border { Child = grid, Padding = new Thickness(8, 5), CornerRadius = new CornerRadius(8), Background = Ui.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        b.PointerPressed += (_, e) => { if (create != null && e.Source is Visual v && v is not TextBlock) return; _bubbleFlyout?.Hide(); go(); };
        b.PointerEntered += (_, _) => b.Background = Ui.SurfaceTop; b.PointerExited += (_, _) => b.Background = Ui.Transparent;
        return b;
    }

    private void RefreshLinks()
    {
        _bubbleList.Children.Clear();
        _bubbleHost.IsVisible = false;
        if (_v == null || _open == null || !(_kind is FileKind.Markdown or FileKind.Html)) return;
        Control Head(string t) { var x = Ui.Txt(t, 12, Ui.Muted, FontWeight.SemiBold); x.Margin = new Thickness(6, 8, 0, 2); return x; }
        var outs = new List<Control>(); int nOut = 0;
        if (_kind == FileKind.Markdown)
        {
            var seen = new HashSet<string>();
            foreach (var l in _v.Parsed(_open)?.Links ?? new List<NoteLink>())
            {
                if (l.Target.Length == 0) continue;
                var hit = _v.Resolve(l.Target, _open);
                if (!seen.Add(hit?.Rel ?? ("?" + l.Target.ToLowerInvariant()))) continue;
                nOut++;
                if (hit != null) { var rel = hit.Rel; outs.Add(LinkRow("→ " + hit.Name + (l.Heading != null ? " › " + l.Heading : ""), () => Go(rel), false, rel)); }
                else { var tg = l.Target; outs.Add(LinkRow("Enlace roto: " + tg + " (no existe)", () => CreateFromBroken(tg), true, "Pulsa para crearla")); }
            }
        }
        else
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dir = Path.GetDirectoryName(_v.Full(_open)) ?? _v.Root;
            foreach (Match m in HrefRx.Matches(_editor.Text ?? ""))
            {
                var h = m.Groups[1].Value.Trim(); if (h.Contains("://") || h.StartsWith("mailto:") || h.StartsWith("tel:") || h.StartsWith("data:")) continue;
                try
                {
                    var full = Path.GetFullPath(Path.Combine(dir, Uri.UnescapeDataString(h)));
                    var root = _v.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) continue;
                    var rel = Path.GetRelativePath(_v.Root, full).Replace('\\', '/');
                    if (!seen.Add(rel)) continue; nOut++;
                    outs.Add(LinkRow("→ " + Path.GetFileName(full), () => Go(rel), false, rel));
                }
                catch { }
            }
        }
        var back = _kind == FileKind.Markdown ? _v.Backlinks(_open) : new List<Backlink>();
        var ins = new List<Control>();
        foreach (var g in back.GroupBy(b => b.From))
        {
            var from = g.Key; var ctx = g.First().Context; if (ctx.Length > 100) ctx = ctx[..100] + "…";
            ins.Add(LinkRow("← " + Path.GetFileNameWithoutExtension(from), () => Go(from), false, ctx.Replace('\n', ' ')));
        }
        int total = nOut + ins.Count; if (total == 0) return;
        if (outs.Count > 0) { _bubbleList.Children.Add(Head("Este archivo enlaza a")); foreach (var o in outs) _bubbleList.Children.Add(o); }
        if (ins.Count > 0) { _bubbleList.Children.Add(Head("Enlazan a este archivo")); foreach (var o in ins) _bubbleList.Children.Add(o); }
        _bubbleBtn.Content = $"{total} enlace{(total == 1 ? "" : "s")}";
        _bubbleHost.IsVisible = true;
    }

    // ── Metadatos: Tema · Proyecto · Tipo (van en el encabezado YAML de la nota) ──
    private void RefreshMeta()
    {
        var md = _v != null && _open != null && _kind == FileKind.Markdown;
        _metaCard.IsVisible = md; if (!md) return;
        _metaLoading = true;
        try
        {
            var fm = _v!.Parsed(_open!)?.Frontmatter;
            string Get(string k) => fm != null && fm.TryGetValue(k, out var v) ? v.Trim().Trim('"', '\'') : "";
            string[] Distinct(string k) => _v.Notes.Select(n => _v.Parsed(n.Rel)?.Frontmatter).Where(f => f != null && f.TryGetValue(k, out var x) && x.Trim().Length > 0).Select(f => f![k].Trim().Trim('"', '\'')).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            _mTema.ItemsSource = Distinct("tema"); _mProyecto.ItemsSource = Distinct("proyecto"); _mTipo.ItemsSource = TiposBase.Concat(Distinct("tipo")).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            _mTema.Text = Get("tema"); _mProyecto.Text = Get("proyecto"); _mTipo.Text = Get("tipo");
            _mTags.Children.Clear();
            foreach (var t in _v.Parsed(_open!)?.Tags ?? new List<string>()) { var tag = t; var b = Ui.Btn("#" + t, () => { _search.Text = "#" + tag; }, "tonal"); b.Padding = new Thickness(8, 2); b.FontSize = 11.5; b.Margin = new Thickness(0, 0, 4, 2); _mTags.Children.Add(b); }
        }
        finally { _metaLoading = false; }
    }

    private void SetMeta(string key, string value)
    {
        if (_metaLoading || _loading || _v == null || _open == null || _kind != FileKind.Markdown) return;
        var fm = _v.Parsed(_open)?.Frontmatter; var cur = fm != null && fm.TryGetValue(key, out var c) ? c.Trim().Trim('"', '\'') : "";
        if (cur == value) return;
        var text = _editor.Text ?? ""; var nt = SetFrontmatter(text, key, value);
        if (nt == text) return;
        _editor.Text = nt; SaveNow(); ApplyMode();
    }

    /// <summary>Pone, cambia o quita una clave simple («tema: …») en el encabezado YAML de la nota, sin tocar el resto.</summary>
    public static string SetFrontmatter(string text, string key, string value)
    {
        bool crlf = text.Contains("\r\n"); var t = text.Replace("\r\n", "\n");
        string? line = value.Length == 0 ? null : key + ": " + (Regex.IsMatch(value, @"[:#\[\]{}&*!|>'""%@`]|^\s|\s$") ? "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"" : value);
        if (t.StartsWith("---\n") && t.IndexOf("\n---", 3, StringComparison.Ordinal) is int close && close > 3)
        {
            var block = t.Substring(4, Math.Max(0, close - 4)).Split('\n').ToList();
            int idx = block.FindIndex(l => Regex.IsMatch(l, "^" + Regex.Escape(key) + @"\s*:", RegexOptions.IgnoreCase));
            if (idx >= 0) { if (line == null) block.RemoveAt(idx); else block[idx] = line; } else if (line != null) block.Add(line);
            t = "---\n" + string.Join("\n", block) + t.Substring(close);
        }
        else if (line != null) t = "---\n" + line + "\n---\n" + t;
        return crlf ? t.Replace("\n", "\r\n") : t;
    }

    private void CreateFromBroken(string target)
    {
        if (_v == null) return;
        Overlays.Ask("¿Crear la nota?", $"No existe «{target}». Se crea una nota vacía con ese nombre y el enlace queda funcionando.", "Crear nota", () =>
        {
            try { SaveNow(); var folder = target.Contains('/') ? Path.GetDirectoryName(target.Replace('\\', '/'))?.Replace('\\', '/') ?? "" : ""; var n = _v.Create(folder, Path.GetFileName(target.Replace('\\', '/'))); Go(n.Rel); }
            catch (Exception e) { Notify(e.Message); }
        });
    }

    private bool OnLink(string url)
    {
        if (_v == null || _open == null) return false;
        if (url.StartsWith("wichi-nota:")) { var t = Uri.UnescapeDataString(url["wichi-nota:".Length..]); var hit = _v.Resolve(t, _open); if (hit != null) Go(hit.Rel); return true; }
        if (url.StartsWith("wichi-roto:")) { CreateFromBroken(Uri.UnescapeDataString(url["wichi-roto:".Length..])); return true; }
        return false;
    }

    /// <summary>Enlaces dentro de una página HTML: los que apuntan a otro archivo de la bóveda se abren aquí; los demás, fuera.</summary>
    private bool OnHtmlLink(string url)
    {
        if (_v == null || _open == null) return true;
        if (url.Contains("://") || url.StartsWith("mailto:") || url.StartsWith("tel:")) return false;
        if (url.StartsWith('#')) return true;
        try
        {
            var full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(_v.Full(_open))!, Uri.UnescapeDataString(url.Split('#', '?')[0])));
            var root = _v.Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full)) { Go(Path.GetRelativePath(_v.Root, full).Replace('\\', '/')); return true; }
        }
        catch { }
        return true;
    }

    private void Rename(string newName)
    {
        if (_v == null || _open == null) return;
        SaveNow();
        try
        {
            var newRel = newName.Replace('\\', '/').Trim('/');
            if (_kind == FileKind.Markdown)
            {
                if (!newRel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) newRel += ".md";
                var n = _v.Rename(_open, newRel, true);
                RebuildList(); OpenNote(newRel);
                Notify(n > 0 ? $"Renombrada. Se actualizaron los enlaces en {n} nota(s)." : "Renombrada.");
            }
            else
            {
                if (Path.GetExtension(newRel).Length == 0) newRel += Path.GetExtension(_open);
                var src = _v.Full(_open); var dst = _v.Full(newRel);
                if (File.Exists(dst) && !src.Equals(dst, StringComparison.OrdinalIgnoreCase)) throw new VaultException("Ya existe: " + newRel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!); File.Move(src, dst, true);
                RebuildList(); OpenNote(newRel); Notify("Renombrado.");
            }
        }
        catch (Exception e) { Notify(e.Message); }
    }

    private void TrashOpen()
    {
        if (_v == null || _open == null) return;
        try
        {
            _save.Stop(); var old = _open; var oldKind = _kind; _open = null;
            if (oldKind == FileKind.Markdown) _v.Trash(old);
            else
            {
                var src = _v.Full(old); var dest = Path.Combine(_v.Root, ".trash", old.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                if (File.Exists(dest)) dest = Path.Combine(Path.GetDirectoryName(dest)!, Path.GetFileNameWithoutExtension(dest) + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss") + Path.GetExtension(dest));
                File.Move(src, dest);
            }
            RebuildList(); OpenNote(_v.Notes.FirstOrDefault()?.Rel); RebuildList(); Notify("Enviado a la papelera de la bóveda (.trash).");
        }
        catch (Exception e) { Notify(e.Message); }
    }

    // ── Autocompletado de [[ ──
    private void UpdateComplete()
    {
        _complete.Children.Clear();
        if (_v == null) { _completeBox.IsVisible = false; return; }
        var text = _editor.Text ?? ""; int caret = Math.Min(_editor.CaretIndex, text.Length);
        int open = text.LastIndexOf("[[", Math.Max(0, caret - 1), StringComparison.Ordinal);
        if (caret == 0 || open < 0) { _completeBox.IsVisible = false; return; }
        var typed = text.Substring(open + 2, caret - (open + 2));
        if (typed.Contains(']') || typed.Contains('\n') || typed.Contains('#') || typed.Contains('|')) { _completeBox.IsVisible = false; return; }
        var items = _v.Notes.Where(n => typed.Length == 0 || n.Name.Contains(typed, StringComparison.OrdinalIgnoreCase)).Take(8).ToList();
        if (items.Count == 0) { _completeBox.IsVisible = false; return; }
        foreach (var n in items)
        {
            var name = n.Name;
            var b = Ui.Btn("[[" + name + "]]", () =>
            {
                var t = _editor.Text ?? ""; int c = Math.Min(_editor.CaretIndex, t.Length); int o = t.LastIndexOf("[[", Math.Max(0, c - 1), StringComparison.Ordinal); if (o < 0) return;
                var after = t.Substring(c); if (after.StartsWith("]]")) after = after[2..];
                var ins = name + "]]"; _editor.Text = t.Substring(0, o + 2) + ins + after; _editor.CaretIndex = o + 2 + ins.Length; _completeBox.IsVisible = false; _editor.Focus();
            }, "text");
            b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Padding = new Thickness(10, 4);
            _complete.Children.Add(b);
        }
        _completeBox.IsVisible = true;
    }

    // ── Conexión con el agente ──
    private void AgentDialog()
    {
        if (_v == null) return;
        Grid? layer = null;
        var on = _c.VaultAgentAccess;
        var propio = _c.StartMode == "propio";
        var dockerCmd = $"-v \"{_v.Root}:/workspace/boveda\"";
        var col = Ui.VStack(12,
            Ui.Txt("El agente y tu base de conocimiento", 18, Ui.Text, FontWeight.SemiBold),
            Ui.Txt(on ? "El agente TIENE acceso a esta base." : "Ahora el agente NO tiene acceso a esta base.", 14, on ? Ui.Green : Ui.Muted, FontWeight.SemiBold),
            Ui.Txt("Para que el agente lea y escriba tus notas, la base debe estar en su carpeta de trabajo y debe saber cómo se usa (enlaces [[…]], no tocar .obsidian, no borrar sin confirmar). Al darle acceso, Wichi añade a tu base un archivo AGENTS.md (una sección marcada, que se puede quitar) y dos comandos en .opencode\\commands: /nota y /buscar-en-mi-base. No cambia ninguna de tus notas, y nada sale de este equipo.", 13, Ui.Muted));
        if (propio)
            col.Children.Add(Ui.Txt("Modo «Sin Docker»: la carpeta de trabajo del agente pasa a ser SOLO esta base (el agente no verá otras carpetas). Para que se aplique, apaga y vuelve a encender Wichinion en «Mi PC». Wichinion no permite carpetas extra por ahora.", 13, Ui.Muted));
        else
        {
            col.Children.Add(Ui.Txt("Modo «Con Docker»: Wichi no recrea tu contenedor. Para que el agente vea la base hay que montarla al crear el contenedor, añadiendo esto a su comando (por ejemplo en crear-contenedor.ps1):", 13, Ui.Muted));
            col.Children.Add(new SelectableTextBlock { Text = dockerCmd, FontFamily = Ui.Mono, FontSize = 12.5, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap });
            col.Children.Add(Ui.Btn("Copiar", () => Cb.Set(dockerCmd), "tonal"));
            col.Children.Add(Ui.Txt("Dentro del contenedor la base queda en /workspace/boveda.", 12.5, Ui.Muted));
        }
        col.Children.Add(Overlays.Buttons(
            Ui.Btn("Cerrar", () => Overlays.Close(layer!), "text"),
            on ? Ui.Btn("Quitar acceso", () => { _c.SetVaultAgent(false); Overlays.Close(layer!); Notify("Acceso del agente quitado (se retiró de la base lo que puso Wichi)."); Build(); }, "danger")
               : Ui.Btn("Dar acceso al agente", () => { _c.SetVaultAgent(true); Overlays.Close(layer!); Notify(propio ? "Acceso dado. Apaga y enciende Wichinion para que use la base." : "Base preparada para el agente (AGENTS.md y comandos). Falta montarla en el contenedor."); Build(); }, "primary")));
        layer = Overlays.Show(col, 600);
    }
}
