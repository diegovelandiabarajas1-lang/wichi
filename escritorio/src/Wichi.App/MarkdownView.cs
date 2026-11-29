using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Pinta Markdown (código, títulos, listas, citas, tablas, negrita, cursiva, enlaces). Se actualiza en directo mientras llega el texto.</summary>
public sealed class MarkdownView : UserControl
{
    public static readonly StyledProperty<string> MdProperty = AvaloniaProperty.Register<MarkdownView, string>(nameof(Md), "");
    public string Md { get => GetValue(MdProperty); set => SetValue(MdProperty, value); }

    /// <summary>Quien use la vista puede capturar los clics en enlaces propios (p. ej. «wichi-nota:»). Si devuelve true, no se abre nada fuera.</summary>
    public static Func<string, bool>? LinkHandler { get; set; }

    private bool _scheduled;
    private readonly StackPanel _root = new() { Spacing = 10 };
    private const double Body = 15.5;

    public MarkdownView()
    {
        Content = _root;
        MdProperty.Changed.AddClassHandler<MarkdownView>((v, _) => v.Schedule());
    }

    private void Schedule()
    {
        if (_scheduled) return;
        _scheduled = true;
        Dispatcher.UIThread.Post(() => { _scheduled = false; Render(); }, DispatcherPriority.Background);
    }

    private void Render()
    {
        _root.Children.Clear();
        foreach (var b in MarkdownParser.Parse(Md)) _root.Children.Add(Block(b));
    }

    private static SelectableTextBlock Rich(List<InlineSpan> spans, double size = Body, FontWeight? weight = null, IBrush? fg = null)
    {
        var t = new SelectableTextBlock { FontSize = size, Foreground = fg ?? Ui.Text, TextWrapping = TextWrapping.Wrap, LineHeight = size * 1.6 };
        if (weight != null) t.FontWeight = weight.Value;
        foreach (var s in spans)
        {
            switch (s.Kind)
            {
                case InlineKind.Bold: t.Inlines!.Add(new Run(s.Text) { FontWeight = FontWeight.Bold }); break;
                case InlineKind.Italic: t.Inlines!.Add(new Run(s.Text) { FontStyle = FontStyle.Italic }); break;
                case InlineKind.Strike: t.Inlines!.Add(new Run(s.Text) { TextDecorations = TextDecorations.Strikethrough }); break;
                case InlineKind.Code: t.Inlines!.Add(new Run(" " + s.Text + " ") { FontFamily = Ui.Mono, FontSize = size - 1.5, Background = Ui.SurfaceTop }); break;
                case InlineKind.Link: t.Inlines!.Add(new Run(s.Text) { Foreground = Ui.Accent, TextDecorations = TextDecorations.Underline }); break;
                default: t.Inlines!.Add(new Run(s.Text)); break;
            }
        }
        return t;
    }

    private static Control WithLinks(List<InlineSpan> spans, Control text)
    {
        var links = spans.Where(s => s.Kind == InlineKind.Link && !string.IsNullOrEmpty(s.Url)).ToList();
        if (links.Count == 0) return text;
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var l in links)
        {
            var url = l.Url!;
            var label = url.StartsWith("wichi-nota:") ? "Nota: " + Uri.UnescapeDataString(url["wichi-nota:".Length..]) : url.StartsWith("wichi-roto:") ? "Enlace roto: " + Uri.UnescapeDataString(url["wichi-roto:".Length..]) + " (no existe)" : "" + (url.Length > 48 ? url[..48] + "…" : url);
            var b = Ui.Btn(label, () => { if (LinkHandler?.Invoke(url) != true && !url.StartsWith("wichi-")) Shell.Open(url); }, "text");
            b.Padding = new Thickness(6, 2); b.FontSize = 12;
            row.Children.Add(b);
        }
        return Ui.VStack(2, text, row);
    }

    private static Control Block(MdBlock b)
    {
        switch (b)
        {
            case MdParagraph p: return WithLinks(p.Spans, Rich(p.Spans));
            case MdHeading h:
                return new Border { Padding = new Thickness(0, 8, 0, 0), Child = Rich(h.Spans, h.Level switch { 1 => 26, 2 => 21, _ => 17.5 }, FontWeight.SemiBold) };
            case MdBullet bl:
                {
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("26,*"), Margin = new Thickness(bl.Indent * 6 + 4, 0, 0, 0) };
                    g.Children.Add(Ui.Txt(bl.Indent >= 2 ? "◦" : "•", Body, Ui.Muted));
                    var t = WithLinks(bl.Spans, Rich(bl.Spans)); Grid.SetColumn(t, 1); g.Children.Add(t);
                    return g;
                }
            case MdOrdered o:
                {
                    var g = new Grid { ColumnDefinitions = new ColumnDefinitions("32,*"), Margin = new Thickness(o.Indent * 6 + 4, 0, 0, 0) };
                    g.Children.Add(Ui.Txt(o.Number + ".", Body, Ui.Muted));
                    var t = WithLinks(o.Spans, Rich(o.Spans)); Grid.SetColumn(t, 1); g.Children.Add(t);
                    return g;
                }
            case MdQuote q:
                return new Border
                {
                    BorderBrush = Ui.SurfaceTop, BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(12, 2, 0, 2),
                    Child = Rich(q.Spans, Body, null, Ui.Muted),
                };
            case MdRule: return new Border { Height = 1, Background = Ui.Border, Margin = new Thickness(0, 6) };
            case MdCode c: return CodeBlock(c);
            case MdTable t: return Table(t);
        }
        return new Border();
    }

    private static Control CodeBlock(MdCode c)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(14, 8, 8, 0) };
        header.Children.Add(Ui.Txt(c.Language, 12, Ui.Muted));
        var copy = Ui.Btn("Copiar", () => Cb.Set(c.Code), "text");
        copy.Padding = new Thickness(8, 2); copy.FontSize = 12;
        Grid.SetColumn(copy, 1); header.Children.Add(copy);
        var code = new SelectableTextBlock { Text = c.Code, FontFamily = Ui.Mono, FontSize = 13, Foreground = Ui.Text, TextWrapping = TextWrapping.NoWrap, LineHeight = 20 };
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = new Border { Padding = new Thickness(14, 6, 14, 14), Child = code },
        };
        return new Border { Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(14), Child = Ui.VStack(0, header, scroll) };
    }

    private static Control Table(MdTable t)
    {
        int cols = t.Rows.Max(r => r.Count);
        var g = new Grid();
        for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto) { MinWidth = 70 });
        for (int r = 0; r < t.Rows.Count; r++)
        {
            g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (int c = 0; c < cols; c++)
            {
                var spans = c < t.Rows[r].Count ? t.Rows[r][c] : new List<InlineSpan>();
                var cell = new Border
                {
                    Padding = new Thickness(12, 8),
                    Background = r == 0 ? Ui.SurfaceTop : r % 2 == 0 ? Ui.Surface : Ui.Transparent,
                    BorderBrush = Ui.Border, BorderThickness = new Thickness(0, 0, c < cols - 1 ? 1 : 0, r < t.Rows.Count - 1 ? 1 : 0),
                    Child = Rich(spans, 13.5, r == 0 ? FontWeight.Bold : FontWeight.Normal),
                };
                Grid.SetRow(cell, r); Grid.SetColumn(cell, c); g.Children.Add(cell);
            }
        }
        return new Border
        {
            BorderBrush = Ui.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), ClipToBounds = true,
            Child = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, Content = g },
        };
    }
}
