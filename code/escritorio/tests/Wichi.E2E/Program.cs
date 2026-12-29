using System.Text.Json.Nodes;
using Wichi.Core;

// Pruebas de extremo a extremo de la app de PC contra servidores REALES.
// Uso: Wichi.E2E <fase>   (estado | encender | chat | cowork | apagar)
// Nunca imprime contraseñas. Usa una carpeta de datos temporal. Borra solo las sesiones de prueba que crea (por su ID exacto).
AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-e2e-" + Guid.NewGuid().ToString("N")[..8]);
var phase = args.Length > 0 ? args[0] : "estado";
int fails = 0;
void Ok(string name, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK   " : "FALLA")} {name} {extra}"); if (!ok) fails++; }
void Info(string s) => Console.WriteLine("     " + s);

var secrets = new MemorySecretStore();
// Fase «flujo»: reproduce lo que vivió el usuario. Hay guardado un «Wichinion (este PC)» de otro puerto (el motor sin Docker, 4099) con una contraseña vieja,
// el modo es Docker, y desde el inicio se elige «Local» y se envía el primer mensaje.
if (phase is "flujo" or "flujo2") new ServerStore(secrets).Save(new List<Server> { new("Wichinion (este PC)", "http://127.0.0.1:4099", "contraseña-vieja", "local", "opencode") });
var c = new AppController(secrets);
var stack = c.Stack;

void PrintStates(List<ComponentState> st)
{
    foreach (var s in st) Info($"{s.Id,-10} {s.Level,-8} {s.Detail}");
}

async Task<bool> WaitAsync(Func<bool> cond, int seconds)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    while (sw.Elapsed.TotalSeconds < seconds) { if (cond()) return true; await Task.Delay(500); }
    return cond();
}

if (phase == "estado")
{
    var st = await stack.CheckAsync();
    PrintStates(st);
    Info($"DockerExe={stack.DockerExe ?? "(no)"} NodeExe={stack.NodeExe ?? "(no)"} StackRoot={stack.StackRoot ?? "(no)"} Contenedor={stack.ContainerName}");
    return 0;
}

if (phase == "encender")
{
    Info("Docker…");
    var e = await stack.StartDockerAsync();
    Ok("Docker enciende", e == null, e ?? "");
    var st = await stack.CheckAsync(); PrintStates(st);
    var cont = st.First(x => x.Id == "container");
    if (cont.Level == Level.Missing) { Ok("el contenedor ya existe (no se crea otro)", false, cont.Detail); return 1; }
    if (cont.Level == Level.Stopped) { e = await stack.StartContainerAsync(); Ok("contenedor enciende", e == null, e ?? ""); }
    await Task.Delay(6000);
    e = await stack.StartBridgeAsync(); Ok("puente de Chrome enciende", e == null, e ?? "");
    e = await stack.StartGatewayAsync(); Ok("pasarela NIM enciende", e == null, e ?? "");
    st = await stack.CheckAsync(); PrintStates(st);
    Ok("las 4 piezas en verde", st.Where(x => x.Id is "docker" or "container" or "bridge" or "gateway").All(x => x.IsOk));
    return fails;
}

