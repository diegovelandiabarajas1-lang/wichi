namespace Wichi.Core;

/// <summary>Un proveedor de modelos que se puede elegir al configurar Wichi, con la guía para conseguir su clave.</summary>
public sealed record ProveedorClave(string Id, string Nombre, bool Recomendado, string Prefijo, string Url, string Ejemplo, IReadOnlyList<string> Pasos, string? Modelo = null)
{
    public override string ToString() => Recomendado ? Nombre + " (recomendado)" : Nombre;

    /// <summary>null si la clave tiene la forma esperada; si no, qué revisar. No comprueba que el proveedor la acepte.</summary>
    public string? Validar(string clave)
    {
        var k = clave.Trim();
        if (k.Length < 12 || k.Any(char.IsWhiteSpace)) return "Esa clave parece incompleta. Cópiala entera, sin espacios.";
        return k.StartsWith(Prefijo, StringComparison.Ordinal) ? null : $"Las claves de {Nombre} empiezan por «{Prefijo}».";
    }
}

public static class CatalogoProveedores
{
    public static readonly IReadOnlyList<ProveedorClave> Todos = new[]
    {
        new ProveedorClave("nvidia", "NVIDIA", true, "nvapi-", "https://build.nvidia.com/settings/api-keys", "nvapi-…",
            new[] { "Entra o crea tu cuenta (es gratis).", "Pulsa «Generate API Key».", "Copia la clave que empieza por «nvapi-» y pégala aquí." }),
        new ProveedorClave("openai", "OpenAI", false, "sk-", "https://platform.openai.com/api-keys", "sk-…",
            new[] { "Entra en tu cuenta de OpenAI.", "Pulsa «Create new secret key». El uso se cobra aparte de ChatGPT.", "Copia la clave que empieza por «sk-» y pégala aquí." }, "gpt-4o-mini"),
        new ProveedorClave("anthropic", "Anthropic (Claude)", false, "sk-ant-", "https://console.anthropic.com/settings/keys", "sk-ant-…",
            new[] { "Entra en la consola de Anthropic.", "Pulsa «Create Key». El uso se cobra por separado.", "Copia la clave que empieza por «sk-ant-» y pégala aquí." }, "claude-sonnet-5-6"),
    };

    public static ProveedorClave Por(string? id) => Todos.FirstOrDefault(p => p.Id == id) ?? Todos[0];

    private const string Activo = "proveedor:activo";
    private static string Llave(string id) => "proveedor:clave:" + id;

    public static void Guardar(ISecretStore s, ProveedorClave p, string clave) { s.Set(Llave(p.Id), clave.Trim()); s.Set(Activo, p.Id); }

    /// <summary>El proveedor elegido y su clave, o null si todavía no se ha puesto ninguna.</summary>
    public static (ProveedorClave Proveedor, string Clave)? Guardado(ISecretStore s)
    {
        var id = s.Get(Activo);
        if (string.IsNullOrEmpty(id)) return null;
        var k = s.Get(Llave(id));
        return string.IsNullOrEmpty(k) ? null : (Por(id), k);
    }
}
