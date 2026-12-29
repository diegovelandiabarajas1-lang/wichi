using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>Aviso emergente de novedades al abrir la app: hasta 10 versiones nuevas (de la más nueva a la más vieja) desde la última
/// vez que la persona abrió Wichi, con sus notas en Markdown. Usa el mismo mecanismo de overlay que el resto de la app (Overlays.Show).</summary>
public static class NovedadesOverlay
{
    private static bool _mostrado;

    /// <summary>Se llama una sola vez, después de que la ventana principal ya está lista. No bloquea el arranque (corre en segundo
    /// plano) y solo muestra algo si de verdad hay versiones nuevas que contar; si la consulta a GitHub falla, no pasa nada.</summary>
    public static async void MostrarSiHayAsync(AppController c)
    {
        if (_mostrado) return;
        _mostrado = true;
        NovedadesParaMostrar? datos;
        try { datos = await Novedades.QueMostrarAlAbrirAsync(c.Prefs); }
        catch { return; }
        if (datos == null || datos.Releases.Count == 0) return;
        Mostrar(c, datos);
    }

    private static void Mostrar(AppController c, NovedadesParaMostrar datos)
    {
        var lista = Ui.VStack(18);
        foreach (var r in datos.Releases) lista.Children.Add(Item(r));
        if (datos.MasAntiguas > 0)
            lista.Children.Add(Ui.Txt($"Y {datos.MasAntiguas} versión(es) más; ve el historial completo en Actualizaciones.", 13, Ui.Muted));

        var scroll = new ScrollViewer { Content = lista, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Grid? layer = null;
        var header = Ui.HStack(10, Icons.Make("campana", 24, Ui.Primary), Ui.Txt("Novedades de Wichi", 18, Ui.Text, FontWeight.SemiBold));
        var card = Ui.VStack(14, header, scroll,
            Overlays.Buttons(Ui.Btn("Cerrar", () => { Novedades.MarcarVista(c.Prefs); if (layer != null) Overlays.Close(layer); }, "primary")));
        layer = Overlays.Show(card, 560);
    }

    private static Control Item(ReleaseNote r)
    {
        var fecha = r.Published == DateTimeOffset.MinValue ? "" : r.Published.ToLocalTime().ToString("yyyy-MM-dd");
        var titulo = Ui.Txt("Versión " + r.Version + (fecha.Length > 0 ? "  ·  " + fecha : ""), 15, Ui.Text, FontWeight.SemiBold);
        var md = new MarkdownView { Md = r.Notes.Length > 0 ? r.Notes : "_(sin notas)_" };
        return Ui.VStack(6, titulo, md);
    }
}
