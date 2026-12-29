namespace Wichi.Core.Services;

/// <summary>Contrato para el historial de auditoría del agente.</summary>
public interface IAuditLogService
{
    /// <summary>Registra una acción del agente en el historial de auditoría.</summary>
    Task LogAsync(string sessionId, string action, string details, string? actor = null);

    /// <summary>Obtiene el historial de auditoría filtrado.</summary>
    Task<IReadOnlyList<AuditLogEntry>> GetLogsAsync(string? sessionId = null, string? action = null, int limit = 100);

    /// <summary>Obtiene el historial de una sesión específica.</summary>
    Task<IReadOnlyList<AuditLogEntry>> GetLogsForSessionAsync(string sessionId);

    /// <summary>Exporta el historial a formato JSON.</summary>
    Task<string> ExportToJsonAsync(string? sessionId = null);
}

/// <summary>Una entrada del historial de auditoría.</summary>
public sealed record AuditLogEntry(
    string Id,
    DateTimeOffset Timestamp,
    string SessionId,
    string Action,
    string Details,
    string? Actor
);
