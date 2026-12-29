using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IMcpClientService"/> que se conecta a servidores MCP
/// (Model Context Protocol) de forma segura.</summary>
public sealed class McpClientService : IMcpClientService, IDisposable
{
    private readonly IWichiLogger _logger;
    private readonly List<McpServerInfo> _servers = new();
    private readonly HttpClient _http;

    public McpClientService(IWichiLogger logger)
    {
        _logger = logger;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public IReadOnlyList<McpServerInfo> Servers => _servers.AsReadOnly();

    public Task<bool> UpsertServerAsync(McpServerInfo server)
    {
        try
        {
            var existing = _servers.FirstOrDefault(p => p.Id == server.Id);
            if (existing != null)
                _servers.Remove(existing);
            _servers.Add(server);
            _logger.Info($"Servidor MCP configurado: {server.Name} ({server.Url})");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error("Error guardando servidor MCP", ex);
            return Task.FromResult(false);
        }
    }

    public Task<bool> RemoveServerAsync(string serverId)
    {
        try
        {
            var existing = _servers.FirstOrDefault(p => p.Id == serverId);
            if (existing == null) return Task.FromResult(false);
            _servers.Remove(existing);
            _logger.Info($"Servidor MCP eliminado: {serverId}");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error eliminando servidor MCP {serverId}", ex);
            return Task.FromResult(false);
        }
    }

    public Task<McpTestResult> TestConnectionAsync(string serverId)
    {
        var server = _servers.FirstOrDefault(x => x.Id == serverId);
        if (server == null)
            return Task.FromResult(new McpTestResult(false, "Servidor MCP no encontrado."));

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            if (!string.IsNullOrWhiteSpace(server.ApiToken))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.ApiToken);

            var res = client.GetAsync($"{server.Url.TrimEnd('/')}/tools/list").Result;
            if (res.IsSuccessStatusCode)
                return Task.FromResult(new McpTestResult(true, $"Conexión exitosa a MCP {server.Name}."));
            return Task.FromResult(new McpTestResult(false, $"Servidor MCP respondió {(int)res.StatusCode}."));
        }
        catch (Exception ex)
        {
            _logger.Error($"Error probando servidor MCP {serverId}", ex);
            return Task.FromResult(new McpTestResult(false, ex.Message));
        }
    }

    public Task<IReadOnlyList<McpToolInfo>> ListToolsAsync(string serverId)
    {
        var server = _servers.FirstOrDefault(x => x.Id == serverId);
        if (server == null)
            return Task.FromResult<IReadOnlyList<McpToolInfo>>(new List<McpToolInfo>());

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            if (!string.IsNullOrWhiteSpace(server.ApiToken))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.ApiToken);

            var res = client.GetAsync($"{server.Url.TrimEnd('/')}/tools/list").Result;
            if (!res.IsSuccessStatusCode)
                return Task.FromResult<IReadOnlyList<McpToolInfo>>(new List<McpToolInfo>());

            var json = JsonDocument.Parse(res.Content.ReadAsStringAsync().Result);
            var tools = new List<McpToolInfo>();
            foreach (var el in json.RootElement.GetProperty("tools").EnumerateArray())
            {
                tools.Add(new McpToolInfo(
                    el.GetProperty("name").GetString() ?? "",
                    el.GetProperty("description").GetString() ?? "",
                    el.GetProperty("inputSchema").GetRawText()
                ));
            }
            return Task.FromResult<IReadOnlyList<McpToolInfo>>(tools);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error listando herramientas MCP de {serverId}", ex);
            return Task.FromResult<IReadOnlyList<McpToolInfo>>(new List<McpToolInfo>());
        }
    }

    public Task<McpToolResult> CallToolAsync(string serverId, string toolName, Dictionary<string, object>? arguments)
    {
        var server = _servers.FirstOrDefault(x => x.Id == serverId);
        if (server == null)
            return Task.FromResult(new McpToolResult(false, null, "Servidor MCP no encontrado."));

        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            if (!string.IsNullOrWhiteSpace(server.ApiToken))
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", server.ApiToken);

            var body = new { name = toolName, arguments = arguments ?? new Dictionary<string, object>() };
            var res = client.PostAsync(
                $"{server.Url.TrimEnd('/')}/tools/call",
                new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
            ).Result;

            if (!res.IsSuccessStatusCode)
                return Task.FromResult(new McpToolResult(false, null, $"MCP respondió {(int)res.StatusCode}."));

            var json = JsonDocument.Parse(res.Content.ReadAsStringAsync().Result);
            var resultText = json.RootElement.GetProperty("result").GetRawText();
            return Task.FromResult(new McpToolResult(true, resultText, null));
        }
        catch (Exception ex)
        {
            _logger.Error($"Error ejecutando herramienta MCP {toolName} en {serverId}", ex);
            return Task.FromResult(new McpToolResult(false, null, ex.Message));
        }
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
