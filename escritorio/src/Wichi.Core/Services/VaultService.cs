using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wichi.Core;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IVaultService"/> que gestiona bóvedas de conocimiento
/// tipo Obsidian y el acceso del agente a ellas, usando los métodos existentes
/// de <see cref="AppController"/>.</summary>
public sealed class VaultService : IVaultService
{
    private readonly AppController _controller;

    public VaultService(AppController controller)
    {
        _controller = controller;
    }

    public IReadOnlyList<VaultInfo> Vaults
    {
        get
        {
            var list = new List<VaultInfo>();
            foreach (var root in _controller.VaultList)
            {
                list.Add(new VaultInfo
                {
                    Root = root,
                    Name = System.IO.Path.GetFileName(root) ?? root,
                    IsObsidianVault = false, // se podría comprobar si existe .obsidian en la carpeta
                    IsActive = _controller.CurrentVault?.Root == root
                });
            }
            return list;
        }
    }

    public VaultInfo? ActiveVault
    {
        get
        {
            if (_controller.CurrentVault == null) return null;
            return new VaultInfo
            {
                Root = _controller.CurrentVault.Root,
                Name = System.IO.Path.GetFileName(_controller.CurrentVault.Root) ?? _controller.CurrentVault.Root,
                IsObsidianVault = _controller.CurrentVault.IsObsidianVault,
                IsActive = true
            };
        }
    }

    public async Task<bool> SwitchVaultAsync(string vaultRoot)
    {
        try
        {
            _controller.UseVault(vaultRoot);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> ToggleVaultAgentAccessAsync(bool grant)
    {
        if (_controller.CurrentVault == null) return false;
        try
        {
            // Marcar/desmarcar acceso del agente en ajustes. La instalación real de acceso
            // en la bóveda se gestiona desde Ajustes → Bóveda.
            _controller.Prefs.VaultAgent = grant;
            _controller.Prefs.Save();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
