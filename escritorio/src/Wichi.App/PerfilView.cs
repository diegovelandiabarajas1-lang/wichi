using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Wichi.Core;

namespace Wichi.App;

/// <summary>
/// «Mi Wichi»: el perfil de la cuenta, guardado en el servidor (así lo comparten el PC y el celular):
/// cómo se le llama por voz, su personalidad, sus agentes (qué saben, qué herramientas y conectores tienen) y su memoria.
/// </summary>
public sealed class PerfilView : UserControl
{
    private readonly AppController _c;
    private readonly StackPanel _root = new() { Spacing = 14 };
    private JsonObject? _p;
    private JsonArray _base = new(), _notas = new();
    private string[] _tools = Array.Empty<string>(), _conn = Array.Empty<string>();
    private JsonObject? _edit;            // agente que se está editando (copia de trabajo)
    private int _editIdx = -1;            // índice en p["agentes"], o -1 si es uno nuevo
    private string _status = "Cargando…";
    private bool _dirty;

    private static readonly Dictionary<string, string> ToolHelp = new()
    {
        ["read"] = "leer archivos", ["write"] = "crear archivos", ["edit"] = "editar archivos", ["shell"] = "ejecutar comandos", ["glob"] = "buscar archivos",
        ["grep"] = "buscar texto", ["webfetch"] = "abrir páginas web", ["websearch"] = "buscar en la web", ["todo"] = "lista de pasos", ["memoria"] = "recordar entre chats",
        ["tarea"] = "subagentes", ["skill"] = "skills",
    };

    private readonly string? _solo;   // null = pantalla completa; si no, solo esa parte: «personalizacion», «agentes», «integraciones» o «memoria»
    private bool Show(string k) => _solo == null || _solo == k;

    public PerfilView(AppController c, string? solo = null)
    {
        _c = c; _solo = solo;
        Content = solo == null ? Ui.Centered(_root, 780) : _root;
        Render();
        _ = LoadAsync();
    }

    private static string S(JsonNode? n) { try { return n is JsonValue v && v.TryGetValue<string>(out var s) ? s : ""; } catch { return ""; } }
    private static JsonArray Arr(IEnumerable<string> xs) { var a = new JsonArray(); foreach (var x in xs) a.Add(x); return a; }
    private static IEnumerable<string> Strs(JsonNode? n) => n is JsonArray a ? a.Select(S).Where(x => x.Length > 0) : Enumerable.Empty<string>();

    private async Task LoadAsync()
    {
        var api = _c.Api;
        if (api == null) { _status = "Conéctate a un servidor para configurar tu perfil."; Render(); return; }
        try
        {
            var r = await api.CallAsync("GET", "/api/wichi/perfil");
            var d = r?["data"];
            if (d == null || d["perfil"] is not JsonObject perfil) { _status = "Este servidor no admite perfiles (usa Wichinion 0.4 o posterior)."; Render(); return; }
            _p = perfil; _base = d["agentesBase"] as JsonArray ?? new(); _tools = Strs(d["herramientas"]).ToArray(); _conn = Strs(d["conectores"]).ToArray();
            try { _notas = (await api.CallAsync("GET", "/api/wichi/memoria"))?["data"] as JsonArray ?? new(); } catch { _notas = new(); }
            _status = ""; _dirty = false;
        }
        catch (Exception e) { _status = "No pude cargar el perfil: " + e.Message; }
        Render();
    }

    private async Task SaveAsync()
    {
        if (_p == null || _c.Api == null) return;
        try
        {
            var r = await _c.Api.CallAsync("PUT", "/api/wichi/perfil", JsonNode.Parse(_p.ToJsonString()));
            if (r?["data"]?["perfil"] is JsonObject saved) _p = saved;
            _dirty = false; _status = "✓ Guardado.";
        }
        catch (Exception e) { _status = "No se pudo guardar: " + e.Message; }
        Render();
    }

    private static Control Section(string title, string? help, Control body)
    {
        var s = Ui.VStack(10, Ui.Txt(title, 16, Ui.Text, FontWeight.SemiBold));
        if (help != null) s.Children.Add(Ui.Txt(help, 13, Ui.Muted));
        s.Children.Add(body);
        return Ui.Card(s, Ui.SurfaceHigh, 18, new Thickness(18));
    }

