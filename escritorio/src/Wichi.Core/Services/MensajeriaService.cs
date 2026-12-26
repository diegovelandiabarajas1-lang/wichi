using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Wichi.Core.Logging;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IMensajeriaService"/> para Slack y Discord.</summary>
public sealed class MensajeriaService : IMensajeriaService
{
    private readonly ISecretStore _secrets;
    private readonly IWichiLogger _logger;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private const string SlackTokenKey = "mensajeria:slack:token";
    private const string DiscordTokenKey = "mensajeria:discord:token";

    public MensajeriaService(ISecretStore secrets, IWichiLogger logger)
    {
        _secrets = secrets;
        _logger = logger;
        System.IO.Directory.CreateDirectory(Wichi.Core.AppPaths.Dir("mensajeria"));
    }

    // ───────── Estado ─────────
    public MensajeriaEstado EstadoSlack =>
        string.IsNullOrEmpty(_secrets.Get(SlackTokenKey)) ? MensajeriaEstado.NoConfigurada : MensajeriaEstado.Configurada;

    public MensajeriaEstado EstadoDiscord =>
        string.IsNullOrEmpty(_secrets.Get(DiscordTokenKey)) ? MensajeriaEstado.NoConfigurada : MensajeriaEstado.Configurada;

    public MensajeriaConfig ConfigSlack => CargarConfig("slack");
    public MensajeriaConfig ConfigDiscord => CargarConfig("discord");

    private static string ConfigPath(string plataforma) =>
        System.IO.Path.Combine(Wichi.Core.AppPaths.Dir("mensajeria"), plataforma + ".json");

    private static MensajeriaConfig CargarConfig(string plataforma)
    {
        var f = ConfigPath(plataforma);
        try
        {
            if (!System.IO.File.Exists(f)) return new MensajeriaConfig();
            var n = JsonNode.Parse(System.IO.File.ReadAllText(f));
            return new MensajeriaConfig
            {
                Canal = n.Str("canal", ""),
                Activa = n.Bool("activa", true),
                UltimoUso = n.Str("ultimoUso", "") is { Length: > 0 } su && DateTime.TryParse(su, out var d) ? d : DateTime.MinValue,
            };
        }
        catch { return new MensajeriaConfig(); }
    }

