namespace Wichi.Core.Services;

/// <summary>Contrato para el panel de control del agente (Dashboard).</summary>
public interface IDashboardService
{
    /// <summary>Número de sesiones activas.</summary>
    int ActiveSessions { get; }

    /// <summary>Número de permisos pendientes.</summary>
    int PendingPermissions { get; }

    /// <summary>Número de descargas en curso.</summary>
    int RunningDownloads { get; }

    /// <summary>¿La VM está activa?</summary>
    bool VmActive { get; }

    /// <summary>Estado de la VM como texto.</summary>
    string VmStatus { get; }

    /// <summary>Tokens usados hoy.</summary>
    long TokensUsedToday { get; }

    /// <summary>Refresca los datos del panel.</summary>
    Task RefreshAsync();
}
