using System.Net.Http;
using System.Text;
using System.Text.Json;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="ITicketProviderService"/> que gestiona proveedores
/// de tickets (Jira, Linear, GitHub Issues) para crear tickets desde Wichi.</summary>
public sealed class TicketProviderService : ITicketProviderService
{
    private readonly IWichiLogger _logger;
    private readonly List<TicketProviderInfo> _providers = new();

    public TicketProviderService(IWichiLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<TicketProviderInfo> Providers => _providers.AsReadOnly();
    public IReadOnlyList<TicketProviderInfo> EnabledProviders => _providers.Where(p => p.Enabled).ToList().AsReadOnly();

    public Task<bool> UpsertProviderAsync(TicketProviderInfo provider)
    {
        try
        {
            var existing = _providers.FirstOrDefault(p => p.Id == provider.Id);
            if (existing != null)
            {
                _providers.Remove(existing);
            }
            _providers.Add(provider);
            _logger.Info($"Proveedor de tickets '{provider.Name}' ({provider.Kind}) configurado.");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error("Error al guardar proveedor de tickets", ex);
            return Task.FromResult(false);
        }
    }

    public Task<bool> RemoveProviderAsync(string providerId)
    {
        try
        {
            var existing = _providers.FirstOrDefault(p => p.Id == providerId);
            if (existing == null) return Task.FromResult(false);
            _providers.Remove(existing);
            _logger.Info($"Proveedor de tickets '{providerId}' eliminado.");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error al eliminar proveedor {providerId}", ex);
            return Task.FromResult(false);
        }
    }

    public Task<ProviderTestResult> TestProviderAsync(string providerId)
    {
        var p = _providers.FirstOrDefault(x => x.Id == providerId);
        if (p == null)
            return Task.FromResult(new ProviderTestResult(false, "Proveedor no encontrado."));

        try
        {
            switch (p.Kind.ToLowerInvariant())
            {
                case "jira":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Accept", "application/json");
                    var url = $"{p.BaseUrl.TrimEnd('/')}/rest/api/3/myself";
                    var res = client.GetAsync(url).Result;
                    if (res.IsSuccessStatusCode)
                        return Task.FromResult(new ProviderTestResult(true, $"Conexión exitosa a Jira ({p.BaseUrl})."));
                    return Task.FromResult(new ProviderTestResult(false, $"Jira respondió {(int)res.StatusCode}."));
                }
                case "linear":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Content-Type", "application/json");
                    var body = "{\"query\":\"{viewer{id}}\"}";
                    var res = client.PostAsync("https://api.linear.app/graphql", new StringContent(body, Encoding.UTF8, "application/json")).Result;
                    if (res.IsSuccessStatusCode)
                        return Task.FromResult(new ProviderTestResult(true, $"Conexión exitosa a Linear."));
                    return Task.FromResult(new ProviderTestResult(false, $"Linear respondió {(int)res.StatusCode}."));
                }
                case "github":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"token {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
                    var res = client.GetAsync("https://api.github.com/user").Result;
                    if (res.IsSuccessStatusCode)
                        return Task.FromResult(new ProviderTestResult(true, $"Conexión exitosa a GitHub."));
                    return Task.FromResult(new ProviderTestResult(false, $"GitHub respondió {(int)res.StatusCode}."));
                }
                default:
                    return Task.FromResult(new ProviderTestResult(false, $"Tipo de proveedor '{p.Kind}' no soportado."));
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Error probando proveedor {providerId}", ex);
            return Task.FromResult(new ProviderTestResult(false, ex.Message));
        }
    }

    public Task<TicketResult> CreateTicketAsync(string providerId, TicketDraft draft)
    {
        var p = _providers.FirstOrDefault(x => x.Id == providerId);
        if (p == null)
            return Task.FromResult(new TicketResult(false, null, "Proveedor no encontrado."));

        try
        {
            switch (p.Kind.ToLowerInvariant())
            {
                case "jira":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Content-Type", "application/json");
                    var body = new
                    {
                        fields = new
                        {
                            project = new { key = draft.ProjectKey ?? p.ProjectKey },
                            summary = draft.Title,
                            description = new
                            {
                                type = "doc",
                                version = 1,
                                content = new[]
                                {
                                    new { type = "paragraph", content = new[] { new { type = "text", text = draft.Description } } }
                                }
                            },
                            issuetype = new { name = "Task" }
                        }
                    };
                    var url = $"{p.BaseUrl.TrimEnd('/')}/rest/api/3/issue";
                    var res = client.PostAsync(url, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")).Result;
                    if (res.IsSuccessStatusCode)
                    {
                        var json = JsonDocument.Parse(res.Content.ReadAsStringAsync().Result);
                        var key = json.RootElement.GetProperty("key").GetString();
                        return Task.FromResult(new TicketResult(true, key, $"Ticket creado: {key}"));
                    }
                    return Task.FromResult(new TicketResult(false, null, $"Jira respondió {(int)res.StatusCode}."));
                }
                case "linear":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"Bearer {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Content-Type", "application/json");
                    var body = new
                    {
                        query = "mutation { issueCreate(input: { title: \"TITLE\", description: \"DESC\", teamId: \"TEAM\" }) { issue { id identifier url } } }"
                            .Replace("TITLE", draft.Title)
                            .Replace("DESC", draft.Description)
                            .Replace("TEAM", p.ProjectKey ?? ""),
                        variables = ""
                    };
                    var res = client.PostAsync("https://api.linear.app/graphql", new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")).Result;
                    if (res.IsSuccessStatusCode)
                        return Task.FromResult(new TicketResult(true, "LINEAR-ISSUE", "Ticket creado en Linear."));
                    return Task.FromResult(new TicketResult(false, null, $"Linear respondió {(int)res.StatusCode}."));
                }
                case "github":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"token {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
                    var body = new
                    {
                        title = draft.Title,
                        body = draft.Description,
                        labels = draft.Labels?.Keys.ToArray()
                    };
                    var ownerRepo = p.ProjectKey ?? "owner/repo";
                    var res = client.PostAsync($"https://api.github.com/repos/{ownerRepo}/issues", new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")).Result;
                    if (res.IsSuccessStatusCode)
                    {
                        var json = JsonDocument.Parse(res.Content.ReadAsStringAsync().Result);
                        var number = json.RootElement.GetProperty("number").GetInt32();
                        var url = json.RootElement.GetProperty("html_url").GetString();
                        return Task.FromResult(new TicketResult(true, $"#{number}", $"Issue creado: {url}"));
                    }
                    return Task.FromResult(new TicketResult(false, null, $"GitHub respondió {(int)res.StatusCode}."));
                }
                default:
                    return Task.FromResult(new TicketResult(false, null, $"Tipo de proveedor '{p.Kind}' no soportado."));
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Error creando ticket en {providerId}", ex);
            return Task.FromResult(new TicketResult(false, null, ex.Message));
        }
    }

    public Task<IReadOnlyList<TicketInfo>> ListTicketsAsync(string providerId)
    {
        var p = _providers.FirstOrDefault(x => x.Id == providerId);
        if (p == null)
            return Task.FromResult<IReadOnlyList<TicketInfo>>(new List<TicketInfo>());

        try
        {
            switch (p.Kind.ToLowerInvariant())
            {
                case "github":
                {
                    var client = new HttpClient();
                    client.DefaultRequestHeaders.Add("Authorization", $"token {p.ApiToken}");
                    client.DefaultRequestHeaders.Add("Accept", "application/vnd.github+json");
                    var ownerRepo = p.ProjectKey ?? "owner/repo";
                    var res = client.GetAsync($"https://api.github.com/repos/{ownerRepo}/issues?state=open").Result;
                    if (!res.IsSuccessStatusCode)
                        return Task.FromResult<IReadOnlyList<TicketInfo>>(new List<TicketInfo>());

                    var json = JsonDocument.Parse(res.Content.ReadAsStringAsync().Result);
                    var tickets = new List<TicketInfo>();
                    foreach (var el in json.RootElement.EnumerateArray())
                    {
                        tickets.Add(new TicketInfo(
                            el.GetProperty("number").GetInt32().ToString(),
                            el.GetProperty("number").GetInt32().ToString(),
                            el.GetProperty("title").GetString() ?? "",
                            el.GetProperty("state").GetString() ?? "open",
                            el.GetProperty("html_url").GetString() ?? ""
                        ));
                    }
                    return Task.FromResult<IReadOnlyList<TicketInfo>>(tickets);
                }
                default:
                    return Task.FromResult<IReadOnlyList<TicketInfo>>(new List<TicketInfo>());
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Error listando tickets de {providerId}", ex);
            return Task.FromResult<IReadOnlyList<TicketInfo>>(new List<TicketInfo>());
        }
    }
}

/// <summary>Resultado de creación de ticket.</summary>
public sealed record TicketResult(
    bool Success,
    string? TicketId,
    string Message
);