    private static void GuardarConfig(string plataforma, MensajeriaConfig cfg)
    {
        var f = ConfigPath(plataforma);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(f)!);
        System.IO.File.WriteAllText(f, new JsonObject
        {
            ["canal"] = cfg.Canal,
            ["activa"] = cfg.Activa,
            ["ultimoUso"] = cfg.UltimoUso.ToString("o"),
        }.ToJsonString());
    }

    // ───────── Guardar tokens ─────────
    public async Task GuardarSlackAsync(string token, string canal)
    {
        _secrets.Set(SlackTokenKey, token.Trim());
        GuardarConfig("slack", new MensajeriaConfig { Canal = canal.Trim(), Activa = true, UltimoUso = DateTime.UtcNow });
        await Task.CompletedTask;
    }

    public async Task GuardarDiscordAsync(string token, string canal)
    {
        _secrets.Set(DiscordTokenKey, token.Trim());
        GuardarConfig("discord", new MensajeriaConfig { Canal = canal.Trim(), Activa = true, UltimoUso = DateTime.UtcNow });
        await Task.CompletedTask;
    }

    public async Task QuitarSlackAsync()
    {
        _secrets.Remove(SlackTokenKey);
        GuardarConfig("slack", new MensajeriaConfig());
        await Task.CompletedTask;
    }

    public async Task QuitarDiscordAsync()
    {
        _secrets.Remove(DiscordTokenKey);
        GuardarConfig("discord", new MensajeriaConfig());
        await Task.CompletedTask;
    }

    // ───────── Probar conexión ─────────
    public async Task<PruebaMensajeria> ProbarSlackAsync()
    {
        var token = _secrets.Get(SlackTokenKey);
        if (string.IsNullOrEmpty(token)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay token de Slack guardado." };

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/auth.test");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var d = JsonNode.Parse(txt) as JsonObject;
            var ok = d?.Bool("ok") ?? false;
            var user = d?.Str("user", "");
            return new PruebaMensajeria
            {
                Ok = ok,
                Mensaje = ok ? $"Conectado como «{user}» en Slack." : d?.Str("error", "Error desconocido") ?? "Error de Slack."
            };
        }
        catch (Exception e)
        {
            _logger.Error("Error probando Slack: " + e.Message);
            return new PruebaMensajeria { Ok = false, Mensaje = "No se pudo conectar con Slack: " + e.Message };
        }
    }

    public async Task<PruebaMensajeria> ProbarDiscordAsync()
    {
        var token = _secrets.Get(DiscordTokenKey);
        if (string.IsNullOrEmpty(token)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay token de Discord guardado." };

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/v10/users/@me");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var d = JsonNode.Parse(txt) as JsonObject;
            var ok = res.IsSuccessStatusCode;
            var username = d?.Str("username", "");
            var discr = d?.Str("discriminator", "");
            return new PruebaMensajeria
            {
                Ok = ok,
                Mensaje = ok ? $"Conectado como «{username}#{discr}» en Discord." : d?.Str("message", "Error desconocido") ?? "Error de Discord."
            };
        }
        catch (Exception e)
        {
            _logger.Error("Error probando Discord: " + e.Message);
            return new PruebaMensajeria { Ok = false, Mensaje = "No se pudo conectar con Discord: " + e.Message };
        }
    }

    // ───────── Enviar ─────────
    public async Task<PruebaMensajeria> EnviarSlackAsync(string texto, string? canal = null)
    {
        var token = _secrets.Get(SlackTokenKey);
        if (string.IsNullOrEmpty(token)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay token de Slack guardado." };
        var ch = canal ?? ConfigSlack.Canal;
        if (string.IsNullOrEmpty(ch)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay canal de Slack configurado." };

        try
        {
            var body = new JsonObject { ["channel"] = ch, ["text"] = texto };
            using var req = new HttpRequestMessage(HttpMethod.Post, "https://slack.com/api/chat.postMessage")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var d = JsonNode.Parse(txt) as JsonObject;
            var ok = d?.Bool("ok") ?? false;
            GuardarConfig("slack", new MensajeriaConfig { Canal = ch, Activa = true, UltimoUso = DateTime.UtcNow });
            return new PruebaMensajeria
            {
                Ok = ok,
                Mensaje = ok ? "Mensaje enviado a Slack." : d?.Str("error", "Error al enviar en Slack.") ?? "Error al enviar."
            };
        }
        catch (Exception e)
        {
            _logger.Error("Error enviando Slack: " + e.Message);
            return new PruebaMensajeria { Ok = false, Mensaje = "No se pudo enviar a Slack: " + e.Message };
        }
    }

    public async Task<(bool Ok, string Mensajes, string Error)> LeerSlackAsync(string? canal = null, int limite = 10)
    {
        var token = _secrets.Get(SlackTokenKey);
        if (string.IsNullOrEmpty(token)) return (false, "", "No hay token de Slack guardado.");
        var ch = canal ?? ConfigSlack.Canal;
        if (string.IsNullOrEmpty(ch)) return (false, "", "No hay canal de Slack configurado.");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://slack.com/api/conversations.history");
            var query = System.Web.HttpUtility.ParseQueryString("");
            query["channel"] = ch;
            query["limit"] = limite.ToString();
            req.RequestUri = new Uri("https://slack.com/api/conversations.history?" + query);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var d = JsonNode.Parse(txt) as JsonObject;
            var ok = d?.Bool("ok") ?? false;
            if (!ok) return (false, "", d?.Str("error", "Error al leer Slack.") ?? "Error al leer.");

            var sb = new StringBuilder();
            var msgs = d?["messages"] as JsonArray;
            foreach (var m in (msgs ?? new JsonArray()).Objects().Take(limite))
            {
                var user = m.Str("user", m.Str("bot_id", "desconocido"));
                var text = m.Str("text", "");
                var ts = m.Str("ts", "");
                sb.AppendLine($"[{ts}] {user}: {text}");
            }
            GuardarConfig("slack", new MensajeriaConfig { Canal = ch, Activa = true, UltimoUso = DateTime.UtcNow });
            return (true, sb.ToString(), "");
        }
        catch (Exception e)
        {
            _logger.Error("Error leyendo Slack: " + e.Message);
            return (false, "", "No se pudo leer de Slack: " + e.Message);
        }
    }

    public async Task<PruebaMensajeria> EnviarDiscordAsync(string texto, string? canal = null)
    {
        var token = _secrets.Get(DiscordTokenKey);
        if (string.IsNullOrEmpty(token)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay token de Discord guardado." };
        var ch = canal ?? ConfigDiscord.Canal;
        if (string.IsNullOrEmpty(ch)) return new PruebaMensajeria { Ok = false, Mensaje = "No hay canal de Discord configurado." };

        try
        {
            // Resolver ID si se dio un nombre
            string canalId = ch;
            if (!System.Text.RegularExpressions.Regex.IsMatch(ch, @"^\d+$"))
            {
                using var guildReq = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/v10/users/@me/guilds");
                guildReq.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
                using var guildRes = await Http.SendAsync(guildReq);
                var guildTxt = await guildRes.Content.ReadAsStringAsync();
                var guilds = JsonNode.Parse(guildTxt) as JsonArray;
                var guild = guilds?.FirstOrDefault() as JsonObject;
                if (guild == null) return new PruebaMensajeria { Ok = false, Mensaje = "No se pudo obtener servidores de Discord." };

                using var chReq = new HttpRequestMessage(HttpMethod.Get, $"https://discord.com/api/v10/guilds/{guild.Str("id")}/channels");
                chReq.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
                using var chRes = await Http.SendAsync(chReq);
                var chTxt = await chRes.Content.ReadAsStringAsync();
                var channels = JsonNode.Parse(chTxt) as JsonArray;
                var found = channels?.Objects().FirstOrDefault(c => c.Str("name") == ch);
                if (found == null) return new PruebaMensajeria { Ok = false, Mensaje = $"Canal de Discord «{ch}» no encontrado." };
                canalId = found.Str("id");
            }

            var body = new JsonObject { ["content"] = texto };
            using var req = new HttpRequestMessage(HttpMethod.Post, $"https://discord.com/api/v10/channels/{canalId}/messages")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var ok = res.IsSuccessStatusCode;
            GuardarConfig("discord", new MensajeriaConfig { Canal = ch, Activa = true, UltimoUso = DateTime.UtcNow });
            return new PruebaMensajeria
            {
                Ok = ok,
                Mensaje = ok ? "Mensaje enviado a Discord." : "Error al enviar en Discord (HTTP " + res.StatusCode + ")."
            };
        }
        catch (Exception e)
        {
            _logger.Error("Error enviando Discord: " + e.Message);
            return new PruebaMensajeria { Ok = false, Mensaje = "No se pudo enviar a Discord: " + e.Message };
        }
    }

    public async Task<(bool Ok, string Mensajes, string Error)> LeerDiscordAsync(string? canal = null, int limite = 10)
    {
        var token = _secrets.Get(DiscordTokenKey);
        if (string.IsNullOrEmpty(token)) return (false, "", "No hay token de Discord guardado.");
        var ch = canal ?? ConfigDiscord.Canal;
        if (string.IsNullOrEmpty(ch)) return (false, "", "No hay canal de Discord configurado.");

        try
        {
            string canalId = ch;
            if (!System.Text.RegularExpressions.Regex.IsMatch(ch, @"^\d+$"))
            {
                using var guildReq = new HttpRequestMessage(HttpMethod.Get, "https://discord.com/api/v10/users/@me/guilds");
                guildReq.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
                using var guildRes = await Http.SendAsync(guildReq);
                var guildTxt = await guildRes.Content.ReadAsStringAsync();
                var guilds = JsonNode.Parse(guildTxt) as JsonArray;
                var guild = guilds?.FirstOrDefault() as JsonObject;
                if (guild == null) return (false, "", "No se pudo obtener servidores de Discord.");

                using var chReq = new HttpRequestMessage(HttpMethod.Get, $"https://discord.com/api/v10/guilds/{guild.Str("id")}/channels");
                chReq.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
                using var chRes = await Http.SendAsync(chReq);
                var chTxt = await chRes.Content.ReadAsStringAsync();
                var channels = JsonNode.Parse(chTxt) as JsonArray;
                var found = channels?.Objects().FirstOrDefault(c => c.Str("name") == ch);
                if (found == null) return (false, "", $"Canal de Discord «{ch}» no encontrado.");
                canalId = found.Str("id");
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://discord.com/api/v10/channels/{canalId}/messages?limit={limite}");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bot", token);
            using var res = await Http.SendAsync(req);
            var txt = await res.Content.ReadAsStringAsync();
            var d = JsonNode.Parse(txt) as JsonArray;
            var ok = res.IsSuccessStatusCode;
            if (!ok) return (false, "", "Error al leer Discord (HTTP " + res.StatusCode + ").");

            var sb = new StringBuilder();
            foreach (var m in d.Objects().Reverse().Take(limite))
            {
                var user = m.Str("author.username", "desconocido");
                var text = m.Str("content", "");
                var ts = m.Str("timestamp", "");
                sb.AppendLine($"[{ts}] {user}: {text}");
            }
            GuardarConfig("discord", new MensajeriaConfig { Canal = ch, Activa = true, UltimoUso = DateTime.UtcNow });
            return (true, sb.ToString(), "");
        }
        catch (Exception e)
        {
            _logger.Error("Error leyendo Discord: " + e.Message);
            return (false, "", "No se pudo leer de Discord: " + e.Message);
        }
    }
}
