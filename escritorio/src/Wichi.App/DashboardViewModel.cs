using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wichi.Core;
using Wichi.Core.Logging;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>ViewModel del panel de control del agente (Dashboard de estado).
/// Muestra: sesiones activas, permisos pendientes, descargas, estado de la VM, uso de tokens.</summary>
public partial class DashboardViewModel : ObservableObject
{
    private readonly AppController _controller;
    private readonly ISessionService _sessionService;
    private readonly IPermissionService _permissionService;
    private readonly IAuditLogService _auditService;
    private readonly IWichiLogger _logger;

    [ObservableProperty]
    private int _activeSessions;

    [ObservableProperty]
    private int _pendingPermissions;

    [ObservableProperty]
    private int _runningDownloads;

    [ObservableProperty]
    private bool _vmActive;

    [ObservableProperty]
    private long _tokensUsedToday;

    [ObservableProperty]
    private string _vmStatus = "Desconocido";

    [ObservableProperty]
    private ObservableCollection<PermissionRequestCard> _pendingPermissionsList = new();

    public DashboardViewModel(
        AppController controller,
        ISessionService sessionService,
        IPermissionService permissionService,
        IAuditLogService auditService,
        IWichiLogger logger)
    {
        _controller = controller;
        _sessionService = sessionService;
        _permissionService = permissionService;
        _auditService = auditService;
        _logger = logger;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsBusy = true;
        try
        {
            await _sessionService.LoadSessionsAsync();
            await _permissionService.LoadPendingAsync();

            ActiveSessions = _sessionService.Sessions.Count;
            PendingPermissions = _permissionService.Pending.Count;
            PendingPermissionsList.Clear();
            foreach (var p in _permissionService.Pending)
            {
                PendingPermissionsList.Add(new PermissionRequestCard(p.Id, p.SessionId, p.Action, p.Message));
            }

            // Tokens usados hoy (desde el logger de uso)
            var today = System.DateTimeOffset.Now.Date;
            _tokensUsedToday = 0; // placeholder: se puede llenar desde UsageViewModel si existe

            // Estado de la VM
            VmActive = _controller.VmActiva;
            VmStatus = _controller.VmActiva ? "Activo" : "Inactivo";
            Status = "Panel actualizado";
        }
        catch (Exception ex)
        {
            _logger.Error("Error cargando dashboard del agente", ex);
            Status = "Error al cargar datos";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = "Listo";
}

public sealed record PermissionRequestCard(
    string Id,
    string SessionId,
    string Action,
    string Message
);