if (phase == "colibri-instalar")
{
    // Prueba real: descarga el motor de Colibri de verdad desde GitHub (red real) a una carpeta temporal, comprueba el
    // SHA-256 y lo extrae. No toca D:\Wichi\Colibri. Tarda según la conexión (el zip de Windows sin CUDA son ~22 MB).
    var destino = Path.Combine(Path.GetTempPath(), "wichi-colibri-test-" + Guid.NewGuid().ToString("N")[..8]);
    try
    {
        Info("GPU detectada: " + await OwnStack.DetectarGpuAsync());
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string? ultimaFase = null;
        var progreso = new Progress<InstalarColibriProgreso>(p => { if (p.Fase != ultimaFase) { Info(p.Fase); ultimaFase = p.Fase; } });
        var err = await c.Own.InstallEngineAsync(destino, progreso);
        Ok("InstallEngineAsync termina sin error", err == null, err ?? "");
        if (err != null) return 1;
        var motor = Path.Combine(destino, "motor");
        Ok("existe motor\\coli", File.Exists(Path.Combine(motor, "coli")));
        Ok("existe motor\\coli.cmd (lanzador de Windows)", File.Exists(Path.Combine(motor, "coli.cmd")));
        Ok("hay al menos un .exe de motor (p. ej. qwen36.exe)", Directory.GetFiles(motor, "*.exe").Length > 0);
        Info($"tardó {sw.Elapsed.TotalSeconds:0.0} s, {new DirectoryInfo(motor).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1e6:0.0} MB en disco");

        // ColibriDirOverride (lo que haría Settings.ColibriDir tras instalar) debe hacer que ColibriDir lo encuentre.
        c.Own.ColibriDirOverride = () => destino;
        Ok("ColibriDir encuentra la instalación nueva vía ColibriDirOverride", c.Own.ColibriDir == destino);

        // Volver a instalar en la MISMA carpeta no debe fallar (reemplaza motor\, no se queda a medias).
        var err2 = await c.Own.InstallEngineAsync(destino, null);
        Ok("reinstalar en la misma carpeta funciona (reemplaza motor\\)", err2 == null, err2 ?? "");
    }
    finally { try { Directory.Delete(destino, true); } catch { } }
    return fails;
}

if (phase == "vm-catalogo")
{
    // Prueba real: valida las reglas (https, extensión, tamaño) y descarga un archivo real y pequeño para comprobar que
    // la huella SHA-256 se calcula sola, se guarda en el catálogo propio y «Quitar» lo borra. No toca el catálogo real
    // del usuario (AppPaths.Root es una carpeta temporal, fijada arriba).
    var cat = c.VmApps;
    var (a1, e1) = await cat.AgregarAsync("Prueba", "x", "http://no-https.example/a.zip", "a/b", Array.Empty<string>(), 10);
    Ok("rechaza URL sin https", a1 == null && e1 != null, e1 ?? "");
    var (a2, e2) = await cat.AgregarAsync("Prueba", "x", "https://example.com/a.rar", "a/b", Array.Empty<string>(), 10);
    Ok("rechaza extensión no reconocida", a2 == null && e2 != null, e2 ?? "");
    var (a3, e3) = await cat.AgregarAsync("Prueba", "x", "https://example.com/a.zip", "", Array.Empty<string>(), 10);
    Ok("rechaza sin ejecutable", a3 == null && e3 != null, e3 ?? "");
    var (a4, e4) = await cat.AgregarAsync("Prueba", "x", "https://example.com/a.zip", "a/b", Array.Empty<string>(), 0);
    Ok("rechaza tamaño máximo inválido", a4 == null && e4 != null, e4 ?? "");
    // El bug real de Diego: pidió 4000 MB para Blender, pasó aquí, pero mcp-pantalla.mjs (dentro de la VM) solo acepta
    // hasta 600 y descarta la entrada en silencio. Este tope debe coincidir con el de allá.
    var (a5, e5) = await cat.AgregarAsync("Prueba", "x", "https://example.com/a.zip", "a/b", Array.Empty<string>(), 4000);
    Ok("rechaza más de 600 MB (el mismo tope que acepta la VM)", a5 == null && e5 != null, e5 ?? "");

    // Un asset real y chico de la misma release de Colibri que ya se usa en «colibri-instalar» (red real).
    using var http = new HttpClient();
    using var relReq = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/JustVugg/colibri/releases/latest");
    relReq.Headers.Add("User-Agent", "wichi-e2e");
    var relJson = await (await http.SendAsync(relReq)).Content.ReadAsStringAsync();
    var rel = JsonNode.Parse(relJson);
    var assets = (rel?["assets"] as JsonArray)?.Select(x => (nombre: x?["name"]?.ToString() ?? "", mb: (x?["size"]?.GetValue<long>() ?? long.MaxValue) / 1e6, url: x?["browser_download_url"]?.ToString() ?? "")).ToList() ?? new();
    var chico = assets.Where(x => (x.nombre.EndsWith(".zip") || x.nombre.EndsWith(".tar.gz") || x.nombre.EndsWith(".tar.xz")) && x.mb < 30).OrderBy(x => x.mb).FirstOrDefault();
    if (chico.url is not { Length: > 0 })
    {
        Ok("encontré un asset chico (<30 MB) para probar la descarga real", false, "ningún asset de la última release de Colibri cumple; reintenta más tarde");
        return fails;
    }
    Info($"usando {chico.nombre} ({chico.mb:0.0} MB)");
    var (app, err) = await cat.AgregarAsync("App de prueba", "solo para el E2E", chico.url, "carpeta/programa", new[] { "--ayuda" }, 50);
    Ok("AgregarAsync termina sin error con un archivo real", err == null, err ?? "");
    if (err != null) return fails + 1;
    Ok("la huella sale como 64 caracteres hexadecimales", app!.Sha256.Length == 64 && app.Sha256.All(Uri.IsHexDigit));
    Ok("el id sale de un slug del nombre", app.Id == "app-de-prueba");
    Ok("queda guardada en el catálogo (Cargar la encuentra)", cat.Cargar().Any(x => x.Id == app.Id));
    Ok("RutaSiHayApps ya no es null", cat.RutaSiHayApps() != null);
    cat.Quitar(app.Id);
    Ok("Quitar la saca del catálogo", !cat.Cargar().Any(x => x.Id == app.Id));
    Ok("sin apps, RutaSiHayApps vuelve a ser null", cat.RutaSiHayApps() == null);
    return fails;
}

