using System.Collections.Generic;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Contrato para gestión de bóvedas (Vault) de conocimiento tipo Obsidian.</summary>
public interface IVaultService
{
    /// <summary>Lista de bóvedas conocidas.</summary>
    IReadOnlyList<VaultInfo> Vaults { get; }

    /// <summary>Bóveda actualmente activa (null si ninguna).</summary>
    VaultInfo? ActiveVault { get; }

    /// <summary>Cambia la bóveda activa.</summary>
    Task<bool> SwitchVaultAsync(string vaultRoot);

    /// <summary>Da o quita acceso del agente a la bóveda activa.</summary>
    Task<bool> ToggleVaultAgentAccessAsync(bool grant);
}
