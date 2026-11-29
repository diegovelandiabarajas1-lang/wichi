using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Una aplicación instalable en el escritorio virtual (ver D:\Wichi\pantalla\README.md «Instalar aplicaciones»).</summary>
public sealed record CatalogoApp(string Id, string Nombre, string Descripcion, string Url, string Sha256, string Tipo, string Ejecutable, string[] Args, int MaxMB);

public sealed record CatalogoProgreso(string Fase, double? Fraccion);

/// <summary>
/// Catálogo PROPIO de aplicaciones instalables en el escritorio virtual (la VM «pantalla»): el agente solo puede pedir el
/// <c>id</c> de una entrada de aquí; la URL y la huella SHA-256 las fija esta clase (calculándola ella misma al agregar la
/// app), nunca el agente ni un texto suyo. Vive en un JSON en la carpeta de datos de la app, no en pantalla.ps1: al crear o
/// recrear la VM se monta de solo lectura con «pantalla.ps1 iniciar -Catalogo &lt;este archivo&gt;» (ver LocalStack.CrearVmAsync).
/// </summary>
public sealed class VmCatalogo
{
    public static string FilePath => Path.Combine(AppPaths.Root, "pantalla-catalogo.json");
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public List<CatalogoApp> Cargar()
    {
        try
        {
            if (!File.Exists(FilePath)) return new();
            var res = new List<CatalogoApp>();
            foreach (var x in (JsonNode.Parse(File.ReadAllText(FilePath)) as JsonArray) ?? new JsonArray())
            {
                if (x is not JsonObject o) continue;
                res.Add(new(o.Str("id"), o.Str("nombre"), o.Str("descripcion"), o.Str("url"), o.Str("sha256"), o.Str("tipo"), o.Str("ejecutable"),
                    (o["args"] as JsonArray)?.OfType<JsonValue>().Select(v => v.ToString()).ToArray() ?? Array.Empty<string>(),
                    o["maxMB"] is JsonValue mv && mv.TryGetValue<int>(out var m) ? m : 300));
            }
            return res;
        }
        catch { return new(); }
    }

    private static void Guardar(List<CatalogoApp> lista)
    {
        Directory.CreateDirectory(AppPaths.Root);
        var arr = new JsonArray();
        foreach (var a in lista)
            arr.Add(new JsonObject {
                ["id"] = a.Id, ["nombre"] = a.Nombre, ["descripcion"] = a.Descripcion, ["url"] = a.Url, ["sha256"] = a.Sha256,
                ["tipo"] = a.Tipo, ["ejecutable"] = a.Ejecutable, ["args"] = new JsonArray(a.Args.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()), ["maxMB"] = a.MaxMB,
            });
        File.WriteAllText(FilePath, arr.ToJsonString());
    }

    /// <summary>La ruta a pasar como «-Catalogo» a pantalla.ps1, o null si no has agregado ninguna app propia (así no se monta nada de más).</summary>
    public string? RutaSiHayApps() => Cargar().Count > 0 ? FilePath : null;

    private static string TipoDe(string url) =>
        url.EndsWith(".tar.xz", StringComparison.OrdinalIgnoreCase) ? "tar.xz" :
        url.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase) ? "tar.gz" :
        url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? "zip" : "";

    private static string Slug(string nombre)
    {
        var s = new string(nombre.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        while (s.Contains("--")) s = s.Replace("--", "-");
        return s.Trim('-');
    }

    /// <summary>Descarga la app UNA vez para sacarle la huella SHA-256 de verdad (a la persona nunca se le pide que la calcule)
    /// y la agrega al catálogo propio. Rechaza direcciones que no sean https y archivos más grandes que «maxMB» (se detiene
    /// en cuanto lo nota, sin terminar de bajarlo).</summary>
    public async Task<(CatalogoApp? app, string? error)> AgregarAsync(string nombre, string descripcion, string url, string ejecutable, string[] args, int maxMB, IProgress<CatalogoProgreso>? progress = null, CancellationToken ct = default)
    {
        nombre = nombre.Trim(); url = url.Trim(); ejecutable = ejecutable.Trim().TrimStart('/');
        if (nombre.Length == 0) return (null, "Falta el nombre.");
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return (null, "La dirección debe empezar por https:// (una conexión sin cifrar no se acepta).");
        var tipo = TipoDe(url);
        if (tipo.Length == 0) return (null, "No reconozco el tipo de archivo: la dirección debe terminar en .zip, .tar.gz, .tgz o .tar.xz.");
        if (ejecutable.Length == 0) return (null, "Falta indicar qué archivo dentro del paquete es el programa (por ejemplo «carpeta/programa»).");
        // 600 MB: el mismo tope que valida mcp-pantalla.mjs (validarEntrada) dentro de la VM. Si se pide más, el
        // servidor de la VM descarta la entrada en silencio (solo avisa en su propio log) y el agente nunca la ve.
        if (maxMB is < 1 or > 600) return (null, "El tamaño máximo debe estar entre 1 y 600 MB (es el límite que acepta el escritorio virtual).");

        var lista = Cargar();
        var baseId = Slug(nombre); if (baseId.Length == 0) baseId = "app";
        var id = baseId; var n = 1; while (lista.Any(a => a.Id == id)) id = baseId + "-" + ++n;

        progress?.Report(new("Descargando para calcular su huella…", 0));
        var tmp = Path.Combine(Path.GetTempPath(), "wichi-vm-app-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!resp.IsSuccessStatusCode) return (null, $"El servidor respondió {(int)resp.StatusCode} al pedir el archivo.");
            var total = resp.Content.Headers.ContentLength ?? 0;
            if (total > (long)maxMB * 1024 * 1024) return (null, $"El archivo pesa más de los {maxMB} MB indicados (anunciado: {total / 1024 / 1024} MB).");
            using var sha = SHA256.Create();
            {
                await using var dst = File.Create(tmp);
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                var buf = new byte[262144]; long got = 0; int leido;
                while ((leido = await src.ReadAsync(buf, ct)) > 0)
                {
                    got += leido;
                    if (got > (long)maxMB * 1024 * 1024) return (null, $"El archivo supera los {maxMB} MB indicados: se detuvo la descarga.");
                    sha.TransformBlock(buf, 0, leido, null, 0);
                    await dst.WriteAsync(buf.AsMemory(0, leido), ct);
                    if (total > 0) progress?.Report(new("Descargando para calcular su huella…", got / (double)total));
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            }
            var hash = Convert.ToHexString(sha.Hash!).ToLowerInvariant();
            var app = new CatalogoApp(id, nombre, descripcion, url, hash, tipo, ejecutable, args, maxMB);
            lista.Add(app);
            Guardar(lista);
            progress?.Report(new("Listo", 1));
            return (app, null);
        }
        catch (OperationCanceledException) { return (null, "Se canceló."); }
        catch (Exception e) { return (null, "No pude comprobar el archivo: " + e.Message); }
        finally { try { File.Delete(tmp); } catch { } }
    }

    public void Quitar(string id)
    {
        var lista = Cargar();
        lista.RemoveAll(a => a.Id == id);
        Guardar(lista);
    }
}