if (phase == "servicios")
{
    // Las tarjetas nuevas de «Mi PC»: escritorio virtual, entorno de desarrollo y acceso desde fuera de casa. Apaga y vuelve a encender cada una (Docker ya debe estar encendido).
    var st = await stack.CheckAsync(); PrintStates(st);
    foreach (var id in new[] { "vm", "entorno", "tailscale" }) Ok($"hay tarjeta «{id}»", st.Any(x => x.Id == id));
    if (st.First(x => x.Id == "docker").Level != Level.Ok) { Ok("Docker encendido (hace falta para seguir)", false); return 1; }

    if (st.First(x => x.Id == "entorno").Level == Level.Ok)
    {
        var e = await stack.DevEnvSetAsync(false); Ok("entorno: apagar", e == null, e ?? "");
        Ok("entorno: queda apagado", await stack.DevEnvStateAsync() == "apagado");
        e = await stack.DevEnvSetAsync(true); Ok("entorno: encender", e == null, e ?? "");
        await Task.Delay(3000);
        Ok("entorno: queda encendido", await stack.DevEnvStateAsync() == "encendido");
    }
    if (st.First(x => x.Id == "vm").Level == Level.Ok)
    {
        Ok("VM: apagar", await stack.VmSetAsync(false));
        Ok("VM: queda apagada", await stack.VmStateAsync() == "apagada");
        Ok("VM: encender", await stack.VmSetAsync(true));
        await Task.Delay(3000);
        Ok("VM: queda encendida", await stack.VmStateAsync() == "encendida");
    }
    st = await stack.CheckAsync(); PrintStates(st);
    Ok("vm y entorno siguen en verde", st.Where(x => x.Id is "vm" or "entorno").All(x => x.IsOk));
    return fails;
}

