using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IConnectionService"/> que delega en los métodos existentes
/// de <see cref="AppController"/> para conectar a servidores guardados y al servidor propio.</summary>
public sealed class ConnectionService : IConnectionService
{
    private readonly AppController _controller;

    public ConnectionService(AppController controller)
    {
        _controller = controller;
    }

    public IReadOnlyList<Server> Servers => _controller.Servers;

    public string CurrentVersion => Updater.CurrentText;

    public Task<bool> ConnectAsync(Server server)
    {
        if (server == null) return Task.FromResult(false);
        try
        {
            _controller.PickServerAsync(server);
            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public Task<bool> ConnectLocalOwnAsync()
    {
        try
        {
            _controller.ConnectOwnAsync();
            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public Task DisconnectAsync()
    {
        _controller.ServerUrl = "";
        _controller.Password = "";
        return Task.CompletedTask;
    }
}