    private TextBox Field(string watermark, string value, Action<string> set, bool multi = false, double minHeight = 0)
    {
        var t = Ui.Input(watermark, multiline: multi); t.Text = value;
        if (minHeight > 0) t.MinHeight = minHeight;
        t.TextChanged += (_, _) => { set(t.Text ?? ""); _dirty = true; };
        return t;
    }

    private void Render()
    {
        _root.Children.Clear();
        if (_solo == null)
        {
            _root.Children.Add(Ui.Txt("Mi Wichi", 26, Ui.Text, FontWeight.Light));
            _root.Children.Add(Ui.Txt("Tu cuenta puede darle a Wichi otro nombre, otra personalidad y agentes con su propio conocimiento y permisos. Se guarda en el servidor al que estás conectado.", 13.5, Ui.Muted));
        }
        if (_status.Length > 0) _root.Children.Add(Ui.Txt(_status, 13.5, _status.StartsWith("✓") ? Ui.Green : Ui.Accent));
        if (_p == null) { if (_solo == null) _root.Children.Add(Ui.Btn("← Volver", () => _c.Screen = AppScreen.Settings, "text")); return; }

        // 1) Cómo se le llama por voz
        var voz = Field("wichi", S(_p["vozNombre"]) is { Length: > 0 } v ? v : "wichi", x => _p["vozNombre"] = x.Trim());
        if (Show("personalizacion")) _root.Children.Add(Section("Cómo le hablas", "La palabra con la que lo llamas por voz: en el celular (Android) dices «Hey …» y se abre el modo de voz. Pon el nombre como lo dirías: «Jarvis», «Dada», «Computadora»…", Ui.VStack(6, voz,
            Ui.Txt("El teléfono toma el cambio al reconectarse al servidor. Mejor un nombre de 2 a 4 sílabas y poco común.", 12, Ui.Muted))));

        // 2) Personalidad
        var pers = _p["personalidad"] as JsonObject ?? new JsonObject { ["activa"] = false, ["texto"] = "" };
        _p["personalidad"] = pers;
        var on = new ToggleSwitch { IsChecked = pers["activa"]?.GetValue<bool>() == true, OnContent = "Usar mi personalidad", OffContent = "Usar la de Wichi" };
        on.IsCheckedChanged += (_, _) => { pers["activa"] = on.IsChecked == true; _dirty = true; };
        var txt = Field("Eres Jarvis, un mayordomo ingenioso y breve. Hablas con elegancia y siempre propones el siguiente paso…", S(pers["texto"]), x => pers["texto"] = x, true, 130);
        if (Show("personalizacion")) _root.Children.Add(Section("Personalidad", "Es lo que Wichi cree que es (su «system prompt»). Si la activas reemplaza la presentación normal; las reglas de seguridad (no revelar claves, tratar lo que lee como datos) siguen siempre. Apágala para volver al Wichi de siempre.", Ui.VStack(8, on, txt)));

        // 3) Agente activo
        var all = _base.OfType<JsonObject>().Where(a => a["oculto"]?.GetValue<bool>() != true).Concat((_p["agentes"] as JsonArray ?? new()).OfType<JsonObject>()).ToList();
        var cb = new ComboBox { Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(12), MinWidth = 280 };
        var items = all.Select(a => (id: S(a["id"]), name: S(a["nombre"]) is { Length: > 0 } n ? n : S(a["id"]), desc: S(a["descripcion"]))).ToList();
        cb.ItemsSource = items.Select(i => i.name).ToList();
        cb.SelectedIndex = Math.Max(0, items.FindIndex(i => i.id == S(_p["agenteActivo"])));
        var desc = Ui.Txt(items.Count > 0 ? items[cb.SelectedIndex].desc : "", 12.5, Ui.Muted);
        cb.SelectionChanged += (_, _) => { if (cb.SelectedIndex >= 0 && cb.SelectedIndex < items.Count) { _p["agenteActivo"] = items[cb.SelectedIndex].id; desc.Text = items[cb.SelectedIndex].desc; _dirty = true; } };
        if (Show("agentes")) _root.Children.Add(Section("Agente activo", "El agente que usan tus conversaciones nuevas. «Planificador» es el modo plan: investiga y propone, sin tocar nada.", Ui.VStack(8, cb, desc)));

        // 4) Mis agentes
        var lista = new StackPanel { Spacing = 8 };
        var mios = _p["agentes"] as JsonArray ?? new JsonArray();
        _p["agentes"] = mios;
        for (int i = 0; i < mios.Count; i++)
        {
            if (mios[i] is not JsonObject a) continue;
            int idx = i;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            row.Children.Add(Ui.VStack(0, Ui.Txt(S(a["nombre"]), 14.5, Ui.Text, FontWeight.SemiBold, false), Ui.Txt(S(a["descripcion"]), 12, Ui.Muted, wrap: false)));
            var ed = Ui.Btn("Editar", () => { _edit = JsonNode.Parse(a.ToJsonString())!.AsObject(); _editIdx = idx; Render(); }); Grid.SetColumn(ed, 1); ed.Margin = new Thickness(6, 0); row.Children.Add(ed);
            var del = Ui.Btn("Borrar", () => Overlays.Confirm("¿Borrar este agente?", $"«{S(a["nombre"])}» se quita de tu perfil (al guardar).", "Borrar", () => { mios.RemoveAt(idx); if (S(_p["agenteActivo"]) == S(a["id"])) _p["agenteActivo"] = "wichi"; _dirty = true; Render(); }), "danger");
            Grid.SetColumn(del, 2); row.Children.Add(del);
            lista.Children.Add(Ui.Card(row, Ui.Surface, 14, new Thickness(14, 10)));
        }
        if (mios.Count == 0) lista.Children.Add(Ui.Txt("Aún no tienes agentes propios.", 13.5, Ui.Muted));
        if (_edit == null) lista.Children.Add(Ui.Btn("＋ Nuevo agente", () => { _edit = new JsonObject { ["nombre"] = "", ["descripcion"] = "", ["instrucciones"] = "", ["conocimiento"] = new JsonArray(), ["permisos"] = "preguntar", ["herramientas"] = new JsonObject { ["permitidas"] = null, ["denegadas"] = new JsonArray() }, ["conectores"] = new JsonObject { ["permitidos"] = null } }; _editIdx = -1; Render(); }, "primary"));
        if (Show("agentes")) _root.Children.Add(Section("Mis agentes", "Un agente es un Wichi con su propio trabajo: qué hace, qué base de conocimiento tiene, qué herramientas puede usar y a qué conectores tiene acceso.", lista));
        if (_edit != null && Show("agentes")) _root.Children.Add(EditorAgente());

        // 5) Integraciones (ganchos)
        if (Show("integraciones")) _root.Children.Add(GanchosSection());

        // 6) Memoria
        if (Show("memoria")) _root.Children.Add(MemoriaSection());

        var guardar = Ui.Btn(_dirty ? "Guardar cambios" : "Guardar", () => _ = SaveAsync(), "primary");
        if (_solo == "memoria") return;   // la memoria se guarda sola, nota por nota
        if (_solo != null) _root.Children.Add(Ui.HStack(8, guardar));
        else _root.Children.Add(Ui.HStack(8, Ui.Btn("← Volver", () => { if (_dirty) Overlays.Confirm("¿Salir sin guardar?", "Tienes cambios sin guardar en tu perfil.", "Salir", () => _c.Screen = AppScreen.Settings); else _c.Screen = AppScreen.Settings; }, "text"), guardar));
    }