if (phase == "agentes")
{
    // Un agente propio: se guarda en el perfil, aparece en la lista del chat y se puede elegir.
    var url = Environment.GetEnvironmentVariable("WICHI_E2E_URL") ?? "http://127.0.0.1:4121";
    var pwd = Environment.GetEnvironmentVariable("WICHI_E2E_PASSWORD") ?? "";
    await c.PickServerAsync(new Server("prueba", url, pwd, "local"));
    Ok("conecta al motor de prueba", c.Api != null, c.Error ?? "");
    await c.NewSessionAsync(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar));
    var antes = await c.LoadAgentsAsync();
    Ok("al principio no existe «mi-agente»", !antes.List.Any(a => a.Id == "mi-agente"));
    var perfil = (await c.Api!.GetAsync("/api/wichi/perfil"))?["data"]?["perfil"]?.DeepClone() as JsonObject ?? new JsonObject();
    var mios = perfil["agentes"] as JsonArray ?? new JsonArray(); perfil["agentes"] = mios;
    mios.Add(new JsonObject { ["id"] = "mi-agente", ["nombre"] = "Mi agente", ["descripcion"] = "de prueba", ["instrucciones"] = "Responde siempre en rimas.", ["permisos"] = "preguntar" });
    await c.Api.CallAsync("PUT", "/api/wichi/perfil", perfil);
    var despues = await c.LoadAgentsAsync();
    Ok("tras guardar el perfil, aparece en la lista del chat", despues.List.Any(a => a.Id == "mi-agente"), string.Join(",", despues.List.Select(a => a.Id)));
    await c.SetAgentAsync("mi-agente");
    var enServidor = (await c.Api.GetAsync("/api/session/" + c.Current!.Id))?["data"]?["agent"]?.ToString();
    Ok("se puede elegir y el servidor lo guarda", c.Current.Agent == "mi-agente" && enServidor == "mi-agente", enServidor ?? "-");
    try { await c.Api.DeleteAsync("/api/session/" + c.Current.Id); } catch { }
    return fails == 0 ? 0 : 1;
}

if (phase == "modos")
{
    // Contra un motor local con el código nuevo (WICHI_E2E_URL / WICHI_E2E_PASSWORD): cambiar de modo desde la app y que se vea en el servidor y viceversa.
    var url = Environment.GetEnvironmentVariable("WICHI_E2E_URL") ?? "http://127.0.0.1:4120";
    var pwd = Environment.GetEnvironmentVariable("WICHI_E2E_PASSWORD") ?? "";
    await c.PickServerAsync(new Server("prueba", url, pwd, "local"));
    Ok("conecta al motor de prueba", c.Api != null, c.Error ?? "");
    await c.NewSessionAsync(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar));
    Ok("crea una conversación", c.Current != null);
    var sid = c.Current!.Id;
    async Task<string> ModoServidor() => (await c.Api!.GetAsync("/api/session/" + sid))?["data"]?["modo"]?.ToString() ?? "";
    Ok("empieza en Build (sin modo guardado)", c.Current.Mode == "" && await ModoServidor() == "");
    await c.SetModeAsync("plan");
    Ok("la app pasa a Plan y el servidor lo guarda", c.Current!.Mode == "plan" && await ModoServidor() == "plan", c.Current.Mode);
    await c.SetModeAsync("auto");
    Ok("Auto", c.Current!.Mode == "auto" && await ModoServidor() == "auto");
    await c.SetModeAsync("build");
    Ok("vuelve a Build", c.Current!.Mode == "" && await ModoServidor() == "");
    // otro cliente cambia el modo: la app lo ve por el canal de eventos
    await c.Api!.PatchAsync("/api/session/" + sid, new JsonObject { ["modo"] = "plan" });
    await WaitAsync(() => c.Current?.Mode == "plan", 8);
    Ok("si otro cliente lo cambia, la app se entera en vivo", c.Current?.Mode == "plan", c.Current?.Mode ?? "");
    try { await c.Api!.DeleteAsync("/api/session/" + sid); } catch { }
    return fails == 0 ? 0 : 1;
}

