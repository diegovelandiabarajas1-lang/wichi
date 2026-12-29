using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IPermissionService"/> que gestiona las solicitudes
/// de permiso del agente (Una vez / Siempre / Rechazar) usando los métodos existentes
/// de <see cref="AppController"/>.</summary>
public sealed class PermissionService : IPermissionService
{
    private readonly AppController _controller;

    public PermissionService(AppController controller)
    {
        _controller = controller;
    }

    public IReadOnlyList<PermissionRequest> Pending
    {
        get
        {
            var list = new List<PermissionRequest>();
            foreach (var p in _controller.Permissions)
            {
                list.Add(new PermissionRequest
                {
                    Id = p.Id,
                    SessionId = p.SessionId,
                    Action = p.Action,
                    Resources = p.Resources,
                    Message = p.Message
                });
            }
            return list;
        }
    }

    public async Task LoadPendingAsync()
    {
        await _controller.LoadAllPendingAsync();
    }

    public async Task<bool> ReplyAsync(string permissionId, string decision)
    {
        try
        {
            // Buscar el PermissionReq correspondiente en la colección de AppController
            foreach (var p in _controller.Permissions)
            {
                if (p.Id == permissionId)
                {
                    await _controller.ReplyPermissionAsync(p, decision);
                    return true;
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    public async Task AddAsync(PermissionRequest request)
    {
        try
        {
            // PermissionReq tiene constructor primario que requiere todos los parámetros
            var req = new PermissionReq(
                request.Id,
                request.SessionId,
                request.Action,
                request.Resources,
                request.Message
            );
            _controller.Permissions.Add(req);
        }
        catch { }
    }
}
