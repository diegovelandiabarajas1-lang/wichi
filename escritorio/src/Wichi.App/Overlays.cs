using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Ventanas emergentes dentro de la ventana principal (cuadro de texto, confirmación, QR).</summary>
public static class Overlays
{
    public static Grid? Host;

    public static Grid Show(Control card, double width = 440)
    {
        var layer = new Grid { Background = new SolidColorBrush(Color.Parse("#B0000000")) };
        var wrap = new Border
        {
            Background = Ui.SurfaceHigh, CornerRadius = new CornerRadius(22), Padding = new Thickness(24), Width = width,
            BorderBrush = Ui.Border, BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = card,
        };
        layer.Children.Add(wrap);
        Host?.Children.Add(layer);
        return layer;
    }

    public static void Close(Grid layer) => Host?.Children.Remove(layer);

    public static void Prompt(string title, string initial, string ok, Action<string> onOk)
    {
        Grid? layer = null;
        var box = Ui.Input(""); box.Text = initial;
        Action accept = () => { var v = (box.Text ?? "").Trim(); Close(layer!); if (v.Length > 0) onOk(v); };
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) accept(); if (e.Key == Avalonia.Input.Key.Escape) Close(layer!); };
        layer = Show(Ui.VStack(14, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), box,
            Buttons(Ui.Btn("Cancelar", () => Close(layer!), "text"), Ui.Btn(ok, accept, "primary"))));
        box.Focus(); box.SelectAll();
    }

    /// <summary>Pregunta antes de algo que descarga o instala (usa espacio en disco). Botón principal verde.</summary>
    public static void Ask(string title, string body, string ok, Action onOk)
    {
        Grid? layer = null;
        layer = Show(Theme_VStack(title, body, Buttons(Ui.Btn("Cancelar", () => Close(layer!), "text"), Ui.Btn(ok, () => { Close(layer!); onOk(); }, "primary"))));
    }

    private static Control Theme_VStack(string title, string body, Control buttons) =>
        Ui.VStack(14, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 14, Ui.Muted), buttons);

    public static void Confirm(string title, string body, string ok, Action onOk)
    {
        Grid? layer = null;
        layer = Show(Ui.VStack(14, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 14, Ui.Muted),
            Buttons(Ui.Btn("Cancelar", () => Close(layer!), "text"), Ui.Btn(ok, () => { Close(layer!); onOk(); }, "danger"))));
    }

    /// <summary>Como Confirm, pero también avisa cuando se cancela (para deshacer algo que se dejó a medias).</summary>
    public static Grid Decide(string title, string body, string ok, Action onOk, Action onCancel, string kind = "primary")
    {
        Grid? layer = null;
        layer = Show(Ui.VStack(14, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 14, Ui.Muted),
            Buttons(Ui.Btn("Cancelar", () => { Close(layer!); onCancel(); }, "text"), Ui.Btn(ok, () => { Close(layer!); onOk(); }, kind))));
        return layer;
    }

    public static Grid Info(string title, string body, string ok = "Cerrar", Action? onClose = null)
    {
        Grid? layer = null;
        layer = Show(Ui.VStack(14, Ui.Txt(title, 18, Ui.Text, FontWeight.SemiBold), Ui.Txt(body, 14, Ui.Muted),
            Buttons(Ui.Btn(ok, () => { Close(layer!); onClose?.Invoke(); }, "primary"))));
        return layer;
    }

    public static void ShowQr(Server s)
    {
        Grid? layer = null;
        var link = ServerStore.Link(s);
        var bmp = Qr.Make(link);
        var img = new Image { Source = bmp, Width = 280, Height = 280, HorizontalAlignment = HorizontalAlignment.Center };
        var holder = new Border { Background = Brushes.White, Padding = new Thickness(10), CornerRadius = new CornerRadius(12), HorizontalAlignment = HorizontalAlignment.Center, Child = img };
        layer = Show(Ui.VStack(12,
            Ui.Txt("Conectar otro dispositivo", 18, Ui.Text, FontWeight.SemiBold),
            Ui.Txt($"Escanea este código con la app móvil de Wichi, o copia el enlace y pégalo en la app de PC. Incluye la contraseña de «{s.Name}»: muéstralo solo a quien deba conectarse.", 13, Ui.Muted),
            holder,
            Buttons(Ui.Btn("Copiar enlace", () => Cb.Set(link)), Ui.Btn("Cerrar", () => Close(layer!), "primary"))), 420);
    }

    public static Control Buttons(params Control[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var i in items) p.Children.Add(i);
        return p;
    }
}
