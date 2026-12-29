using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Gráfica de barras apiladas (entrada / salida / razonamiento) dibujada a mano.</summary>
public sealed class StackedBars : Control
{
    private static readonly IBrush CIn = new SolidColorBrush(Color.Parse("#4DAAFC"));
    private static readonly IBrush COut = new SolidColorBrush(Color.Parse("#81C995"));
    private static readonly IBrush CRea = new SolidColorBrush(Color.Parse("#FDD663"));
    private readonly List<UsagePeriod> _data;

    public StackedBars(List<UsagePeriod> data) { _data = data; Height = 170; MinWidth = 300; }

    private static FormattedText Fmt(string s, double size, IBrush b) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default), size, b);

    public override void Render(DrawingContext ctx)
    {
        double W = Bounds.Width, baseY = Bounds.Height - 22, top = 16;
        if (_data.Count == 0 || W <= 0) return;
        long max = Math.Max(1, _data.Max(d => d.T.Total));
        double slot = W / _data.Count, bw = Math.Min(40, slot * 0.62), avail = baseY - top - 14;
        ctx.DrawLine(new Pen(Ui.Border, 1), new Point(0, baseY), new Point(W, baseY));
        for (int k = 0; k < _data.Count; k++)
        {
            var d = _data[k]; var t = d.T;
            double x = k * slot + (slot - bw) / 2, y = baseY;
            void Seg(long v, IBrush br)
            {
                double h = v / (double)max * avail;
                if (h <= 0) return;
                y -= h;
                ctx.DrawRectangle(br, null, new Rect(x, y, bw, h), 2, 2);
            }
            Seg(t.I, CIn); Seg(t.O, COut); Seg(t.R, CRea);
            if (t.Total > 0)
            {
                var v = Fmt(UsageLedger.Fmt(t.Total), 10.5, Ui.Text);
                ctx.DrawText(v, new Point(x + bw / 2 - v.Width / 2, y - v.Height - 2));
            }
            var l = Fmt(d.Label, 10.5, Ui.Muted);
            ctx.DrawText(l, new Point(x + bw / 2 - l.Width / 2, baseY + 4));
        }
    }
}

/// <summary>Pantalla «Consumo de tokens»: tarjetas semana / mes / año, gráficas, tablas por modelo y por servidor.</summary>
public sealed class UsageView : UserControl
{
    private readonly AppController _c;
    private readonly Border _host = new();