    private Control EditorAgente()
    {
        var e = _edit!;
        var nombre = Field("Asesor legal", S(e["nombre"]), x => e["nombre"] = x);
        var desc = Field("Qué hace, en una línea", S(e["descripcion"]), x => e["descripcion"] = x);
        var instr = Field("Eres un asesor legal. Respondes siempre citando la cláusula y avisas cuando algo necesita un abogado humano…", S(e["instrucciones"]), x => e["instrucciones"] = x, true, 140);
        var conoc = Field("C:\\Documentos\\contratos\\base.md\nC:\\Documentos\\politicas", string.Join("\n", Strs(e["conocimiento"])), x => e["conocimiento"] = Arr(x.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)), true, 90);

        var herr = e["herramientas"] as JsonObject ?? new JsonObject(); e["herramientas"] = herr;
        var permitidas = herr["permitidas"] is JsonArray pa ? new HashSet<string>(Strs(pa)) : new HashSet<string>(_tools);
        var den = new HashSet<string>(Strs(herr["denegadas"]));
        var wrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var t in _tools)
        {
            var tool = t;
            var ch = new CheckBox { Content = ToolHelp.TryGetValue(t, out var h) ? $"{t} ({h})" : t, IsChecked = permitidas.Contains(t) && !den.Contains(t), Margin = new Thickness(0, 0, 14, 0) };
            ch.IsCheckedChanged += (_, _) =>
            {
                if (ch.IsChecked == true) permitidas.Add(tool); else permitidas.Remove(tool);
                herr["permitidas"] = permitidas.Count == _tools.Length ? null : Arr(permitidas); herr["denegadas"] = new JsonArray(); _dirty = true;
            };
            wrap.Children.Add(ch);
        }
        var ro = new CheckBox { Content = "Solo lectura (no puede escribir, editar ni ejecutar comandos)", IsChecked = S(e["permisos"]) == "solo-lectura" };
        ro.IsCheckedChanged += (_, _) => { e["permisos"] = ro.IsChecked == true ? "solo-lectura" : "preguntar"; _dirty = true; };

        var cons = e["conectores"] as JsonObject ?? new JsonObject(); e["conectores"] = cons;
        var okConn = cons["permitidos"] is JsonArray ca ? new HashSet<string>(Strs(ca)) : new HashSet<string>(_conn);
        var cwrap = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var k in _conn)
        {
            var conn = k;
            var ch = new CheckBox { Content = k, IsChecked = okConn.Contains(k), Margin = new Thickness(0, 0, 14, 0) };
            ch.IsCheckedChanged += (_, _) => { if (ch.IsChecked == true) okConn.Add(conn); else okConn.Remove(conn); cons["permitidos"] = okConn.Count == _conn.Length ? null : Arr(okConn); _dirty = true; };
            cwrap.Children.Add(ch);
        }

        var aceptar = Ui.Btn("Aceptar agente", () =>
        {
            var name = S(e["nombre"]).Trim();
            if (name.Length == 0) { _status = "Ponle un nombre al agente."; Render(); return; }
            var mios = (JsonArray)_p!["agentes"]!;
            if (_editIdx >= 0 && _editIdx < mios.Count) mios[_editIdx] = JsonNode.Parse(e.ToJsonString());
            else
            {
                var baseId = Regex.Replace(name.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD), @"[^a-z0-9]+", "-").Trim('-');
                if (baseId.Length == 0) baseId = "agente"; if (baseId.Length > 28) baseId = baseId[..28];
                var used = new HashSet<string>(_base.OfType<JsonObject>().Select(a => S(a["id"])).Concat(mios.OfType<JsonObject>().Select(a => S(a["id"]))));
                var id = baseId; for (int n = 2; used.Contains(id); n++) id = baseId + "-" + n;
                e["id"] = id; mios.Add(JsonNode.Parse(e.ToJsonString()));
            }
            _edit = null; _status = ""; _dirty = true; Render();
            _ = SaveAsync();   // el agente solo existe en el servidor (y se puede elegir en el chat) cuando se guarda: se guarda en el acto
        }, "primary");
        var cancelar = Ui.Btn("Cancelar", () => { _edit = null; Render(); }, "text");

        return Section(_editIdx >= 0 ? "Editar agente" : "Nuevo agente", null, Ui.VStack(10,
            Ui.Txt("Nombre", 13, Ui.Muted), nombre, Ui.Txt("Qué hace", 13, Ui.Muted), desc,
            Ui.Txt("Instrucciones (su «ADN»: cómo piensa y responde)", 13, Ui.Muted), instr,
            Ui.Txt("Base de conocimiento: archivos o carpetas que puede consultar (una ruta por línea; se leen .md y .txt)", 13, Ui.Muted), conoc,
            Ui.Txt("Herramientas que SÍ puede usar", 13, Ui.Muted), wrap, ro,
            Ui.Txt("Conectores (servidores MCP) a los que tiene acceso", 13, Ui.Muted),
            _conn.Length > 0 ? cwrap : Ui.Txt("No hay conectores configurados en este servidor.", 12.5, Ui.Muted),
            Ui.HStack(8, cancelar, aceptar)));
    }

    private static readonly string[] Eventos = { "antes", "despues", "fin" };
    private static readonly string[] EventosTxt = { "Antes de usar una herramienta (si falla, la bloquea)", "Después de usar una herramienta", "Al terminar de responder" };

    private Control GanchosSection()
    {
        var gs = _p!["ganchos"] as JsonArray ?? new JsonArray(); _p["ganchos"] = gs;
        var lista = new StackPanel { Spacing = 8 };
        for (int i = 0; i < gs.Count; i++)
        {
            if (gs[i] is not JsonObject g) continue;
            int idx = i;
            var on = new CheckBox { Content = "Activo", IsChecked = g["activo"]?.GetValue<bool>() != false };
            on.IsCheckedChanged += (_, _) => { g["activo"] = on.IsChecked == true; _dirty = true; };
            var ev = new ComboBox { ItemsSource = EventosTxt, SelectedIndex = Math.Max(0, Array.IndexOf(Eventos, S(g["evento"]))), Background = Ui.SurfaceTop, CornerRadius = new CornerRadius(12), MinWidth = 300 };
            ev.SelectionChanged += (_, _) => { if (ev.SelectedIndex >= 0) { g["evento"] = Eventos[ev.SelectedIndex]; _dirty = true; } };
            var herr = Field("Herramientas: * para todas, o shell,edit,write", S(g["herramienta"]) is { Length: > 0 } h ? h : "*", x => g["herramienta"] = x.Trim().Length > 0 ? x.Trim() : "*");
            var cmd = Field("Comando, p. ej.: npm test   (recibe el detalle por stdin y en WICHI_HERRAMIENTA)", S(g["comando"]), x => g["comando"] = x);
            var del = Ui.Btn("Quitar", () => { gs.RemoveAt(idx); _dirty = true; Render(); }, "danger");
            lista.Children.Add(Ui.Card(Ui.VStack(6, Ui.HStack(8, on, ev, del), herr, cmd), Ui.Surface, 14, new Thickness(14, 10)));
        }
        if (gs.Count == 0) lista.Children.Add(Ui.Txt("Sin ganchos.", 13.5, Ui.Muted));
        lista.Children.Add(Ui.Btn("＋ Nuevo gancho", () => { gs.Add(new JsonObject { ["evento"] = "despues", ["herramienta"] = "edit,write", ["comando"] = "", ["activo"] = true }); _dirty = true; Render(); }));
        return Section("Ganchos (automatizaciones)", "Comandos tuyos que se ejecutan solos: formatear o probar después de editar, bloquear comandos peligrosos antes de usarlos, avisarte al terminar. Corren en el equipo del servidor con tus permisos: pon solo comandos en los que confíes.", lista);
    }

    private Control MemoriaSection()
    {
        var lista = new StackPanel { Spacing = 6 };
        foreach (var n in _notas.OfType<JsonObject>())
        {
            var id = n["id"]?.GetValue<int>() ?? 0;
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(Ui.Txt($"#{id} · {S(n["fecha"])} — {S(n["texto"])}", 13, Ui.Text));
            var del = Ui.Btn("Borrar", async () => { try { await _c.Api!.CallAsync("DELETE", "/api/wichi/memoria/" + id); await LoadMemoriaAsync(); } catch (Exception ex) { _status = ex.Message; Render(); } }, "text");
            Grid.SetColumn(del, 1); row.Children.Add(del); lista.Children.Add(row);
        }
        if (_notas.Count == 0) lista.Children.Add(Ui.Txt("Wichi aún no ha guardado nada. Puede anotar datos útiles por su cuenta («recuerda que prefiero…») y tú también.", 13, Ui.Muted));
        var nueva = Ui.Input("Algo que Wichi deba recordar siempre…");
        var add = Ui.Btn("Guardar nota", async () =>
        {
            var t = nueva.Text?.Trim() ?? ""; if (t.Length == 0 || _c.Api == null) return;
            try { await _c.Api.CallAsync("POST", "/api/wichi/memoria", new JsonObject { ["texto"] = t }); await LoadMemoriaAsync(); } catch (Exception ex) { _status = ex.Message; Render(); }
        });
        return Section("Memoria", "Notas que Wichi recuerda entre conversaciones (no se guardan claves ni contraseñas).", Ui.VStack(8, lista, nueva, add));
    }

    private async Task LoadMemoriaAsync()
    {
        try { _notas = (await _c.Api!.CallAsync("GET", "/api/wichi/memoria"))?["data"] as JsonArray ?? new(); } catch { }
        Render();
    }
}
