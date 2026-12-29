using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IDashboardService"/> que obtiene métricas del
/// estado actual de Wichi desde <see cref="AppController"/>.</summary>
public sealed class DashboardService : IDashboardService
{
    private readonly AppController _controller;

    public DashboardService(AppController controller)
    {
        _controller = controller;
    }

    public int ActiveSessions => _controller.Sessions.Count;

    public int PendingPermissions => _controller.Permissions.Count;

    public int RunningDownloads => 0; // placeholder: se puede llenar desde OwnStack si existe

    public bool VmActive => _controller.VmActiva;

    public string VmStatus => _controller.VmActiva ? "Activo" : "Inactivo";

    public long TokensUsedToday => 0; // placeholder: se puede llenar desde UsageLedger si existe

    public Task RefreshAsync()
    {
        return _controller.LoadSessionsAsync();
    }
}
