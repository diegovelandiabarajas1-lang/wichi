using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wichi.Core;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>ViewModel de ejemplo para la sección de Actualizaciones.
/// Sigue MVVM con CommunityToolkit.Mvvm y consume <see cref="IUpdateService"/> de la capa de aplicación.</summary>
public partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateService _updateService;
    private readonly INotifier? _notifier;

    [ObservableProperty]
    private string _status = "Listo para buscar actualizaciones";

    [ObservableProperty]
    private double _progress;

    [ObservableProperty]
    private bool _isBusy;

    public UpdateViewModel(IUpdateService updateService, INotifier? notifier = null)
    {
        _updateService = updateService;
        _notifier = notifier;
    }

    [RelayCommand]
    private async Task CheckUpdatesAsync()
    {
        IsBusy = true;
        try
        {
            Status = "Buscando actualizaciones...";
            var update = await _updateService.CheckForUpdatesAsync(typeof(UpdateViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0");
            if (update == null)
            {
                Status = "Ya tienes la última versión.";
                _notifier?.Notify("Wichi", "Ya tienes la última versión.");
            }
            else
            {
                Status = $"Nueva versión disponible: {update.Version}";
                _notifier?.Notify("Wichi", $"Hay una versión nueva: {update.Version}");
            }
        }
        catch (Exception ex)
        {
            Status = "Error al buscar actualizaciones.";
            _notifier?.Notify("Wichi", $"Error: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DownloadUpdateAsync(UpdateInfo update)
    {
        IsBusy = true;
        Progress = 0;
        try
        {
            Status = $"Descargando {update.Version}...";
            var script = await _updateService.DownloadAndVerifyUpdateAsync(
                update,
                new Progress<double>(p => Progress = p));
            Status = "Listo: actualización descargada y verificada.";
            _notifier?.Notify("Wichi", "Actualización lista para instalarse.");
        }
        catch (Exception ex)
        {
            Status = "Error al descargar actualización.";
            _notifier?.Notify("Wichi", $"Error: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
