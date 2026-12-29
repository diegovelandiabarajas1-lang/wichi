namespace Wichi.Core.Services;

/// <summary>Contrato para comprobar, descargar y verificar integridad de actualizaciones de Wichi.</summary>
public interface IUpdateService
{
    /// <summary>Busca si hay una versión nueva publicada en GitHub.</summary>
    /// <param name="currentVersion">Versión instalada, p. ej. «0.5.65».</param>
    /// <returns>La versión nueva si existe, null si ya tienes la última.</returns>
    Task<UpdateInfo?> CheckForUpdatesAsync(string currentVersion);

    /// <summary>Descarga la actualización y verifica su integridad (SHA-256).</summary>
    /// <param name="update">Información de la versión nueva.</param>
    /// <param name="progress">Progreso de descarga (0..1).</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <returns>Ruta del script de actualización listo para ejecutar.</returns>
    Task<string> DownloadAndVerifyUpdateAsync(UpdateInfo update, IProgress<double>? progress = null, CancellationToken ct = default);
}
