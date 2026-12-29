namespace Wichi.Core.Services;

/// <summary>Estado de una integración de mensajería.</summary>
public enum MensajeriaEstado
{
    NoConfigurada,   // no hay token guardado
    Configurada,     // hay token pero nunca se probó
    Conectada,       // se probó y responde
    Error,           // token inválido o servidor no responde
}

/// <summary>Configuración guardada en disco (sin secretos). Los tokens van al SecretStore.</summary>
public sealed class MensajeriaConfig
{
    public string Canal { get; set; } = "";
    public bool Activa { get; set; } = true;
    public DateTime UltimoUso { get; set; }
}

/// <summary>Resultados de prueba de conexión.</summary>
public sealed class PruebaMensajeria
{
    public bool Ok { get; set; }
    public string Mensaje { get; set; } = "";
}

/// <summary>Gestiona integraciones de mensajería (Slack, Discord) para la app de escritorio.</summary>
public interface IMensajeriaService
{
    /// <summary>Estado actual de cada plataforma.</summary>
    MensajeriaEstado EstadoSlack { get; }
    MensajeriaEstado EstadoDiscord { get; }

    /// <summary>Configuración no secreta (canal, activa).</summary>
    MensajeriaConfig ConfigSlack { get; }
    MensajeriaConfig ConfigDiscord { get; }

    /// <summary>Guarda el token de Slack cifrado en el almacén del sistema.</summary>
    Task GuardarSlackAsync(string token, string canal);

    /// <summary>Guarda el token de Discord cifrado en el almacén del sistema.</summary>
    Task GuardarDiscordAsync(string token, string canal);

    /// <summary>Quita el token de una plataforma.</summary>
    Task QuitarSlackAsync();
    Task QuitarDiscordAsync();

    /// <summary>Prueba que el token de Slack funciona (llama a auth.test).</summary>
    Task<PruebaMensajeria> ProbarSlackAsync();

    /// <summary>Prueba que el token de Discord funciona (llama a /users/@me).</summary>
    Task<PruebaMensajeria> ProbarDiscordAsync();

    /// <summary>Envía un mensaje a Slack.</summary>
    Task<PruebaMensajeria> EnviarSlackAsync(string texto, string? canal = null);

    /// <summary>Lee los últimos mensajes de un canal de Slack.</summary>
    Task<(bool Ok, string Mensajes, string Error)> LeerSlackAsync(string? canal = null, int limite = 10);

    /// <summary>Envía un mensaje a Discord.</summary>
    Task<PruebaMensajeria> EnviarDiscordAsync(string texto, string? canal = null);

    /// <summary>Lee los últimos mensajes de un canal de Discord.</summary>
    Task<(bool Ok, string Mensajes, string Error)> LeerDiscordAsync(string? canal = null, int limite = 10);
}
