using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Contrato para gestión de servidores guardados y conexión a ellos.</summary>
public interface IConnectionService
{
    /// <summary>Lista de servidores guardados.</summary>
    IReadOnlyList<Server> Servers { get; }

    /// <summary>Versión instalada de la app.</summary>
    string CurrentVersion { get; }

    /// <summary>Conecta a un servidor guardado.</summary>
    /// <param name="server">Servidor a conectar.</param>
    Task<bool> ConnectAsync(Server server);

    /// <summary>Desconecta el servidor actual.</summary>
    Task DisconnectAsync();
}
