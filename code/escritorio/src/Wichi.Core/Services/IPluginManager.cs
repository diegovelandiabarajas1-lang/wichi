namespace Wichi.Core.Services;

/// <summary>Contrato para el sistema de plugins/skills de Wichi.</summary>
public interface IPluginManager
{
    /// <summary>Lista de plugins instalados.</summary>
    IReadOnlyList<PluginInfo> Plugins { get; }

    /// <summary>Lista de plugins habilitados.</summary>
    IReadOnlyList<PluginInfo> EnabledPlugins { get; }

    /// <summary>Instala un plugin desde un archivo .dll o .zip.</summary>
    Task<bool> InstallPluginAsync(string filePath);

    /// <summary>Desinstala un plugin por su ID.</summary>
    Task<bool> UninstallPluginAsync(string pluginId);

    /// <summary>Habilita o deshabilita un plugin.</summary>
    Task<bool> SetPluginEnabledAsync(string pluginId, bool enabled);

    /// <summary>Ejecuta un comando de plugin.</summary>
    Task<string?> ExecutePluginCommandAsync(string pluginId, string command, Dictionary<string, string>? args);
}

/// <summary>Información de un plugin instalado.</summary>
public sealed record PluginInfo(
    string Id,
    string Name,
    string Version,
    string Description,
    string Author,
    bool Enabled,
    string FilePath
);
