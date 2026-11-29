namespace Wichi.Core.Services;

/// <summary>Contrato para proveedores de tickets externos (Jira, Linear, GitHub Issues).</summary>
public interface ITicketProviderService
{
    /// <summary>Lista de proveedores configurados.</summary>
    IReadOnlyList<TicketProviderInfo> Providers { get; }

    /// <summary>Lista de proveedores habilitados.</summary>
    IReadOnlyList<TicketProviderInfo> EnabledProviders { get; }

    /// <summary>Añade o actualiza un proveedor.</summary>
    Task<bool> UpsertProviderAsync(TicketProviderInfo provider);

    /// <summary>Elimina un proveedor.</summary>
    Task<bool> RemoveProviderAsync(string providerId);

    /// <summary>Prueba la conexión con un proveedor.</summary>
    Task<ProviderTestResult> TestProviderAsync(string providerId);

    /// <summary>Crea un ticket en el proveedor indicado.</summary>
    Task<TicketResult> CreateTicketAsync(string providerId, TicketDraft draft);

    /// <summary>Lista tickets abiertos (si el proveedor lo soporta).</summary>
    Task<IReadOnlyList<TicketInfo>> ListTicketsAsync(string providerId);
}

/// <summary>Información de un proveedor de tickets configurado.</summary>
public sealed record TicketProviderInfo(
    string Id,
    string Name,
    string Kind, // "jira", "linear", "github"
    string BaseUrl,
    string? ProjectKey,
    string? ApiToken,
    bool Enabled
);

/// <summary>Resultado de prueba de un proveedor.</summary>
public sealed record ProviderTestResult(
    bool Success,
    string Message
);

/// <summary>Borrador de ticket para crear.</summary>
public sealed record TicketDraft(
    string Title,
    string Description,
    string? ProjectKey = null,
    string? Priority = null,
    Dictionary<string, string>? Labels = null
);

/// <summary>Información de un ticket existente.</summary>
public sealed record TicketInfo(
    string Id,
    string Key,
    string Title,
    string Status,
    string Url
);
