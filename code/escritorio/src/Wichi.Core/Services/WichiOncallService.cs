using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Wichi.Core;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IWichiOncallService"/>: monitorea servidores guardados
/// y responde ante incidentes (caída del servidor, no respuesta, etc.).</summary>
public sealed class WichiOncallService : IWichiOncallService, IDisposable
{
    private readonly IWichiLogger _logger;
    private readonly INotifier? _notifier;
    private readonly LocalStack _localStack;
    private readonly OwnStack? _ownStack;
    private readonly HttpClient _http;
    private readonly Timer _timer;
    private readonly Dictionary<string, ServerHealthInfo> _health = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    private bool _enabled;
    private int _checkIntervalSeconds = 60;
    private int _failureThreshold = 3;

    public WichiOncallService(
        IWichiLogger logger,
        INotifier? notifier,
        LocalStack localStack,
        OwnStack? ownStack = null)
    {
        _logger = logger;
        _notifier = notifier;
        _localStack = localStack;
        _ownStack = ownStack;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        _timer = new Timer(OnTimerElapsed, null, Timeout.Infinite, Timeout.Infinite);
    }

    public bool IsEnabled => _enabled;

    public int CheckIntervalSeconds => _checkIntervalSeconds;

    public int FailureThreshold => _failureThreshold;

    public IReadOnlyList<ServerHealthInfo> ServerHealth
    {
        get
        {
            lock (_lock)
            {
                return _health.Values.OrderBy(h => h.Name).ToList();
            }
        }
    }

