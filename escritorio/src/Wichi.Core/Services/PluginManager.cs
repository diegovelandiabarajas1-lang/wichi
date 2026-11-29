using System.Reflection;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IPluginManager"/> que carga plugins (.dll) desde una carpeta local.</summary>
public sealed class PluginManager : IPluginManager, IDisposable
{
    private readonly IWichiLogger _logger;
    private readonly List<PluginInfo> _plugins = new();
    private readonly List<Assembly> _loadedAssemblies = new();

    public PluginManager(IWichiLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<PluginInfo> Plugins => _plugins.AsReadOnly();
    public IReadOnlyList<PluginInfo> EnabledPlugins => _plugins.Where(p => p.Enabled).ToList().AsReadOnly();

    public Task<bool> InstallPluginAsync(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return Task.FromResult(false);

            var assembly = Assembly.LoadFrom(filePath);
            var pluginTypes = assembly.GetTypes()
                .Where(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

            foreach (var type in pluginTypes)
            {
                var plugin = (IPlugin)Activator.CreateInstance(type)!;
                var info = new PluginInfo(
                    Id: plugin.Id,
                    Name: plugin.Name,
                    Version: plugin.Version,
                    Description: plugin.Description,
                    Author: plugin.Author,
                    Enabled: true,
                    FilePath: filePath
                );
                _plugins.Add(info);
                _loadedAssemblies.Add(assembly);
                _logger.Info($"Plugin instalado: {plugin.Name} v{plugin.Version}");
            }
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error("Error instalando plugin", ex);
            return Task.FromResult(false);
        }
    }

    public Task<bool> UninstallPluginAsync(string pluginId)
    {
        try
        {
            var plugin = _plugins.FirstOrDefault(p => p.Id == pluginId);
            if (plugin == null) return Task.FromResult(false);
            _plugins.Remove(plugin);
            _logger.Info($"Plugin desinstalado: {pluginId}");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error desinstalando plugin {pluginId}", ex);
            return Task.FromResult(false);
        }
    }

    public Task<bool> SetPluginEnabledAsync(string pluginId, bool enabled)
    {
        try
        {
            var plugin = _plugins.FirstOrDefault(p => p.Id == pluginId);
            if (plugin == null) return Task.FromResult(false);
            // PluginInfo is a record, create new instance with updated Enabled
            var index = _plugins.IndexOf(plugin);
            _plugins[index] = plugin with { Enabled = enabled };
            _logger.Info($"Plugin {(enabled ? "habilitado" : "deshabilitado")}: {pluginId}");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error cambiando estado de plugin {pluginId}", ex);
            return Task.FromResult(false);
        }
    }

    public Task<string?> ExecutePluginCommandAsync(string pluginId, string command, Dictionary<string, string>? args)
    {
        var plugin = _plugins.FirstOrDefault(p => p.Id == pluginId && p.Enabled);
        if (plugin == null)
            return Task.FromResult<string?>(null);

        try
        {
            var assembly = Assembly.LoadFrom(plugin.FilePath);
            var pluginType = assembly.GetTypes().FirstOrDefault(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);
            if (pluginType == null)
                return Task.FromResult<string?>(null);

            var pluginInstance = (IPlugin)Activator.CreateInstance(pluginType)!;
            var result = pluginInstance.ExecuteCommand(command, args);
            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.Error($"Error ejecutando comando en plugin {pluginId}", ex);
            return Task.FromResult<string?>(null);
        }
    }

    public void Dispose()
    {
        _loadedAssemblies.Clear();
        _plugins.Clear();
    }
}

/// <summary>Contrato para un plugin de Wichi.</summary>
public interface IPlugin
{
    string Id { get; }
    string Name { get; }
    string Version { get; }
    string Description { get; }
    string Author { get; }
    string ExecuteCommand(string command, Dictionary<string, string>? args);
}