    public UsageView(AppController c)
    {
        _c = c;
        Content = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = _host };
        Action refresh = () => Dispatcher.UIThread.Post(Rebuild);
        AttachedToVisualTree += (_, _) => c.Usage.Changed += refresh;
        DetachedFromVisualTree += (_, _) => c.Usage.Changed -= refresh;
        Rebuild();
    }

    private static Control Card(string title, string sub, UsageTotals t)
    {
        var col = Ui.VStack(2,
            Ui.Txt(title, 13, Ui.Muted),
            Ui.Txt(UsageLedger.Fmt(t.Total), 30, Ui.Text, FontWeight.SemiBold, false),
            Ui.Txt(sub, 12, Ui.Muted),
            Ui.Txt($"↓ {UsageLedger.Fmt(t.I)} entrada · ↑ {UsageLedger.Fmt(t.O)} salida" + (t.R > 0 ? $" · {UsageLedger.Fmt(t.R)} razonamiento" : ""), 12.5, Ui.Text));
        if (t.Cr > 0 || t.Cw > 0) col.Children.Add(Ui.Txt($"caché: {UsageLedger.Fmt(t.Cr)} leída · {UsageLedger.Fmt(t.Cw)} escrita", 12.5, Ui.Muted));
        if (t.C > 0) col.Children.Add(Ui.Txt($"≈ US$ {t.C.ToString("0.00", CultureInfo.InvariantCulture)}", 12.5, Ui.Muted));
        return Ui.Card(col, Ui.SurfaceHigh, 16, new Thickness(16, 14));
    }

    private static Control Legend() => Ui.HStack(16,
        Dot("#4DAAFC", "entrada"), Dot("#81C995", "salida"), Dot("#FDD663", "razonamiento"));

    private static Control Dot(string color, string text) => Ui.HStack(5,
        new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.Parse(color)), VerticalAlignment = VerticalAlignment.Center },
        Ui.Txt(text, 12, Ui.Muted, wrap: false));

    private static Control Chart(string title, List<UsagePeriod> data) =>
        Ui.VStack(6, Ui.Txt(title, 15, Ui.Text, FontWeight.SemiBold), Ui.Card(new StackedBars(data), Ui.Surface, 14, new Thickness(12, 10, 12, 6)));

    private static Control Table(List<(string Name, UsageTotals T)> rows, string head)
    {
        if (rows.Count == 0) return Ui.Txt("Sin datos en este período.", 13, Ui.Muted);
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto,Auto,Auto") };
        string[] heads = { head, "Mensajes", "Entrada", "Salida", "Razonamiento", "Total" };
        int row = 0;
        void Add(int col, string s, bool bold = false, IBrush? fg = null)
        {
            var t = Ui.Txt(s, 12.5, fg ?? Ui.Text, bold ? FontWeight.SemiBold : FontWeight.Normal, false);
            t.Margin = new Thickness(col == 0 ? 0 : 14, 5, 0, 5);
            t.HorizontalAlignment = col == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            if (col == 0) t.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetRow(t, row); Grid.SetColumn(t, col); g.Children.Add(t);
        }
        g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (int i = 0; i < heads.Length; i++) Add(i, heads[i], false, Ui.Muted);
        foreach (var (name, t) in rows)
        {
            row++; g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Add(0, name); Add(1, t.N.ToString()); Add(2, UsageLedger.Fmt(t.I)); Add(3, UsageLedger.Fmt(t.O)); Add(4, UsageLedger.Fmt(t.R)); Add(5, UsageLedger.Fmt(t.Total), true);
        }
        return Ui.Card(g, Ui.Surface, 14, new Thickness(14, 6));
    }

    private void Rebuild()
    {
        var u = _c.Usage;
        var sem = u.Range(UsageLedger.Kind.Semana); var mes = u.Range(UsageLedger.Kind.Mes); var anio = u.Range(UsageLedger.Kind.Anio);
        var mesTxt = new CultureInfo("es-CO").DateTimeFormat.GetMonthName(DateTime.Now.Month) + " " + DateTime.Now.Year;
        var cards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        int ci = 0;
        foreach (var (t, s, tot) in new[]
        {
            ("Esta semana", "lunes a domingo", u.Between(sem.From, sem.To)),
            ("Este mes", mesTxt, u.Between(mes.From, mes.To)),
            ("Este año", DateTime.Now.Year.ToString(), u.Between(anio.From, anio.To)),
        })
        {
            var cd = Card(t, s, tot); cd.Margin = new Thickness(0, 0, ci < 2 ? 10 : 0, 0); Grid.SetColumn(cd, ci++); cards.Children.Add(cd);
        }

        var status = u.Scanning ? "Leyendo conversaciones… (se actualiza solo)" : "";
        var statusTxt = Ui.Txt(status, 12.5, Ui.Accent);
        var note = Ui.Txt($"{u.Count} mensajes del agente registrados en este PC. Los servidores gratuitos como Cowork borran sus datos al reiniciar; por eso el historial se guarda aquí.", 13, Ui.Muted);

        var update = Ui.Btn("Actualizar", () => _ = _c.RescanUsageAsync(), "primary");
        var clear = Ui.Btn("Borrar historial", () => Overlays.Confirm("¿Borrar el historial de consumo?", "Se borra el libro de consumo de este PC. Las conversaciones no se tocan, pero el conteo vuelve a empezar desde lo que el servidor aún guarde.", "Borrar", () => _c.Usage.Clear()), "danger");

        _host.Padding = new Thickness(28, 24);
        _host.MaxWidth = 980;
        _host.HorizontalAlignment = HorizontalAlignment.Center;
        _host.Child = Ui.VStack(16,
            Ui.HStack(12, new Image { Source = new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Wichi/Assets/consumo.png"))), Width = 34, Height = 34, VerticalAlignment = VerticalAlignment.Center }, Ui.Txt("Consumo de tokens", 26, Ui.Text, FontWeight.Light)),
            note, statusTxt,
            Ui.HStack(8, update, clear),
            cards,
            Legend(),
            Chart("Semanas (últimas 12, desde el lunes que se indica)", u.Series(UsageLedger.Kind.Semana, 12)),
            Chart("Meses (últimos 12)", u.Series(UsageLedger.Kind.Mes, 12)),
            Chart("Años", u.Series(UsageLedger.Kind.Anio, 4)),
            Ui.VStack(6, Ui.Txt("Este mes por modelo", 15, Ui.Text, FontWeight.SemiBold), Table(u.ByModel(mes.From, mes.To), "Modelo")),
            Ui.VStack(6, Ui.Txt("Este año por servidor", 15, Ui.Text, FontWeight.SemiBold), Table(u.ByServer(anio.From, anio.To), "Servidor")));
    }
}
