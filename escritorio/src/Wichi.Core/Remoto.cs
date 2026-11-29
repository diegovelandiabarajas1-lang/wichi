using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Resultado de una orden de «acceso desde fuera de casa» (Tailscale). Los textos vienen en español listos para mostrar.</summary>
public sealed record RemotoInfo(bool Ok, string Estado, string Url, bool Publicado, bool ExpuestoAInternet, string Mensaje, string Codigo, string Ayuda, string AuthUrl, string Aviso)
{
    public static RemotoInfo Error(string m) => new(false, "", "", false, false, m, "", "", "", "");
}

/// <summary>
/// Acceso desde fuera de casa: Tailscale es una red privada entre TUS dispositivos; el móvil llega al Motor por una dirección https que solo existe
/// dentro de esa red (sin abrir puertos del router y sin «funnel»). El trabajo lo hace entorno\remoto.mjs (con Node); esto solo lo llama y traduce.
/// </summary>
public static class Remoto
{
    public const int Puerto = 4097;

    /// <summary>Ruta de remoto.mjs: variable WICHI_ENTORNO_DIR, la carpeta «entorno» junto a la app, o la de desarrollo.</summary>
    public static string? Script()
    {
        var cand = new List<string>();
        var env = Environment.GetEnvironmentVariable("WICHI_ENTORNO_DIR");
        if (!string.IsNullOrWhiteSpace(env)) cand.Add(Path.Combine(env, "remoto.mjs"));
        var b = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, '/');
        cand.Add(Path.Combine(b, "entorno", "remoto.mjs"));
        cand.Add(Path.Combine(Path.GetDirectoryName(b) ?? b, "entorno", "remoto.mjs"));
        cand.Add(@"D:\Wichi\entorno\remoto.mjs");
        return cand.FirstOrDefault(File.Exists);
    }

    /// <summary>Node: el portátil que viene en el paquete («node») o el del sistema.</summary>
    public static string Node()
    {
        var b = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, '/');
        foreach (var p in new[] { Path.Combine(b, "node", "node.exe"), Path.Combine(b, "node", "bin", "node"), Path.Combine(b, "node", "node") })
            if (File.Exists(p)) return p;
        return "node";
    }

    /// <summary>Traduce el JSON que imprime remoto.mjs. Público para probarlo sin Tailscale.</summary>
    public static RemotoInfo Parse(string? json)
    {
        try
        {
            var o = JsonNode.Parse(json ?? "") as JsonObject;
            if (o == null) return RemotoInfo.Error("Respuesta vacía.");
            string S(string k) => o[k]?.ToString() ?? "";
            bool B(string k) => o[k]?.GetValue<bool>() ?? false;
            var ok = B("ok");
            var estado = S("estado");
            var msg = ok ? Mensaje(estado, B("publicado"), S("url")) : (S("error").Length > 0 ? S("error") : "No se pudo completar.");
            if (ok && S("mensaje").Length > 0) msg = S("mensaje");
            return new RemotoInfo(ok, estado, S("url"), B("publicado"), B("expuestoAInternet"), msg, S("codigo"), S("ayuda").Length > 0 ? S("ayuda") : S("descarga"), S("authUrl").Length > 0 ? S("authUrl") : S("url") , S("aviso"));
        }
        catch { return RemotoInfo.Error("No entendí la respuesta de Tailscale."); }
    }

    public static string Mensaje(string estado, bool publicado, string url) => estado switch
    {
        "sin-instalar" => "Tailscale no está instalado en este equipo.",
        "sin-sesion" => "Falta entrar a tu cuenta de Tailscale.",
        "esperando-aprobacion" => "Tu cuenta de Tailscale debe aprobar este equipo.",
        "detenido" => "Tailscale está apagado. Ábrelo desde el menú de aplicaciones.",
        "conectado" when publicado => "Activo: el celular puede entrar en " + url,
        "conectado" => "Tailscale está conectado. Falta activar el acceso desde fuera.",
        _ => "",
    };

    public static async Task<RemotoInfo> RunAsync(string accion)
    {
        var script = Script();
        if (script == null) return RemotoInfo.Error("No encuentro la herramienta de acceso remoto (entorno\\remoto.mjs) en este equipo.");
        try
        {
            var psi = new ProcessStartInfo(Node()) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
            psi.ArgumentList.Add(script); psi.ArgumentList.Add(accion); psi.ArgumentList.Add("--puerto"); psi.ArgumentList.Add(Puerto.ToString());
            using var p = Process.Start(psi)!;
            var salida = p.StandardOutput.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await p.WaitForExitAsync(cts.Token);
            var txt = (await salida).Trim();
            var linea = txt.Split('\n').LastOrDefault(l => l.TrimStart().StartsWith('{')) ?? "";
            return Parse(linea);
        }
        catch (Exception e) { return RemotoInfo.Error("No se pudo ejecutar: " + e.Message); }
    }
}
