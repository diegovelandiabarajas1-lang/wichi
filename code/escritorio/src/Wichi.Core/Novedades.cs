namespace Wichi.Core;

/// <summary>Resultado de mirar qué novedades mostrar al abrir la app: hasta 10 releases (de la más nueva a la más vieja)
/// y cuántas quedaron fuera por el tope.</summary>
public sealed record NovedadesParaMostrar(List<ReleaseNote> Releases, int MasAntiguas);

/// <summary>Aviso de novedades al abrir la app: decide, a partir de las Releases de GitHub y de la última versión vista,
/// qué notas mostrar (si hay que mostrar algo). No sabe nada de interfaz: solo datos.</summary>
public static class Novedades
{
    public const int Tope = 10;

    /// <summary>
    /// null si no hay que mostrar el aviso esta vez (primera vez con esta función, ya está al día, o falló la consulta a GitHub).
    /// Cuando devuelve null por una falla de red, NO toca <see cref="Settings.UltimaVersionVista"/>, para reintentar la próxima vez.
    /// Cuando es la primera vez que existe esa persistencia, guarda la versión actual como «ya vista» sin mostrar nada (no inunda a quien instala por primera vez).
    /// Si hay novedades que mostrar, NO guarda todavía la versión como vista: eso lo hace quien muestre el aviso, al cerrarlo (<see cref="MarcarVista"/>).
    /// </summary>
    public static async Task<NovedadesParaMostrar?> QueMostrarAlAbrirAsync(Settings prefs, CancellationToken ct = default)
    {
        if (prefs.UltimaVersionVista.Length == 0)
        {
            // Primera vez que existe esta persistencia: usuario nuevo, o que viene de una versión sin esta función.
            prefs.UltimaVersionVista = Updater.CurrentText;
            prefs.Save();
            return null;
        }

        if (!Updater.TryParse(prefs.UltimaVersionVista, out var ultimaVista)) ultimaVista = new Version(0, 0);
        var instalada = Updater.Current;
        if (instalada <= ultimaVista) return null;   // nada nuevo instalado desde la última vez que se vio el aviso

        List<ReleaseNote> todas;
        try { todas = await Updater.GetAllReleasesCachedAsync(ct: ct).ConfigureAwait(false); }
        catch { return null; }   // sin internet o GitHub no respondió: no se muestra nada y no se actualiza "ya vista", para reintentar luego

        var nuevas = todas.Where(r => r.Ver > ultimaVista && r.Ver <= instalada).ToList();   // ya vienen ordenadas de más nueva a más vieja
        if (nuevas.Count == 0) return null;
        return nuevas.Count > Tope
            ? new NovedadesParaMostrar(nuevas.Take(Tope).ToList(), nuevas.Count - Tope)
            : new NovedadesParaMostrar(nuevas, 0);
    }

    /// <summary>Guarda la versión instalada como «ya vista» (al cerrar, o al mostrar, el aviso).</summary>
    public static void MarcarVista(Settings prefs)
    {
        prefs.UltimaVersionVista = Updater.CurrentText;
        prefs.Save();
    }
}