    public Task StartAsync()
    {
        lock (_lock)
        {
            if (_enabled) return Task.CompletedTask;
            _enabled = true;
            _timer.Change(TimeSpan.FromSeconds(_checkIntervalSeconds), TimeSpan.FromSeconds(_checkIntervalSeconds));
        }
        _logger.Info("Wichi Oncall: monitoreo iniciado.");
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        lock (_lock)
        {
            if (!_enabled) return Task.CompletedTask;
            _enabled = false;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
        _logger.Info("Wichi Oncall: monitoreo detenido.");
        return Task.CompletedTask;
    }

    public async Task CheckAllAsync()
    {
        // Revisa solo servidores que tengamos registrados en _health o que podamos inferir
        // de la configuración local. Como no tenemos acceso directo a la lista de servidores
        // desde aquí sin AppController, revisamos al menos el servidor local configurado.
        await CheckLocalServerAsync();
    }

    public async Task<bool> TryRecoverAsync(string serverUrl)
    {
        _logger.Warn($"Wichi Oncall: intento de recuperación para {serverUrl}.");

        var url = serverUrl.TrimEnd('/');
        var isLocalhost = url.Contains("127.0.0.1") || url.Contains("localhost");

        if (!isLocalhost)
        {
            // Servidor remoto (Render, VPS, etc.): solo podemos notificar
            _logger.Warn($"Wichi Oncall: servidor remoto {serverUrl} caído. No se puede reiniciar automáticamente.");
            _notifier?.Notify("Wichi Oncall", $"Servidor remoto {serverUrl} no responde.");
            return false;
        }

        // Servidor local: distinguir entre Docker (puerto 4097) y modo propio (puerto 4099)
        if (url.Contains(":4097") || !url.Contains(":"))
        {
            // Puerto 4097 = Wichinion en Docker
            _logger.Warn($"Wichi Oncall: contenedor Wichinion (Docker) caído en {serverUrl}. Intentando encender.");
            try
            {
                var result = await _localStack.StartContainerAsync();
                if (result == null)
                {
                    _logger.Info("Wichi Oncall: contenedor Wichinion encendido correctamente.");
                    _notifier?.Notify("Wichi Oncall", "Contenedor Wichinion encendido tras caída detectada.");
                    return true;
                }
                _logger.Error($"Wichi Oncall: no se pudo encender el contenedor: {result}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error("Wichi Oncall: error intentando encender contenedor Docker", ex);
                return false;
            }
        }
        else if (url.Contains(":4099"))
        {
            // Puerto 4099 = Wichinion propio (modo "Sin Docker")
            if (_ownStack == null)
            {
                _logger.Error("Wichi Oncall: servidor en modo propio (puerto 4099) caído, pero OwnStack no está disponible.");
                _notifier?.Notify("Wichi Oncall", "Servidor local en modo propio caído. No se puede reiniciar automáticamente.");
                return false;
            }
            _logger.Warn($"Wichi Oncall: Wichinion propio (puerto 4099) caído. Intentando encender.");
            try
            {
                var result = await _ownStack.StartServerAsync();
                if (result == null)
                {
                    _logger.Info("Wichi Oncall: Wichinion propio encendido correctamente.");
                    _notifier?.Notify("Wichi Oncall", "Wichinion propio encendido tras caída detectada.");
                    return true;
                }
                _logger.Error($"Wichi Oncall: no se pudo encender Wichinion propio: {result}");
                return false;
            }
            catch (Exception ex)
            {
                _logger.Error("Wichi Oncall: error intentando encender Wichinion propio", ex);
                return false;
            }
        }

        _logger.Warn($"Wichi Oncall: servidor local {serverUrl} caído. No se pudo determinar el método de recuperación.");
        return false;
    }

    public Task ConfigureAsync(bool enabled, int checkIntervalSeconds, int failureThreshold)
    {
        lock (_lock)
        {
            var wasEnabled = _enabled;
            _enabled = enabled;
            _checkIntervalSeconds = Math.Max(10, checkIntervalSeconds);
            _failureThreshold = Math.Max(1, failureThreshold);

            if (wasEnabled && !_enabled)
            {
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
            }
            else if (!wasEnabled && _enabled)
            {
                _timer.Change(TimeSpan.FromSeconds(_checkIntervalSeconds), TimeSpan.FromSeconds(_checkIntervalSeconds));
            }
            else if (_enabled)
            {
                _timer.Change(TimeSpan.FromSeconds(_checkIntervalSeconds), TimeSpan.FromSeconds(_checkIntervalSeconds));
            }
        }
        _logger.Info($"Wichi Oncall: configuración actualizada. Habilitado={_enabled}, Intervalo={_checkIntervalSeconds}s, Umbral={_failureThreshold}.");
        return Task.CompletedTask;
    }

    private async void OnTimerElapsed(object? state)
    {
        if (!_enabled) return;
        try
        {
            await CheckAllAsync();
        }
        catch (Exception ex)
        {
            _logger.Error("Wichi Oncall: error durante comprobación programada", ex);
        }
    }

    private async Task CheckLocalServerAsync()
    {
        // Revisa el servidor Wichinion local (Docker en 4097 o modo propio en 4099)
        var urls = new[] { "http://127.0.0.1:4097/api/info", "http://127.0.0.1:4099/api/info" };
        foreach (var url in urls)
        {
            await CheckSingleUrlAsync(url);
        }
    }

    private async Task CheckSingleUrlAsync(string url)
    {
        bool isHealthy;
        string? error = null;

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            using var res = await _http.SendAsync(req);
            isHealthy = res.IsSuccessStatusCode;
            if (!isHealthy) error = $"HTTP {(int)res.StatusCode}";
        }
        catch (Exception ex)
        {
            isHealthy = false;
            error = ex.Message;
        }

        lock (_lock)
        {
            var info = _health.GetValueOrDefault(url);
            if (info == null)
            {
                info = new ServerHealthInfo { Name = url, Url = url };
                _health[url] = info;
            }

            info.LastCheck = DateTimeOffset.Now;

            if (isHealthy)
            {
                info.IsHealthy = true;
                info.ConsecutiveFailures = 0;
                info.LastSuccess = DateTimeOffset.Now;
                info.LastError = null;
            }
            else
            {
                info.IsHealthy = false;
                info.ConsecutiveFailures++;
                info.LastFailure = DateTimeOffset.Now;
                info.LastError = error;

                if (info.ConsecutiveFailures >= _failureThreshold && info.ConsecutiveFailures == _failureThreshold)
                {
                    _logger.Warn($"Wichi Oncall: servidor {url} caído tras {_failureThreshold} fallos consecutivos. Último error: {error}");
                    _notifier?.Notify("Wichi Oncall", $"Servidor {url} no responde. Último error: {error}");
                }
            }
        }
    }

    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
        _timer.Dispose();
        _http.Dispose();
    }
}
