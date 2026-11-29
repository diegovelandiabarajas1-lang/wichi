using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wichi.Core.Logging;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>ViewModel para la gestión de proveedores de tickets (Jira, Linear, GitHub Issues).</summary>
public partial class TicketProviderViewModel : ObservableObject
{
    private readonly ITicketProviderService _ticketService;
    private readonly IWichiLogger _logger;

    [ObservableProperty]
    private ObservableCollection<TicketProviderInfoCard> _providers = new();

    [ObservableProperty]
    private string _newProviderName = "";

    [ObservableProperty]
    private string _newProviderKind = "jira";

    [ObservableProperty]
    private string _newProviderUrl = "";

    [ObservableProperty]
    private string _newProviderProjectKey = "";

    [ObservableProperty]
    private string _newProviderToken = "";

    [ObservableProperty]
    private bool _newProviderEnabled = true;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = "Listo";

    public TicketProviderViewModel(ITicketProviderService ticketService, IWichiLogger logger)
    {
        _ticketService = ticketService;
        _logger = logger;
        _ = LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            Providers.Clear();
            foreach (var p in _ticketService.Providers)
            {
                Providers.Add(new TicketProviderInfoCard(p.Id, p.Name, p.Kind, p.BaseUrl, p.ProjectKey, p.Enabled));
            }
            Status = $"{Providers.Count} proveedor(es) configurado(s)";
        }
        catch (Exception ex)
        {
            _logger.Error("Error cargando proveedores de tickets", ex);
            Status = "Error al cargar";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddProviderAsync()
    {
        if (string.IsNullOrWhiteSpace(NewProviderName))
        {
            Status = "Ingresa un nombre para el proveedor";
            return;
        }
        if (string.IsNullOrWhiteSpace(NewProviderUrl))
        {
            Status = "Ingresa la URL del proveedor";
            return;
        }

        IsBusy = true;
        try
        {
            var id = System.Guid.NewGuid().ToString("N")[..8];
            var provider = new TicketProviderInfo(
                id,
                NewProviderName,
                NewProviderKind,
                NewProviderUrl,
                string.IsNullOrWhiteSpace(NewProviderProjectKey) ? null : NewProviderProjectKey,
                string.IsNullOrWhiteSpace(NewProviderToken) ? null : NewProviderToken,
                NewProviderEnabled
            );
            await _ticketService.UpsertProviderAsync(provider);
            await LoadAsync();
            NewProviderName = "";
            NewProviderUrl = "";
            NewProviderProjectKey = "";
            NewProviderToken = "";
            Status = "Proveedor agregado";
        }
        catch (Exception ex)
        {
            _logger.Error("Error agregando proveedor de tickets", ex);
            Status = "Error al agregar";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RemoveProviderAsync(string id)
    {
        IsBusy = true;
        try
        {
            await _ticketService.RemoveProviderAsync(id);
            await LoadAsync();
            Status = "Proveedor eliminado";
        }
        catch (Exception ex)
        {
            _logger.Error("Error eliminando proveedor", ex);
            Status = "Error al eliminar";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task TestProviderAsync(string id)
    {
        IsBusy = true;
        try
        {
            var result = await _ticketService.TestProviderAsync(id);
            Status = result.Success ? $"✅ {result.Message}" : $"❌ {result.Message}";
        }
        catch (Exception ex)
        {
            _logger.Error("Error probando proveedor", ex);
            Status = "Error al probar";
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed record TicketProviderInfoCard(
    string Id,
    string Name,
    string Kind,
    string BaseUrl,
    string? ProjectKey,
    bool Enabled
);
