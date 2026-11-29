using System.Net.Http.Headers;
using System.Text.Json;

namespace Wichi.Core.Services;

/// <summary>Contrato para cliente MCP (Model Context Protocol) seguro.</summary>
public interface IMcpClientService
{
    /// <summary>Lista de servidores MCP configurados.</summary>
    IReadOnlyList<McpServerInfo> Servers { get; }

    /// <summary>Añade o actualiza un servidor MCP.</summary>
    Task<bool> UpsertServerAsync(McpServerInfo server);

    /// <summary>Elimina un servidor MCP por su ID.</summary>
    Task<bool> RemoveServerAsync(string serverId);

    /// <summary>Prueba la conexión con un servidor MCP.</summary>
    Task<McpTestResult> TestConnectionAsync(string serverId);

    /// <summary>Lista herramientas disponibles en un servidor MCP.</summary>
    Task<IReadOnlyList<McpToolInfo>> ListToolsAsync(string serverId);

    /// <summary>Ejecuta una herramienta en un servidor MCP.</summary>
    Task<McpToolResult> CallToolAsync(string serverId, string toolName, Dictionary<string, object>? arguments);
}

/// <summary>Información de un servidor MCP configurado.</summary>
public sealed record McpServerInfo(
    string Id,
    string Name,
    string Url,
    string? ApiToken,
    bool Enabled
);

/// <summary>Resultado de prueba de conexión MCP.</summary>
public sealed record McpTestResult(
    bool Success,
    string Message
);

/// <summary>Información de una herramienta MCP.</summary>
public sealed record McpToolInfo(
    string Name,
    string Description,
    string? InputSchema
);

/// <summary>Resultado de ejecución de herramienta MCP.</summary>
public sealed record McpToolResult(
    bool Success,
    string? Result,
    string? Error
);
