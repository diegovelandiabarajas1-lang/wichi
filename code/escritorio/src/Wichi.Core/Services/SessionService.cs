using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="ISessionService"/> que delega en los métodos existentes
/// de <see cref="AppController"/> para crear, cambiar, renombrar y eliminar sesiones de chat.</summary>
public sealed class SessionService : ISessionService
{
    private readonly AppController _controller;

    public SessionService(AppController controller)
    {
        _controller = controller;
    }

    public SessionInfo? Current => _controller.Current;

    public IReadOnlyList<SessionInfo> Sessions => _controller.Sessions;

    public async Task LoadSessionsAsync()
    {
        await _controller.LoadSessionsAsync();
    }

    public async Task<string?> CreateSessionAsync(string? title = null)
    {
        // NewSessionAsync recibe una carpeta de trabajo. Usamos null para la carpeta por defecto.
        await _controller.NewSessionAsync(null!);
        // NewSessionAsync no devuelve el ID directamente, pero establece Current.
        return _controller.Current?.Id;
    }

    public async Task<bool> SwitchSessionAsync(string sessionId)
    {
        foreach (var s in _controller.Sessions)
        {
            if (s.Id == sessionId)
            {
                // SwitchBranchAsync llama a OpenSessionAsync internamente
                await _controller.SwitchBranchAsync(s);
                return true;
            }
        }
        return false;
    }

    public async Task<bool> RenameSessionAsync(string sessionId, string newTitle)
    {
        foreach (var s in _controller.Sessions)
        {
            if (s.Id == sessionId)
            {
                // No existe SaveSessionAsync público, así que modificamos la lista directamente
                _controller.Sessions = _controller.Sessions.Select(s2 => s2.Id == sessionId ? s2 with { Title = newTitle } : s2).ToList();
                return true;
            }
        }
        return false;
    }

    public async Task<bool> DeleteSessionAsync(string sessionId)
    {
        foreach (var s in _controller.Sessions)
        {
            if (s.Id == sessionId)
            {
                await _controller.DeleteSessionAsync(sessionId);
                return true;
            }
        }
        return false;
    }
}
