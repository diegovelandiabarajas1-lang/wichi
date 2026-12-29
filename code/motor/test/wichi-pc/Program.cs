using System.Text.Json.Nodes;
using Wichi.Core;

// Wichi para PC (su AppController real) contra el Wichinion. La dirección sale del argumento 1 y la contraseña
// de la variable WICHI_TEST_PW (nunca se imprime). Carpeta de datos temporal: no toca la de la app.
// Solo crea una conversación de prueba y la borra por su ID exacto.
AppPaths.Root = Path.Combine(Path.GetTempPath(), "wichi-pc-wichinion-" + Guid.NewGuid().ToString("N")[..8]);
var url = args.Length > 0 ? args[0] : "http://127.0.0.1:4097";
var pw = Environment.GetEnvironmentVariable("WICHI_TEST_PW") ?? "";
var dir = args.Length > 1 ? args[1] : "/workspace";
int fails = 0;
void Check(string name, bool ok, string extra = "") { Console.WriteLine($"{(ok ? "OK   " : "FALLA")} {name} {extra}"); if (!ok) fails++; }

var secrets = SecretStore.Create();
var store = new ServerStore(secrets);
store.Save(new List<Server> { new("Wichinion", url, pw, "cowork") });
var srv = store.Load()[0];
Check("servidor guardado (contraseña en el almacén seguro, no en el JSON)", srv.Password == pw && !File.ReadAllText(Path.Combine(AppPaths.Root, "servidores.json")).Contains(pw));

var c = new AppController(secrets);
await c.PickServerAsync(srv);
Check("conecta al Wichinion", c.Api != null && c.Screen == AppScreen.Home, c.Error ?? "");
await Task.Delay(1500);
Check("interruptor ON (eventos en directo conectados)", c.ServerOn);
await c.LoadSessionsAsync();
Console.WriteLine($"     conversaciones: {c.Sessions.Count}; comandos: {c.Commands.Count}; clave NVIDIA en el servidor: {(c.NeedsKey == false ? "sí" : c.NeedsKey == true ? "NO" : "?")}");
Check("el servidor ya tiene la clave de NVIDIA", c.NeedsKey == false);

await c.LoadModelsAsync();
var nv = c.Models.Count(m => m.ProviderId == "nvidia");
Check("lista de modelos de NVIDIA", nv >= 10, $"({nv})");

await c.NewSessionAsync(dir);
Check("crea y abre una conversación", c.Current != null);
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
    await c.SendAsync("Responde únicamente con la palabra: listo");
    var winner = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(120)));
    await Task.Delay(2500);
    Console.WriteLine("     elementos: " + string.Join(" | ", c.Items.Select(i => i.GetType().Name.Replace("Item", "") + (i is TextItem tx ? ":" + tx.Text.Trim() : i is NoteItem n ? ":" + n.Text : ""))));
    Check("eventos en directo: empezó y terminó la ejecución", started && winner == done.Task);
    Check("el chat muestra el mensaje del usuario", c.Items.OfType<UserItem>().Any(u => u.Text.Contains("listo")));
    Check("el chat muestra la respuesta del modelo", c.Items.OfType<TextItem>().Any(x => x.Text.Trim().Length > 0));
    Check("no hay notas de error", !c.Items.OfType<NoteItem>().Any());

    // La conversación quedó guardada en el servidor con los tokens y el título
    var s = await c.Api!.GetAsync($"/api/session/{sid}");
    var d = s?["data"];
    Check("el servidor guardó la conversación con tokens", (d?["tokens"]?["input"]?.GetValue<long>() ?? 0) > 0);
    // Segundo mensaje: el historial viaja y se responde con contexto
    done = new TaskCompletionSource(); started = false;
    await c.SendAsync("¿Qué palabra te pedí en el mensaje anterior? Responde solo esa palabra.");
    winner = await Task.WhenAny(done.Task, Task.Delay(TimeSpan.FromSeconds(120)));
    await Task.Delay(2500);
    var ultimo = c.Items.OfType<TextItem>().LastOrDefault()?.Text.Trim().ToLowerInvariant() ?? "";
    Check("segundo turno con contexto (recuerda «listo»)", winner == done.Task && ultimo.Contains("listo"), $"«{ultimo}»");
    // Comandos y archivos
    var cmds = await c.Api!.GetAsync("/api/command?location%5Bdirectory%5D=" + Uri.EscapeDataString(dir));
    Check("comandos del servidor (lista)", cmds?["data"] is JsonArray);
    var fs = await c.Api!.GetAsync("/api/fs/list?path=.&location%5Bdirectory%5D=" + Uri.EscapeDataString(dir));
    Check("archivos: listar la carpeta de trabajo", fs?["data"] is JsonArray);
}
finally
{
    await c.DeleteSessionAsync(sid);
    Check("borra la conversación de prueba (por su ID)", !c.Sessions.Any(s => s.Id == sid));
}
Console.WriteLine(fails == 0 ? "TODO OK" : $"{fails} FALLO(S)");
try { Directory.Delete(AppPaths.Root, true); } catch { }
return fails;