if (phase == "vm")
{
    // Con la VM encendida, Wichi debe cambiar solo a un modelo que vea imágenes y poder describir la pantalla.
    await c.ConnectLocalAsync();
    Ok("conecta a Mi PC", c.Api != null, c.Error ?? "");
    await Task.Delay(2500);
    await c.LoadModelsAsync();
    var mcpLista = (await c.Api!.GetAsync("/api/mcp"))?["data"] as JsonArray;
    Ok("el motor conoce el conector «pantalla»", mcpLista != null && mcpLista.Objects().Any(o => o.Str("name") == "pantalla"));
    c.VmActiva = true;
    await c.NewSessionAsync("/workspace");
    c.Permissions.CollectionChanged += async (_, e) => { if (e.NewItems != null) foreach (PermissionReq p in e.NewItems) await c.ReplyPermissionAsync(p, "once"); };
    var done = new TaskCompletionSource(); var started = false;
    c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Busy)) { if (c.Busy) started = true; else if (started) done.TrySetResult(); } };
    Info("modelo antes: " + c.Current!.Model);
    await c.SendAsync("Usa el escritorio virtual (herramientas pantalla_*): toma una captura y dime en una frase qué ves.");
    Info("modelo después: " + c.Current!.Model);
    Ok("cambió a un modelo con visión", c.Current!.Model.Contains("vl") || c.Current.Model.Contains("omni") || c.Current.Model.Contains("gemma-3"), c.Current.Model);
    Ok("avisó del cambio en el chat", c.Items.OfType<NoteItem>().Any(n => n.Text.Contains("VM está encendida")));
    var fin = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(240))) == done.Task;
    await Task.Delay(1500);
    var txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text.Trim()));
    Info("respuesta: " + (txt.Length > 300 ? txt[..300] : txt));
    Info("herramientas: " + string.Join(", ", c.Items.OfType<ToolItem>().Select(t => t.Name)));
    Ok("describe la pantalla (no dice que no puede)", fin && txt.Length > 0 && !txt.Contains("no pude acceder") && !txt.Contains("solo me devolvió metadatos"));
    try { if (c.Current != null && c.Api != null) await c.Api.DeleteAsync("/api/session/" + c.Current.Id); } catch { }
    return fails == 0 ? 0 : 1;
}

if (phase == "flujo2")
{
    // ¿Llegan los eventos en vivo si el mensaje se envía unos segundos DESPUÉS de conectar?
    await c.StartSessionAsync("local", "/workspace");
    await WaitAsync(() => c.Api != null && c.Current != null, 40);
    Info("conectado; espero 4 s a que el canal de eventos esté listo…"); await Task.Delay(4000);
    var done = new TaskCompletionSource(); var started = false;
    c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Busy)) { if (c.Busy) started = true; else if (started) done.TrySetResult(); } };
    await c.SendAsync("Responde únicamente con la palabra: listo");
    var fin = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(60))) == done.Task;
    await Task.Delay(1500);
    Ok("con espera previa, la respuesta llega en vivo", fin && c.Items.OfType<TextItem>().Any(t => t.Text.Length > 0));
    try { if (c.Current != null && c.Api != null) await c.Api.DeleteAsync("/api/session/" + c.Current.Id); } catch { }
    return fails == 0 ? 0 : 1;
}

