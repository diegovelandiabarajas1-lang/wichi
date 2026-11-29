using System.Collections.Generic;
using System.Threading.Tasks;

namespace Wichi.Core.Services;

/// <summary>Contrato para gestión de sesiones de chat.</summary>
public interface ISessionService
{
    /// <summary>Sesión actualmente activa (null si ninguna).</summary>
    SessionInfo? Current { get; }

    /// <summary>Lista de sesiones conocidas.</summary>
    IReadOnlyList<SessionInfo> Sessions { get; }

    /// <summary>Carga las sesiones desde el servidor.</summary>
    Task LoadSessionsAsync();

    /// <summary>Crea una nueva sesión.</summary>
    /// <param name="title">Título opcional de la sesión.</param>
    Task<string?> CreateSessionAsync(string? title = null);

    /// <summary>Cambia a una sesión existente por su ID.</summary>
    /// <param name="sessionId">ID de la sesión.</param>
    Task<bool> SwitchSessionAsync(string sessionId);

    /// <summary>Renombra una sesión existente.</summary>
    Task<bool> RenameSessionAsync(string sessionId, string newTitle);

    /// <summary>Elimina una sesión.</summary>
    Task<bool> DeleteSessionAsync(string sessionId);
}
