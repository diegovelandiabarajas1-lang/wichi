using System.Net;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Wichi.App;

/// <summary>Muestra un archivo HTML «como web» sin navegador embebido (así funciona igual en Windows y macOS): títulos, párrafos, listas, tablas, código, enlaces e imágenes locales.
/// No ejecuta JavaScript ni aplica CSS; para ver la página completa está el botón «Abrir en el navegador».</summary>
public sealed class HtmlView : UserControl
{
    /// <summary>Carpeta del archivo (para imágenes relativas).</summary>
    public string? BaseDir { get; set; }
    /// <summary>Se llama al pulsar un enlace; devuelve true si ya lo atendió.</summary>
    public Func<string, bool>? OnLink { get; set; }

    private static readonly Regex Tok = new(@"<!--[\s\S]*?-->|<script[\s\S]*?</script\s*>|<style[\s\S]*?</style\s*>|<head[\s\S]*?</head\s*>|<(/?)([A-Za-z][A-Za-z0-9]*)([^>]*)>|[^<]+|<", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Attr = new(@"([A-Za-z_:][\w:.-]*)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.Compiled);

    public void Show(string html)
    {
        var root = new StackPanel { Spacing = 8, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        Build(html, root);
        Content = new Border { Padding = new Thickness(18), Child = root };
    }

    private void Build(string html, StackPanel root)
    {
        var containers = new Stack<StackPanel>(); containers.Push(root);
        var inl = new List<Inline>();
        int bold = 0, italic = 0, code = 0, heading = 0, pre = 0, listDepth = 0; string? href = null; var linkText = new System.Text.StringBuilder();
        var listKinds = new Stack<(bool ordered, int n)>();
        var preText = new System.Text.StringBuilder();
        List<Border>? rowCells = null; StackPanel? cell = null;
        void Add(Control c) { (cell ?? containers.Peek()).Children.Add(c); }

        void Flush()
        {
            while (inl.Count > 0 && inl[0] is Run r0 && string.IsNullOrWhiteSpace(r0.Text)) inl.RemoveAt(0);
            if (inl.Count == 0) return;
            double size = heading switch { 1 => 28, 2 => 24, 3 => 20, 4 => 18, 5 => 16, 6 => 15, _ => 15 };
            var tb = new SelectableTextBlock { FontSize = size, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.55, FontWeight = heading > 0 ? FontWeight.SemiBold : FontWeight.Normal };
            if (heading > 0) tb.Margin = new Thickness(0, heading <= 2 ? 10 : 4, 0, 0);
            if (listDepth > 0) tb.Margin = new Thickness(18 * listDepth, 0, 0, 0);
            foreach (var i in inl) tb.Inlines!.Add(i);
            inl.Clear(); Add(tb);
        }
        void Text(string t)
        {
            t = WebUtility.HtmlDecode(Regex.Replace(t, @"\s+", " "));
            if (t.Length == 0) return;
            if (href != null) { linkText.Append(t); return; }
            var r = new Run(t);
            if (bold > 0 || heading > 0) r.FontWeight = FontWeight.Bold;
            if (italic > 0) r.FontStyle = FontStyle.Italic;
            if (code > 0) { r.FontFamily = Ui.Mono; r.Background = Ui.SurfaceTop; r.FontSize = 13.5; }
            inl.Add(r);
        }

        foreach (Match m in Tok.Matches(html))
        {
            var v = m.Value;
            if (v.StartsWith("<!--") || v.StartsWith("<script", StringComparison.OrdinalIgnoreCase) || v.StartsWith("<style", StringComparison.OrdinalIgnoreCase) || v.StartsWith("<head", StringComparison.OrdinalIgnoreCase)) continue;
            if (!m.Groups[2].Success)
            {
                if (v == "<") continue;
                if (pre > 0) preText.Append(WebUtility.HtmlDecode(v)); else Text(v);
                continue;
            }
            bool close = m.Groups[1].Value == "/"; var tag = m.Groups[2].Value.ToLowerInvariant(); var attrs = m.Groups[3].Value;
            if (pre > 0 && !(close && tag == "pre")) { if (tag == "br") preText.Append('\n'); continue; }
            switch (tag)
            {
                case "b": case "strong": bold += close ? -1 : 1; if (bold < 0) bold = 0; break;
                case "i": case "em": italic += close ? -1 : 1; if (italic < 0) italic = 0; break;
                case "code": case "kbd": case "samp": code += close ? -1 : 1; if (code < 0) code = 0; break;
                case "a":
                    if (!close) { var h = GetAttr(attrs, "href"); if (h != null) { href = h; linkText.Clear(); } }
                    else if (href != null)
                    {
                        var url = href; var label = linkText.Length > 0 ? linkText.ToString() : url; href = null; linkText.Clear();
                        var b = new Button { Content = label, Background = Ui.Transparent, Foreground = Ui.Accent, Padding = new Thickness(0), BorderThickness = new Thickness(0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand), FontSize = 15 };
                        b.Click += (_, _) => { if (OnLink?.Invoke(url) != true) Shell.Open(url); };
                        inl.Add(new InlineUIContainer(b));
                    }
                    break;
                case "br": inl.Add(new LineBreak()); break;
                case "hr": Flush(); Add(new Border { Height = 1, Background = Ui.Border, Margin = new Thickness(0, 6) }); break;
                case "h1": case "h2": case "h3": case "h4": case "h5": case "h6":
                    Flush(); heading = close ? 0 : tag[1] - '0'; break;
                case "ul": case "ol":
                    Flush();
                    if (!close) { listKinds.Push((tag == "ol", 0)); listDepth++; }
                    else if (listKinds.Count > 0) { listKinds.Pop(); listDepth = Math.Max(0, listDepth - 1); }
                    break;
                case "li":
                    Flush();
                    if (!close)
                    {
                        string mark = "•  ";
                        if (listKinds.Count > 0) { var (ord, n) = listKinds.Pop(); n++; listKinds.Push((ord, n)); if (ord) mark = n + ".  "; }
                        inl.Add(new Run(mark) { Foreground = Ui.Muted });
                    }
                    break;
                case "blockquote":
                    Flush();
                    if (!close) { var q = new StackPanel { Spacing = 6 }; Add(new Border { BorderBrush = Ui.Border, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(12, 2, 0, 2), Child = q }); containers.Push(q); }
                    else if (containers.Count > 1) containers.Pop();
                    break;
                case "pre":
                    Flush();
                    if (!close) { pre++; preText.Clear(); }
                    else if (pre > 0)
                    {
                        pre = 0;
                        var t = new SelectableTextBlock { Text = preText.ToString().Trim('\n'), FontFamily = Ui.Mono, FontSize = 13, Foreground = Ui.Text };
                        Add(new Border { Background = Ui.Surface, CornerRadius = new CornerRadius(10), Padding = new Thickness(12), Child = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = t } });
                        preText.Clear();
                    }
                    break;
                case "img":
                    {
                        Flush(); var src = GetAttr(attrs, "src") ?? ""; var alt = WebUtility.HtmlDecode(GetAttr(attrs, "alt") ?? "");
                        var img = LoadLocal(src);
                        if (img != null) Add(new Image { Source = img, MaxWidth = 720, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left });
                        else Add(Ui.Txt("[imagen] " + (alt.Length > 0 ? alt : src), 13, Ui.Muted));
                        break;
                    }
                case "table":
                    Flush();
                    if (!close) { var tp = new StackPanel { Spacing = 2 }; Add(new Border { BorderBrush = Ui.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = tp }); containers.Push(tp); }
                    else if (containers.Count > 1) containers.Pop();
                    break;
                case "tr":
                    Flush();
                    if (!close) rowCells = new List<Border>();
                    else if (rowCells != null && rowCells.Count > 0)
                    {
                        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", rowCells.Select(_ => "*"))) };
                        for (int i = 0; i < rowCells.Count; i++) { Grid.SetColumn(rowCells[i], i); g.Children.Add(rowCells[i]); }
                        containers.Peek().Children.Add(g); rowCells = null;
                    }
                    break;
                case "td": case "th":
                    Flush();
                    if (!close) { cell = new StackPanel { Spacing = 2 }; if (tag == "th") bold++; }
                    else if (cell != null)
                    {
                        if (tag == "th") bold = Math.Max(0, bold - 1);
                        var done = cell; cell = null; rowCells?.Add(new Border { Padding = new Thickness(8, 4), BorderBrush = Ui.Border, BorderThickness = new Thickness(0, 0, 1, 1), Child = done });
                    }
                    break;
                case "p": case "div": case "section": case "article": case "header": case "footer": case "main": case "nav": case "aside": case "figure": case "figcaption": case "dd": case "dt": case "details": case "summary":
                    Flush(); break;
            }
        }
        Flush();
    }

    private static string? GetAttr(string attrs, string name)
    {
        foreach (Match m in Attr.Matches(attrs))
            if (m.Groups[1].Value.Equals(name, StringComparison.OrdinalIgnoreCase)) return WebUtility.HtmlDecode(m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value);
        return null;
    }

    private Bitmap? LoadLocal(string src)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(src) || src.StartsWith("http", StringComparison.OrdinalIgnoreCase) || src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) || BaseDir == null) return null;
            var p = Path.GetFullPath(Path.Combine(BaseDir, Uri.UnescapeDataString(src.Split('?', '#')[0])));
            return File.Exists(p) && new FileInfo(p).Length < 20_000_000 ? new Bitmap(p) : null;
        }
        catch { return null; }
    }
}