if (phase == "flujo")
{
    Info($"servidores guardados: " + string.Join(", ", c.Servers.Select(x => x.Name + " " + x.Url)));
    var estado = await stack.CheckAsync(); PrintStates(estado);
    var done = new TaskCompletionSource(); var started = false;
    c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Busy)) { if (c.Busy) started = true; else if (started) done.TrySetResult(); } };
    await c.StartWithAsync("local", "Responde únicamente con la palabra: listo");
    await WaitAsync(() => c.Api != null && c.Current != null, 40);
    Ok("NO vuelve a «Conectar»", c.Screen != AppScreen.Connect, "pantalla=" + c.Screen + " error=" + (c.Error ?? "-"));
    Ok("conectó al Wichinion de Docker (4097)", c.Api != null && c.ServerUrl.Contains(":4097"), c.ServerUrl);
    Ok("el servidor equivocado (4099) ya no está guardado", !c.Servers.Any(x => x.Url.Contains(":4099")), string.Join(", ", c.Servers.Select(x => x.Url)));
    Ok("se creó la conversación y quedó en el chat", c.Current != null && c.Screen == AppScreen.Chat, "pantalla=" + c.Screen);
    var finished = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(60))) == done.Task;
    await Task.Delay(2000);
    var txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text.Trim()));
    if (!finished) { Info("sin respuesta en vivo tras 60 s; recargo la conversación desde el servidor…"); await c.RefreshChatAsync(c.Current!.Id); txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text.Trim())); Info("tras recargar, respuesta=" + (txt.Length > 60 ? txt[..60] : txt) + " busy=" + c.Busy); }
    Info("respuesta: " + (txt.Length > 120 ? txt[..120] + "…" : txt));
    Info($"started={started} finished={finished} busy={c.Busy} error={c.Error ?? "-"} items=" + string.Join(" | ", c.Items.Select(i => i.GetType().Name + ":" + (i is UserItem u ? u.Text : i is NoteItem n ? n.Text : i is TextItem t ? t.Text : ""))));
    Ok("el primer mensaje recibió respuesta real", finished && txt.Length > 0, c.Items.OfType<NoteItem>().FirstOrDefault()?.Text ?? "");
    try { if (c.Current != null && c.Api != null) await c.Api.DeleteAsync("/api/session/" + c.Current.Id); } catch { }
    return fails == 0 ? 0 : 1;
}

