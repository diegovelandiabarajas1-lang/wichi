using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wichi.Core;
using Wichi.Core.Logging;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>ViewModel del historial de auditoría del agente.
/// Muestra qué hizo el agente en sesiones pasadas: archivos creados, herramientas ejecutadas, permisos concedidos.</summary>
public partial class AuditLogViewModel : ObservableObject
{
    private readonly IAuditLogService _auditService;
    private readonly IWichiLogger _logger;

    [ObservableProperty]
    private ObservableCollection<AuditLogEntryViewModel> _entries = new();

    [ObservableProperty]
    private string _sessionFilter = "";

    [ObservableProperty]
    private string _actionFilter = "";

    [ObservableProperty]
    private int _limit = 100;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = "Listo";

    public AuditLogViewModel(IAuditLogService auditService, IWichiLogger logger)
    {
        _auditService = auditService;
        _logger = logger;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var entries = await _auditService.GetLogsAsync(
                string.IsNullOrWhiteSpace(SessionFilter) ? null : SessionFilter,
                string.IsNullOrWhiteSpace(ActionFilter) ? null : ActionFilter,
                Limit);
            Entries.Clear();
            foreach (var e in entries)
            {
                Entries.Add(new AuditLogEntryViewModel(
                    e.Id,
                    e.Timestamp,
                    e.SessionId,
                    e.Action,
                    e.Details,
                    e.Actor
                ));
            }
            Status = $"{Entries.Count} entradas cargadas";
        }
        catch (Exception ex)
        {
            _logger.Error("Error cargando historial de auditoría", ex);
            Status = "Error al cargar";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportAsync()
    {
        try
        {
            var json = await _auditService.ExportToJsonAsync(string.IsNullOrWhiteSpace(SessionFilter) ? null : SessionFilter);
            var path = System.IO.Path.Combine(
                System.IO.Path.Combine(AppPaths.Root, "logs"),
                $"audit-export-{System.DateTimeOffset.Now:yyyyMMdd-HHmmss}.json");
            System.IO.File.WriteAllText(path, json);
            Status = $"Exportado a {path}";
        }
        catch (Exception ex)
        {
            _logger.Error("Error exportando historial de auditoría", ex);
            Status = "Error al exportar";
        }
    }

    [RelayCommand]
    private async Task ClearFiltersAsync()
    {
        SessionFilter = "";
        ActionFilter = "";
        await LoadAsync();
    }
}

public sealed record AuditLogEntryViewModel(
    string Id,
    System.DateTimeOffset Timestamp,
    string SessionId,
    string Action,
    string Details,
    string? Actor
);
