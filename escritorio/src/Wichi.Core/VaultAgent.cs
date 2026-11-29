using System.Text;

namespace Wichi.Core;

/// <summary>
/// Prepara la bóveda para que el agente la use: una sección «Base de conocimiento» en su AGENTS.md y dos comandos (/nota, /buscar-en-mi-base).
/// Solo se llama si el usuario lo confirma. Se escribe entre marcas para poder actualizarla o quitarla sin tocar nada más del archivo.
/// </summary>
public static class VaultAgent
{
    public const string Begin = "<!-- wichi:base-de-conocimiento:inicio -->";
    public const string End = "<!-- wichi:base-de-conocimiento:fin -->";

    public static string Section() =>
        Begin + "\n" +
        "## Base de conocimiento\n\n" +
        "Tu carpeta de trabajo es la **base de conocimiento** del usuario: una bóveda de notas en Markdown compatible con Obsidian. Vive solo en este equipo.\n\n" +
        "**Convenciones**\n" +
        "- Cada nota es un archivo `.md`. El nombre del archivo (sin `.md`) es el título de la nota.\n" +
        "- Enlaza notas con dobles corchetes: `[[Nota]]`, con alias `[[Nota|texto]]`, a un título `[[Nota#Título]]` o a un párrafo `[[Nota#^id]]`. Incrusta con `![[Nota]]`.\n" +
        "- Etiquetas con `#etiqueta` y propiedades en un bloque YAML `---` al inicio de la nota (`tags`, `aliases`). Respétalas al editar.\n" +
        "- Los enlaces Markdown relativos (`[texto](carpeta/Nota.md)`) también valen.\n\n" +
        "**Cómo trabajar**\n" +
        "1. **Buscar antes de escribir:** busca con `grep` (o la herramienta de búsqueda) el tema y los enlaces entrantes (`[[Nombre de la nota]]`) para no duplicar notas.\n" +
        "2. **Crear una nota:** un archivo `.md` nuevo con un título `# …`, el contenido y enlaces `[[…]]` a las notas relacionadas. No pises una nota existente: si el nombre ya existe, añade a la existente o elige otro nombre.\n" +
        "3. **Editar:** haz cambios pequeños y conserva el frontmatter, las etiquetas y los enlaces. Si renombras o mueves una nota, actualiza los enlaces que la apuntan.\n" +
        "4. **Nunca** toques la carpeta `.obsidian` (es la configuración de Obsidian) ni `.trash`. Para «borrar» una nota, muévela a `.trash/` en vez de eliminarla, y **pide confirmación antes de borrar o de sobrescribir**.\n" +
        "5. **Privacidad:** el contenido de esta base es del usuario. No copies su contenido fuera de esta carpeta, no lo envíes a ningún servicio y no escribas fuera de ella salvo que el usuario lo pida y lo confirme.\n" +
        "6. Al terminar, dile al usuario qué notas leíste, creaste o cambiaste (con sus nombres).\n\n" +
        "Comandos: `/nota <tema>` crea o amplía una nota; `/buscar-en-mi-base <pregunta>` responde usando solo las notas.\n" +
        End + "\n";

    private const string NotaCmd =
        "---\ndescription: Crear o ampliar una nota en la base de conocimiento\n---\n" +
        "Crea o amplía una nota en la base de conocimiento sobre: $ARGUMENTS\n\n" +
        "Sigue la sección «Base de conocimiento» de AGENTS.md: busca primero si ya existe una nota del tema (no dupliques), escribe en Markdown con un título `# …`, enlaza con `[[…]]` a las notas relacionadas que existan, y al final di qué archivo creaste o cambiaste. No borres ni sobrescribas sin pedir confirmación.\n";

    private const string BuscarCmd =
        "---\ndescription: Responder usando solo las notas de la base de conocimiento\n---\n" +
        "Responde a esta pregunta usando SOLO lo que dicen las notas de la base de conocimiento: $ARGUMENTS\n\n" +
        "Busca en las notas (nombres, contenido, etiquetas y enlaces), lee las que correspondan y responde citando cada nota como `[[Nombre]]`. Si las notas no lo cubren, dilo claramente en vez de inventar. No modifiques ninguna nota.\n";

    private static string Strip(string text)
    {
        int a = text.IndexOf(Begin, StringComparison.Ordinal); if (a < 0) return text;
        int b = text.IndexOf(End, a, StringComparison.Ordinal); if (b < 0) return text;
        b += End.Length; if (b < text.Length && text[b] == '\n') b++;
        return (text[..a].TrimEnd('\n') + "\n" + text[b..]).TrimStart('\n');
    }

    /// <summary>Añade o actualiza la sección en AGENTS.md (no toca el resto del archivo) y crea los dos comandos si no existen.</summary>
    public static void Install(string vaultRoot)
    {
        var agents = Path.Combine(vaultRoot, "AGENTS.md");
        var cur = File.Exists(agents) ? File.ReadAllText(agents).Replace("\r\n", "\n") : "";
        var without = Strip(cur).TrimEnd('\n');
        File.WriteAllText(agents, (without.Length > 0 ? without + "\n\n" : "") + Section(), new UTF8Encoding(false));
        var dir = Path.Combine(vaultRoot, ".opencode", "commands"); Directory.CreateDirectory(dir);
        var n = Path.Combine(dir, "nota.md"); if (!File.Exists(n)) File.WriteAllText(n, NotaCmd, new UTF8Encoding(false));
        var b = Path.Combine(dir, "buscar-en-mi-base.md"); if (!File.Exists(b)) File.WriteAllText(b, BuscarCmd, new UTF8Encoding(false));
    }

    /// <summary>Quita solo lo que puso la app (la sección marcada y los dos comandos si siguen siendo los originales).</summary>
    public static void Remove(string vaultRoot)
    {
        var agents = Path.Combine(vaultRoot, "AGENTS.md");
        if (File.Exists(agents))
        {
            var rest = Strip(File.ReadAllText(agents).Replace("\r\n", "\n"));
            if (rest.Trim().Length == 0) File.Delete(agents); else File.WriteAllText(agents, rest.TrimEnd('\n') + "\n", new UTF8Encoding(false));
        }
        foreach (var (name, orig) in new[] { ("nota.md", NotaCmd), ("buscar-en-mi-base.md", BuscarCmd) })
        {
            var f = Path.Combine(vaultRoot, ".opencode", "commands", name);
            if (File.Exists(f) && File.ReadAllText(f).Replace("\r\n", "\n") == orig) File.Delete(f);
        }
        foreach (var d in new[] { Path.Combine(vaultRoot, ".opencode", "commands"), Path.Combine(vaultRoot, ".opencode") })
            try { if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
    }

    public static bool IsInstalled(string vaultRoot)
    {
        var agents = Path.Combine(vaultRoot, "AGENTS.md");
        return File.Exists(agents) && File.ReadAllText(agents).Contains(Begin);
    }
}