if (phase == "chat")
{
    var pw = await stack.ReadLocalPasswordAsync();
    Ok("lee la contraseña del contenedor (sin mostrarla)", !string.IsNullOrEmpty(pw));
    await c.ConnectLocalAsync();
    Ok("conecta a Mi PC", c.Api != null && c.ServerKind == "local", c.Error ?? "");
    await Task.Delay(2500);
    await c.LoadSessionsAsync();
    await c.LoadModelsAsync();
    Info($"clave NVIDIA: {(c.NeedsKey == false ? "sí" : "NO")}; modelos={c.Models.Count} (nvidia={c.Models.Count(m => m.ProviderId == "nvidia")}); comandos={c.Commands.Count}; sesiones={c.Sessions.Count}");
    Ok("hay modelos de NVIDIA", c.Models.Any(m => m.ProviderId == "nvidia"));
    Ok("hay comandos/skills para el menú «/»", c.Commands.Count > 0);

    var created = new List<string>();
    try
    {
        // 1) sesión nueva + mensaje con respuesta del agente en directo
        await c.NewSessionAsync("/workspace");
        Ok("crea una sesión", c.Current != null);
        var sid = c.Current!.Id; created.Add(sid);
        var done = new TaskCompletionSource(); var started = false;
        c.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppController.Busy)) { if (c.Busy) started = true; else if (started) done.TrySetResult(); } };
        await c.SendAsync("Responde únicamente con la palabra: listo");
        var finished = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(150))) == done.Task;
        await Task.Delay(2000);
        var txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text.Trim()));
        Info("respuesta: " + (txt.Length > 120 ? txt[..120] + "…" : txt));
        Ok("respuesta real del agente", finished && txt.Length > 0, c.Items.OfType<NoteItem>().FirstOrDefault()?.Text ?? "");
        Ok("el modelo es de NVIDIA", c.Current!.Model.StartsWith("nvidia/"), c.Current.Model);

        // 2) archivo adjunto de texto
        var tmp = Path.Combine(AppPaths.Root, "nota-prueba.txt"); Directory.CreateDirectory(AppPaths.Root);
        File.WriteAllText(tmp, "La palabra secreta de la prueba es MANGO-777.");
        c.AddAttachment(new Attachment("nota-prueba.txt", "text/plain", null, File.ReadAllText(tmp)));
        done = new TaskCompletionSource(); started = false;
        await c.SendAsync("Lee el archivo adjunto y dime cuál es la palabra secreta.");
        await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(150)));
        await Task.Delay(2000);
        txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text));
        Info("respuesta al adjunto: " + (txt.Length > 200 ? txt[..200] : txt) + " | notas: " + string.Join(" / ", c.Items.OfType<NoteItem>().Select(n => n.Text)) + " | busy=" + c.Busy);
        Ok("el agente leyó el adjunto (MANGO-777)", txt.Contains("MANGO-777"));
        Ok("el chat muestra el adjunto en el mensaje", c.Items.OfType<UserItem>().Any(u => u.Files.Contains("nota-prueba.txt")));

        // 3) permisos / herramientas: un comando inocuo
        var permSeen = false;
        c.Permissions.CollectionChanged += async (_, e) => { if (e.NewItems != null) foreach (PermissionReq p in e.NewItems) { permSeen = true; await c.ReplyPermissionAsync(p, "once"); } };
        done = new TaskCompletionSource(); started = false;
        await c.SendAsync("Ejecuta exactamente este comando de shell y dime su salida: echo wichi-prueba-ok");
        await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(180)));
        await Task.Delay(2500);
        var tools = c.Items.OfType<ToolItem>().ToList();
        Info($"herramientas: {string.Join(", ", tools.Select(t => t.Name + ":" + t.Status))}; permiso pedido: {permSeen}");
        Ok("se ven las herramientas del agente en el chat", tools.Count > 0);
        txt = string.Join(" ", c.Items.OfType<TextItem>().Select(t => t.Text));
        Ok("el comando se ejecutó y respondió", txt.Contains("wichi-prueba-ok") || tools.Any(t => t.Detail.Contains("wichi-prueba-ok")));

        // 4) cambiar de modelo y volver
        var other = c.Models.FirstOrDefault(m => m.ProviderId == "nvidia" && m.Full != c.Current!.Model);
        if (other != null)
        {
            var before = c.Current!.Model;
            await c.SwitchModelAsync(other);
            Ok("cambia de modelo", c.Current!.Model == other.Full, other.Full);
            var back = c.Models.First(m => m.Full == before);
            await c.SwitchModelAsync(back);
            Ok("vuelve al modelo anterior", c.Current!.Model == before);
        }

        // 5) renombrar, archivar
        await c.RenameSessionAsync(sid, "PRUEBA Wichi PC");
        await c.LoadSessionsAsync();
        Ok("renombra", c.Sessions.Any(s => s.Id == sid && s.Title == "PRUEBA Wichi PC"));
        await c.NewSessionAsync("/workspace");
        var sid2 = c.Current!.Id; created.Add(sid2);
        await c.ArchiveSessionAsync(sid2);
        await c.LoadSessionsAsync();
        Ok("archiva (sale de la lista)", !c.Sessions.Any(s => s.Id == sid2));

        // 6) interrumpir: se lanza algo largo y se detiene
        await c.OpenSessionAsync(c.Sessions.First(s => s.Id == sid));
        await c.SendAsync("Cuenta del 1 al 300 en voz alta, un número por línea.");
        await WaitAsync(() => c.Busy, 30);
        await Task.Delay(1500);
        await c.InterruptAsync();
        var stopped = await WaitAsync(() => !c.Busy, 40);
        Ok("el botón Detener interrumpe al agente", stopped);

        // 7) recarga del historial
        await c.RefreshChatAsync(sid);
        Ok("recarga el historial de la conversación", c.Items.Count > 4, $"{c.Items.Count} elementos");
        Ok("el interruptor «servidor» está en ON", c.ServerOn);
    }
    finally
    {
        foreach (var id in created) { try { await c.Api!.DeleteAsync("/api/session/" + id); } catch { } }
        Info("sesiones de prueba borradas: " + created.Count);
    }
    return fails;
}

