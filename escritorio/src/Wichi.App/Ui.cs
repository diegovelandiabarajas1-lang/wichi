using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Wichi.App;

/// <summary>Colores y constructores de controles (tema negro grisáceo, como la app móvil).</summary>
public static class Ui
{
    public static readonly IBrush Bg = new SolidColorBrush(Color.Parse("#0E1013"));
    public static readonly IBrush Side = new SolidColorBrush(Color.Parse("#121519"));
    public static readonly IBrush Surface = new SolidColorBrush(Color.Parse("#171A1F"));
    public static readonly IBrush SurfaceHigh = new SolidColorBrush(Color.Parse("#1F2329"));
    public static readonly IBrush SurfaceTop = new SolidColorBrush(Color.Parse("#2A2F36"));
    public static readonly IBrush Border = new SolidColorBrush(Color.Parse("#2A2F36"));
    public static readonly IBrush Text = new SolidColorBrush(Color.Parse("#E6E8EB"));
    public static readonly IBrush Muted = new SolidColorBrush(Color.Parse("#9AA0A6"));
    public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#8AB4F8"));
    public static readonly IBrush Green = new SolidColorBrush(Color.Parse("#81C995"));
    public static readonly IBrush Error = new SolidColorBrush(Color.Parse("#F28B82"));
    public static readonly IBrush ErrorBg = new SolidColorBrush(Color.Parse("#3A1F20"));
    public static readonly IBrush Primary = new SolidColorBrush(Color.Parse("#2FBF4A"));
    public static readonly IBrush OnPrimary = new SolidColorBrush(Color.Parse("#06210D"));
    public static readonly IBrush Transparent = Brushes.Transparent;
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    private static Avalonia.Media.Imaging.Bitmap? _logoW;
    /// <summary>El logo «W» de Wichi.</summary>
    public static Image LogoW(double size) => new()
    {
        Source = _logoW ??= new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/wichi-w.png"))),
        Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Left,
    };

    /// <summary>Icono de la carpeta Assets (PNG con fondo transparente) a ese tamaño.</summary>
    public static Image Icon(string asset, double size) => new()
    {
        Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/" + asset))),
        Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>Título de pantalla con su icono a la izquierda.</summary>
    public static Control TitleWithIcon(string asset, string text) => HStack(12, Icon(asset, 48), Txt(text, 26, Text, FontWeight.Light, false));

    public static TextBlock Txt(string text, double size = 14, IBrush? fg = null, FontWeight weight = FontWeight.Normal, bool wrap = true) => new()
    {
        Text = text, FontSize = size, Foreground = fg ?? Text, FontWeight = weight,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
    };

    public static Border Card(Control child, IBrush? bg = null, double radius = 16, Thickness? pad = null, IBrush? border = null) => new()
    {
        Child = child, Background = bg ?? SurfaceHigh, CornerRadius = new CornerRadius(radius),
        Padding = pad ?? new Thickness(14), BorderBrush = border, BorderThickness = border != null ? new Thickness(1) : new Thickness(0),
    };

    /// <summary>Botón con un icono vectorial delante del texto (icono y texto toman el color del botón). Con texto vacío, solo el icono.</summary>
    public static Button BtnIcon(string icon, string text, Action onClick, string kind = "tonal", double size = 15)
    {
        var b = Btn("", onClick, kind);
        var ic = Icons.Make(icon, size, Brushes.Gray);
        var fila = HStack(text.Length > 0 ? 8 : 0, ic);
        if (ic is Avalonia.Controls.Shapes.Path p) p.Bind(Avalonia.Controls.Shapes.Shape.FillProperty, b.GetObservable(TemplatedControl.ForegroundProperty));
        if (text.Length > 0)
        {
            var t = Txt(text, 13.5, null, FontWeight.Normal, false);
            t.Bind(TextBlock.ForegroundProperty, b.GetObservable(TemplatedControl.ForegroundProperty));
            fila.Children.Add(t);
        }
        b.Content = fila;
        return b;
    }

    /// <summary>Botón plano. kind: "primary" (verde), "tonal" (gris), "text" (sin fondo), "danger".</summary>
    public static Button Btn(string text, Action onClick, string kind = "tonal", double? width = null)
    {
        var b = new Button
        {
            Content = text, CornerRadius = new CornerRadius(20), Padding = new Thickness(16, 8), Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalContentAlignment = HorizontalAlignment.Center, FontSize = 13.5,
        };
        if (width != null) b.Width = width.Value;
        Style(b, kind);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static void Style(Button b, string kind)
    {
        switch (kind)
        {
            case "primary": b.Background = Primary; b.Foreground = OnPrimary; b.FontWeight = FontWeight.SemiBold; break;
            case "danger": b.Background = ErrorBg; b.Foreground = Error; break;
            case "text": b.Background = Transparent; b.Foreground = Accent; break;
            default: b.Background = SurfaceTop; b.Foreground = Text; break;
        }
    }

    public static TextBox Input(string watermark, bool password = false, bool multiline = false) => new()
    {
        Watermark = watermark, PasswordChar = password ? '•' : '\0', AcceptsReturn = multiline,
        TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
        Background = Surface, Foreground = Text, BorderBrush = Border, CornerRadius = new CornerRadius(12),
        Padding = new Thickness(12, 10), MinHeight = 40,
    };

    public static StackPanel VStack(double spacing = 8, params Control[] children)
    {
        var s = new StackPanel { Spacing = spacing };
        foreach (var c in children) s.Children.Add(c);
        return s;
    }

    public static StackPanel HStack(double spacing = 8, params Control[] children)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
        foreach (var c in children) s.Children.Add(c);
        return s;
    }

    /// <summary>Contenedor centrado de ancho máximo (para pantallas de formulario).</summary>
    public static Control Centered(Control child, double max = 640)
    {
        child.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = new Border { MaxWidth = max, Padding = new Thickness(28, 28), Child = child, HorizontalAlignment = HorizontalAlignment.Center },
        };
    }

    public static string DayGroup(long ms)
    {
        var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime.Date;
        var today = DateTime.Now.Date;
        if (d >= today) return "Hoy";
        if (d >= today.AddDays(-1)) return "Ayer";
        if (d >= today.AddDays(-7)) return "Últimos 7 días";
        return "Anteriores";
    }

    public static readonly string[] DayOrder = { "Hoy", "Ayer", "Últimos 7 días", "Anteriores" };
}
