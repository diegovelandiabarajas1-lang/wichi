using System.Text;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>
/// Wichi Identity en la base de conocimiento: cada perfil tiene su nota en «Identidades/» de la bóveda activa.
/// La nota manda: lo que escribas en ella se copia al perfil, y de ahí lo recibe el modelo al hablar con esa persona.
/// </summary>
public static class NotasIdentidad
{
    public const string Carpeta = "Identidades";
    private const string Marca = "wichi_perfil: ";

    public static string? Buscar(string raiz, string id)
    {
        var dir = Path.Combine(raiz, Carpeta);
        if (!Directory.Exists(dir)) return null;
        return Directory.EnumerateFiles(dir, "*.md").FirstOrDefault(f => Cabecera(File.ReadAllText(f)).id == id);
    }

    /// <summary>Separa la cabecera (entre «---») del texto de la nota.</summary>
    private static (string id, string cuerpo) Cabecera(string texto)
    {
        var t = texto.Replace("\r\n", "\n");
        if (!t.StartsWith("---\n")) return ("", t.Trim());
        var fin = t.IndexOf("\n---", 3, StringComparison.Ordinal);
        if (fin < 0) return ("", t.Trim());
        var id = t[4..fin].Split('\n').FirstOrDefault(l => l.StartsWith(Marca))?[Marca.Length..].Trim() ?? "";
        return (id, t[(fin + 4)..].Trim());
    }

    public static string Leer(string archivo) => Cabecera(File.ReadAllText(archivo)).cuerpo;

    /// <summary>Crea la nota del perfil o cambia su texto. Devuelve la ruta. No pisa notas que no sean de ese perfil.</summary>
    public static string Escribir(string raiz, string id, string nombre, string cuerpo)
    {
        var archivo = Buscar(raiz, id);
        if (archivo == null)
        {
            var dir = Path.Combine(raiz, Carpeta);
            Directory.CreateDirectory(dir);
            var limpio = string.Concat(nombre.Split(Path.GetInvalidFileNameChars())).Trim().TrimEnd('.');
            if (limpio.Length == 0) limpio = "Perfil";
            archivo = Path.Combine(dir, limpio + ".md");
            for (var n = 2; File.Exists(archivo); n++) archivo = Path.Combine(dir, $"{limpio} {n}.md");
        }
        var texto = cuerpo.Trim().Length > 0 ? cuerpo.Trim() : "# " + nombre;
        File.WriteAllText(archivo, $"---\n{Marca}{id}\n---\n\n{texto}\n", new UTF8Encoding(false));
        return archivo;
    }
}

public sealed partial class AppController
{
    /// <summary>Perfil elegido a mano (Identity sin voz): acompaña a tus mensajes hasta que lo quites.</summary>
    public string PerfilActivo => _settings.PerfilActivo;
    public string PerfilActivoNombre => _settings.PerfilActivoNombre;

    public void UsarPerfil(string id, string nombre)
    {
        _settings.PerfilActivo = id; _settings.PerfilActivoNombre = nombre; _settings.Save();
        OnPropertyChanged(nameof(PerfilActivo));
    }

    /// <summary>La bóveda activa, cargándola si hace falta; null si no usas base de conocimiento.</summary>
    public Vault? BaseDeConocimiento() { EnsureVaultLoaded(); return CurrentVault; }

    private readonly Dictionary<string, string> _notaEnviada = new();

    /// <summary>Copia la nota de la base de conocimiento al perfil, si cambió. Sin bóveda o sin nota no hace nada.</summary>
    public async Task SincronizarNotaAsync(string id)
    {
        if (Api is not { } a || BaseDeConocimiento() is not { } v) return;
        try
        {
            if (NotasIdentidad.Buscar(v.Root, id) is not { } archivo) return;
            var nota = NotasIdentidad.Leer(archivo);
            var clave = a.Base + "|" + id;
            if (_notaEnviada.TryGetValue(clave, out var antes) && antes == nota) return;
            await a.PutAsync($"/api/voz/perfil/{id}", new JsonObject { ["nota"] = nota });
            _notaEnviada[clave] = nota;
        }
        catch { /* sin voz en el servidor o nota ilegible: el mensaje sale igual */ }
    }
}
