using System.Text.Json.Nodes;
using Wichi.Core;

// Prueba contra el servidor real: lee la contraseña de claves.json SIN imprimirla.
// Usa una carpeta de datos temporal para no tocar la de la app.
AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-smoke-" + Guid.NewGuid().ToString("N")[..8]);
var claves = JsonNode.Parse(File.ReadAllText(args.Length > 0 ? args[0] : @"D:\Wichi\equipo\claves.json"));
var pw = claves!["diego"]!["password"]!.GetValue<string>();
const string url = "https://opencode-movil.onrender.com";

int fails = 0;
void Check(string name, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK  " : "FALLA")} {name} {extra}"); if (!ok) fails++; }

// 1. Almacén seguro y servidores
var secrets = SecretStore.Create();
Console.WriteLine("Almacén: " + secrets.Name);
var store = new ServerStore(secrets);
store.Save(new List<Server> { new("Cowork", url, pw, "cowork") });
var loaded = store.Load();
Check("servidores: la contraseña vuelve del almacén", loaded.Count == 1 && loaded[0].Password == pw);
Check("servidores: el JSON en disco no lleva la contraseña", !File.ReadAllText(Path.Combine(AppPaths.Root, "servidores.json")).Contains(pw));
var link = ServerStore.Link(loaded[0]);
var back = ServerStore.ParseLink(link);
Check("enlace opencodemovil:// ida y vuelta", back != null && back.Url == url && back.Password == pw && back.Kind == "cowork");

// 2. Markdown
var md = MarkdownParser.Parse("# Título\n\nHola **negrita** y `código`\n\n- uno\n- dos\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\n```py\nprint(1)\n```");
Check("markdown: bloques", md.OfType<MdHeading>().Count() == 1 && md.OfType<MdBullet>().Count() == 2 && md.OfType<MdTable>().Count() == 1 && md.OfType<MdCode>().Single().Language == "py");

// 3. Conexión real
var c = new AppController(secrets);
await c.PickServerAsync(loaded[0]);
Check("conecta al servidor real", c.Api != null && c.Screen == AppScreen.Home, c.Error ?? "");
await Task.Delay(1500);
Check("interruptor ON", c.ServerOn);
await c.LoadSessionsAsync();
Console.WriteLine($"     sesiones: {c.Sessions.Count}; comandos: {c.Commands.Count}; clave NVIDIA en servidor: {(c.NeedsKey == false ? "sí" : c.NeedsKey == true ? "NO" : "?")}");

// 4. Modelos
await c.LoadModelsAsync();
Console.WriteLine($"     modelos: {c.Models.Count} (nvidia: {c.Models.Count(m => m.ProviderId == "nvidia")})");

// 5. Sesión + chat en directo (si no hay cupo/clave, igual se comprueba el flujo y el error)
await c.NewSessionAsync("/workspace");
Check("crea y abre una sesión", c.Current != null);
var sid = c.Current!.Id;
try
{
    var done = new TaskCompletionSource();
    var started = false;
    c.PropertyChanged += (_, e) =>
    {
        if (e.PropertyName != nameof(AppController.Busy)) return;
        if (c.Busy) started = true; else if (started) done.TrySetResult();
    };
    if (c.NeedsKey == true)
    {
        // El servidor perdió la clave de NVIDIA (Render reinició): SendAsync retiene el mensaje, como la app móvil.
        await c.SendAsync("hola");
        Check("sin clave: el mensaje se retiene (no se envía al modelo gratuito)", c.Items.OfType<UserItem>().Any(u => u.Text == "hola") && !c.Busy);
        // Se prueba la tubería en directo (SSE + refresco) con una ejecución que falla en el proveedor.
        await c.Api!.PostAsync($"/api/session/{sid}/prompt", new JsonObject { ["text"] = "Responde únicamente con la palabra: listo" });
    }
    else await c.SendAsync("Responde únicamente con la palabra: listo");
    var winner = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(120)));
    await Task.Delay(2500);
    Console.WriteLine("     terminó: " + (winner == done.Task) + "; elementos: " + string.Join(" | ", c.Items.Select(i => i.GetType().Name.Replace("Item", "") + (i is TextItem tx ? ":" + tx.Text.Trim() : i is NoteItem n ? ":" + n.Text : ""))));
    Check("eventos en directo: empezó y terminó la ejecución", started && winner == done.Task);
    Check("el chat muestra el resultado (respuesta o error del proveedor)", c.Items.OfType<TextItem>().Any(x => x.Text.Length > 0) || c.Items.OfType<NoteItem>().Any());
}
finally
{
    // se borra SOLO la sesión de prueba que se creó aquí (por su ID exacto)
    await c.DeleteSessionAsync(sid);
    Check("borra la sesión de prueba", !c.Sessions.Any(s => s.Id == sid));
}
Console.WriteLine(fails == 0 ? "TODO OK" : $"{fails} FALLO(S)");
Directory.Delete(AppPaths.Root, true);
return fails;
