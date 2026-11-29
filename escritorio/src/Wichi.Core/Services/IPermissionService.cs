using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Contrato para gestionar solicitudes de permiso del agente (Una vez / Siempre / Rechazar).</summary>
public interface IPermissionService
{
    /// <summary>Lista de permisos pendientes de responder.</summary>
    IReadOnlyList<PermissionRequest> Pending { get; }

    /// <summary>Carga los permisos pendientes desde el servidor.</summary>
    Task LoadPendingAsync();

    /// <summary>Responde a una solicitud de permiso.</summary>
    /// <param name="permissionId">ID del permiso.</param>
    /// <param name="decision">«una vez», «siempre» o «rechazar».</param>
    Task<bool> ReplyAsync(string permissionId, string decision);

    /// <summary>Añade una solicitud de permiso (llamada por el servidor cuando el agente pide algo).</summary>
    Task AddAsync(PermissionRequest request);
}
