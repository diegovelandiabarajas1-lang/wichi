using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Estado de un servidor monitorizado por Wichi Oncall.</summary>
public sealed class ServerHealthInfo
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public bool IsHealthy { get; set; }
    public int ConsecutiveFailures { get; set; }
    public DateTimeOffset LastCheck { get; set; }
    public DateTimeOffset? LastSuccess { get; set; }
    public DateTimeOffset? LastFailure { get; set; }
    public string? LastError { get; set; }
}

/// <summary>Contrato para Wichi Oncall: monitorea servidores y responde ante incidentes.</summary>
public interface IWichiOncallService
{
    /// <summary>¿Está activado el monitoreo automático?</summary>
    bool IsEnabled { get; }

    /// <summary>Intervalo de comprobación en segundos.</summary>
    int CheckIntervalSeconds { get; }

    /// <summary>Número de fallos consecutivos antes de considerar un servidor caído.</summary>
    int FailureThreshold { get; }

    /// <summary>Lista de servidores y su estado de salud actual.</summary>
    IReadOnlyList<ServerHealthInfo> ServerHealth { get; }

    /// <summary>Inicia el monitoreo periódico.</summary>
    Task StartAsync();

    /// <summary>Detiene el monitoreo periódico.</summary>
    Task StopAsync();

    /// <summary>Fuerza una comprobación inmediata de todos los servidores.</summary>
    Task CheckAllAsync();

    /// <summary>Intenta recuperar un servidor caído (reiniciar contenedor, etc.). Devuelve si tuvo éxito.</summary>
    Task<bool> TryRecoverAsync(string serverUrl);

    /// <summary>Cambia la configuración de monitoreo.</summary>
    Task ConfigureAsync(bool enabled, int checkIntervalSeconds, int failureThreshold);
}
