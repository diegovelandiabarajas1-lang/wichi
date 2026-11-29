using System;

namespace Wichi.Core.Services;

/// <summary>Solicitud de permiso del agente (Una vez / Siempre / Rechazar).</summary>
public sealed record PermissionRequest
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
    public string SessionId { get; set; } = "";
    public string Action { get; set; } = "";
    public List<string> Resources { get; set; } = new();
    public string Message { get; set; } = "";
    public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.Now;
}

/// <summary>Información de una bóveda (Vault) de conocimiento tipo Obsidian.</summary>
public sealed record VaultInfo
{
    public string Root { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsObsidianVault { get; set; }
    public bool IsActive { get; set; }
}
