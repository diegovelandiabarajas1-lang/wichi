using System.ComponentModel;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Wichi.Core;

namespace Wichi.App;

/// <summary>
/// Pantalla «Proyectos»: la base para RETOMAR el trabajo (estado, pendientes, decisiones, bitácora y avisos de salud de cada proyecto).
/// Los datos viven en el servidor (carpeta «Wichi-Proyectos», una bóveda de Obsidian con git); aquí solo se ven y se pueden crear/deshacer.
/// </summary>
public sealed class ProyectosView : UserControl
{
    private readonly AppController _c;
    private readonly Border _host = new();
    private string? _sel;
    private JsonObject? _det;
    private string _msg = "";
    private readonly TextBox _nombre = Ui.Input("Nombre del proyecto");
    private readonly TextBox _objetivo = Ui.Input("Objetivo (una frase)");
    private readonly TextBox _carpeta = Ui.Input("Carpeta del código (opcional, p. ej. /workspace/mi-app)");

    public ProyectosView(AppController c)
    {
        _c = c;
        Content = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = _host };
        PropertyChangedEventHandler h = (_, e) => { if (e.PropertyName == nameof(AppController.ProyectosInfo)) Dispatcher.UIThread.Post(Rebuild); };
        AttachedToVisualTree += (_, _) => c.PropertyChanged += h;
        DetachedFromVisualTree += (_, _) => c.PropertyChanged -= h;
        Rebuild();
    }

    private static string EstadoIcono(string e) => e switch { "activo" => "activo", "pausado" => "en pausa", "bloqueado" => "bloqueado", "terminado" => "✓", _ => "•" };

    private async void Abrir(string nombre)
    {
        _sel = nombre; _det = await _c.ProyectoDetalleAsync(nombre);
        Dispatcher.UIThread.Post(Rebuild);
    }

    private async void Crear()
    {
        var n = _nombre.Text?.Trim() ?? "";
        if (n.Length == 0) { _msg = "Escribe un nombre para el proyecto."; Rebuild(); return; }
        _msg = await _c.CrearProyectoAsync(n, _objetivo.Text?.Trim() ?? "", _carpeta.Text?.Trim() ?? "");
        _nombre.Text = ""; _objetivo.Text = ""; _carpeta.Text = "";
        await _c.LoadProyectosAsync();
    }

    private void Rebuild()
    {
        var info = _c.ProyectosInfo;
        var col = Ui.VStack(14);
        col.Children.Add(Ui.Txt("Proyectos", 26, Ui.Text, FontWeight.Light, false));
        col.Children.Add(Ui.Txt("La memoria de tus proyectos: en un chat nuevo, escribe «/retomar <nombre>» y Wichi continúa donde quedaron, sin que le expliques nada. Al terminar una sesión, «/cerrar <nombre>» deja el traspaso (qué se hizo, con qué evidencia, qué NO se verificó y el siguiente paso). Son archivos Markdown (puedes abrirlos con Obsidian) con git: cada cambio de Wichi se puede deshacer.", 13, Ui.Muted));

        var acciones = Ui.HStack(8, Ui.Btn("Actualizar", () => _ = _c.LoadProyectosAsync(), "tonal"));
        if (info != null && info.Bool("existe"))
            acciones.Children.Add(Ui.Btn("Deshacer el último cambio de Wichi", () => Overlays.Confirm("¿Deshacer el último cambio?", "Se revierte el último cambio que Wichi hizo en la base de proyectos (queda como un commit nuevo, no se pierde nada).", "Sí, deshacer", async () => { _msg = await _c.DeshacerBaseAsync(); await _c.LoadProyectosAsync(); }), "text"));
        col.Children.Add(acciones);
        if (_msg.Length > 0) col.Children.Add(Ui.Txt(_msg, 13, Ui.Accent));

        if (info == null) { col.Children.Add(Ui.Txt("Cargando… (si no aparece nada, este servidor puede ser anterior a Wichinion 0.5.4)", 13, Ui.Muted)); _host.Child = col; Layout(col); return; }

        // crear
        col.Children.Add(Ui.Card(Ui.VStack(8, Ui.Txt("Nuevo proyecto", 15, Ui.Text, FontWeight.SemiBold), _nombre, _objetivo, _carpeta, Ui.Btn("Crear", Crear, "primary")), Ui.SurfaceHigh, 16, new Thickness(16, 14)));

        var lista = info.Arr("proyectos");
        if (lista.Count == 0) col.Children.Add(Ui.Txt(info.Bool("existe") ? "Todavía no hay proyectos." : "La base aún no existe: se crea con tu primer proyecto.", 13, Ui.Muted));
        foreach (var p in lista)
        {
            var nombre = p.Str("nombre");
            var sub = $"{EstadoIcono(p.Str("estado"))} {p.Str("estado")} · v{(p.Str("version").Length > 0 ? p.Str("version") : "—")} · {p.Long("pendientes")} pendiente(s) · actualizado {p.Str("actualizado")}";
            var card = Ui.Card(Ui.VStack(2, Ui.Txt(nombre, 15, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(sub, 12, Ui.Muted), Ui.Txt(p.Str("siguiente_paso").Length > 0 ? "Siguiente: " + p.Str("siguiente_paso") : "Sin siguiente paso guardado", 12.5, Ui.Text)),
                nombre == _sel ? Ui.SurfaceTop : Ui.Surface, 14, new Thickness(14, 10));
            card.Cursor = new Cursor(StandardCursorType.Hand);
            card.PointerPressed += (_, _) => Abrir(nombre);
            col.Children.Add(card);
        }

        if (_sel != null && _det != null && _det.Str("nombre") == _sel) col.Children.Add(Detalle(_det));

        var salud = info.Arr("salud");
        col.Children.Add(Ui.Txt("Salud de la base", 15, Ui.Text, FontWeight.SemiBold));
        if (salud.Count == 0) col.Children.Add(Ui.Txt("✔ Sin avisos: los estados están al día y no hay enlaces rotos.", 13, Ui.Muted));
        foreach (var s in salud) col.Children.Add(Ui.Txt($"{(s.Str("nivel") == "error" ? "error" : "aviso")} {(s.Str("proyecto").Length > 0 ? s.Str("proyecto") + ": " : "")}{s.Str("mensaje")}", 12.5, Ui.Text));

        var hist = info.Arr("historial");
        if (hist.Count > 0)
        {
            col.Children.Add(Ui.Txt("Últimos cambios en la base", 15, Ui.Text, FontWeight.SemiBold));
            foreach (var h in hist) col.Children.Add(Ui.Txt($"{h.Str("fecha")}  {h.Str("mensaje")}", 12, Ui.Muted, wrap: false));
        }
        col.Children.Add(Ui.Txt("Carpeta de la base: " + info.Str("raiz") + " (dentro del servidor).", 12, Ui.Muted));
        _host.Padding = new Thickness(28, 24);
        _host.MaxWidth = 900;
        _host.HorizontalAlignment = HorizontalAlignment.Center;
        _host.Child = col;
    }

    private static void Layout(Control c) { }

    private static Control Detalle(JsonObject d)
    {
        var e = d.Obj("estado");
        var col = Ui.VStack(8, Ui.Txt("Detalle de «" + d.Str("nombre") + "»", 16, Ui.Text, FontWeight.SemiBold));
        col.Children.Add(Ui.Txt($"Estado: {e.Str("estado")} · versión {(e.Str("version").Length > 0 ? e.Str("version") : "—")} · actualizado {e.Str("actualizado")}" + (e.Str("carpeta").Length > 0 ? " · código en " + e.Str("carpeta") : ""), 12.5, Ui.Muted));
        col.Children.Add(Ui.Txt("Siguiente paso: " + (e.Str("siguiente_paso").Length > 0 ? e.Str("siguiente_paso") : "(ninguno)"), 13.5, Ui.Text));
        if (e.Str("verificar").Length > 0) col.Children.Add(Ui.Txt("Cómo se verifica: " + e.Str("verificar"), 12.5, Ui.Muted));
        var nv = e.Arr("no_verificado");
        if (nv.Count > 0) { col.Children.Add(Ui.Txt("Quedó SIN verificar", 13, Ui.Text, FontWeight.SemiBold)); foreach (var x in nv) col.Children.Add(Ui.Txt("• " + x, 12.5, Ui.Text)); }
        var bl = e.Arr("bloqueos");
        if (bl.Count > 0) { col.Children.Add(Ui.Txt("Bloqueos", 13, Ui.Text, FontWeight.SemiBold)); foreach (var x in bl) col.Children.Add(Ui.Txt("• " + x, 12.5, Ui.Text)); }
        col.Children.Add(Ui.Txt("Pendientes", 13, Ui.Text, FontWeight.SemiBold));
        var ps = d.Arr("pendientes");
        if (ps.Count == 0) col.Children.Add(Ui.Txt("(ninguno)", 12.5, Ui.Muted));
        foreach (var p in ps) col.Children.Add(Ui.Txt($"{(p.Bool("hecho") ? "hecho" : "pendiente")} ({p.Str("id")}) {p.Str("texto")}", 12.5, p.Bool("hecho") ? Ui.Muted : Ui.Text));
        var ds = d.Arr("decisiones");
        if (ds.Count > 0) { col.Children.Add(Ui.Txt("Decisiones tomadas", 13, Ui.Text, FontWeight.SemiBold)); foreach (var x in ds) col.Children.Add(Ui.Txt($"• {x.Str("titulo")}: {x.Str("decision")}", 12.5, Ui.Text)); }
        var bs = d.Arr("bitacoras");
        if (bs.Count > 0) { col.Children.Add(Ui.Txt("Última bitácora", 13, Ui.Text, FontWeight.SemiBold)); foreach (var b in bs) col.Children.Add(Ui.Txt(b.Str("fecha") + "\n" + b.Str("texto"), 12, Ui.Muted)); }
        col.Children.Add(Ui.Txt("Para continuar en un chat nuevo: «/retomar " + d.Str("nombre") + "»", 12.5, Ui.Accent));
        return Ui.Card(col, Ui.SurfaceHigh, 16, new Thickness(16, 14));
    }
}
