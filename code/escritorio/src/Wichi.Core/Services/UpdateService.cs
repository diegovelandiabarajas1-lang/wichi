using System.Threading;
using System.Threading.Tasks;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IUpdateService"/> que delega en <see cref="Updater"/>
/// y registra cada paso con <see cref="IWichiLogger"/>.</summary>
public sealed class UpdateService : IUpdateService
{
    private readonly IWichiLogger _logger;

    public UpdateService(IWichiLogger logger)
    {
        _logger = logger;
    }

    public async Task<UpdateInfo?> CheckForUpdatesAsync(string currentVersion)
    {
        try
        {
            _logger.Info($"Buscando actualizaciones (versión actual: {currentVersion}).");
            var update = await Updater.CheckAsync();
            if (update == null)
            {
                _logger.Info("Ya tienes la última versión.");
                return null;
            }
            _logger.Info($"Versión nueva disponible: {update.Version} (tienes {currentVersion}).");
            return update;
        }
        catch (Exception ex)
        {
            _logger.Error("No se pudo buscar actualizaciones", ex);
            throw;
        }
    }

    public async Task<string> DownloadAndVerifyUpdateAsync(UpdateInfo update, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        try
        {
            _logger.Info($"Descargando actualización {update.Version} desde {update.Url}.");
            var script = await Updater.DownloadAsync(update, progress, ct);
            _logger.Info($"Actualización descargada y verificada. Script listo: {script}");
            return script;
        }
        catch (Exception ex)
        {
            _logger.Error($"Fallo al descargar o verificar la actualización {update.Version}", ex);
            throw;
        }
    }
}