if (phase == "cowork")
{
    var claves = JsonNode.Parse(File.ReadAllText(@"D:\Wichi\equipo\claves.json"));
    var pw = claves!["diego"]!["password"]!.GetValue<string>();
    var srv = new Server("Cowork de Diego", "https://opencode-movil.onrender.com", pw, "cowork");
    await c.PickServerAsync(srv);
    Ok("conecta a Cowork (Render)", c.Api != null, c.Error ?? "");
    Ok("interruptor del servidor ON", c.ServerOn);
    await Task.Delay(2000);
    var created = new List<string>();
    try
    {
        // copia y restauración: se crea una sesión, se copia, se borra en el servidor y la app la devuelve
        await c.NewSessionAsync("/workspace");
        var sid = c.Current!.Id; created.Add(sid);
        await c.RenameSessionAsync(sid, "PRUEBA restauración");
        await c.BackupSessionAsync(sid);
        Ok("copia la conversación en este equipo", Backup.Exists(c.Api!.Base, sid));
        await c.Api.DeleteAsync("/api/session/" + sid); // simula que Render se reinició y la perdió
        c.NewChat();
        await c.LoadSessionsAsync();
        await Task.Delay(2500);
        await c.LoadSessionsAsync();
        Ok("la app la restaura sola en el servidor", c.Sessions.Any(s => s.Id == sid), $"restauradas={c.RestoredChats}");
        var link = ServerStore.Link(srv); var back = ServerStore.ParseLink(link);
        Ok("enlace de conexión ida y vuelta", back?.Url == srv.Url && back.Password == pw);
        Info("clave NVIDIA en Cowork: " + (c.NeedsKey == false ? "sí" : "NO (Render la perdió al reiniciar)"));
        await c.WakeAsync();
        Ok("WakeAsync (interruptor ON) deja el servidor respondiendo", c.ServerOn);
    }
    finally
    {
        foreach (var id in created) { try { await c.Api!.DeleteAsync("/api/session/" + id); } catch { } }
        Backup.DeleteAll("https://opencode-movil.onrender.com");
        Info("sesiones de prueba borradas");
    }
    return fails;
}

if (phase == "local-sin-servidor")
{
    // Sin servidores guardados y con el OpenCode local apagado: elegir «Local» NO debe abrir el asistente de Render.
    Ok("arranca sin servidores guardados", c.Servers.Count == 0);
    c.Screen = AppScreen.Home;
    await c.StartWithAsync("local", "hola");
    Ok("«Local» no abre el asistente de Render", c.Screen != AppScreen.Setup, "pantalla=" + c.Screen);
    Ok("te lleva a «Mi PC» para encenderlo", c.Screen == AppScreen.LocalStack);
    Ok("explica qué hacer (aviso)", (c.Notice ?? "").Contains("local"), c.Notice ?? "");
    return fails;
}

if (phase == "apagar")
{
    var st = await stack.CheckAsync(); PrintStates(st);
    if (st.First(x => x.Id == "gateway").IsOk) { var e = await stack.StopGatewayAsync(); Ok("apaga la pasarela", e == null, e ?? ""); }
    if (st.First(x => x.Id == "bridge").IsOk) { var e = await stack.StopBridgeAsync(); Ok("apaga el puente", e == null, e ?? ""); }
    if (st.First(x => x.Id == "container").IsOk) { var e = await stack.StopContainerAsync(); Ok("apaga el contenedor", e == null, e ?? ""); }
    if (st.First(x => x.Id == "docker").IsOk) { var e = await stack.StopDockerAsync(); Ok("apaga Docker", e == null, e ?? ""); }
    PrintStates(await stack.CheckAsync());
    return fails;
}
return 0;
