using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Wichi.Core;

public class ApiError : Exception
{
    public int Code { get; }
    public ApiError(int code, string message) : base(message) { Code = code; }
}

/// <summary>Atajos para leer JSON sin lanzar excepciones (equivalente a las extensiones de Api.kt).</summary>
public static class J
{
    public static string Str(this JsonNode? n, string key, string def = "")
    {
        try
        {
            var v = n?[key];
            if (v is null) return def;
            if (v is JsonValue jv) return jv.TryGetValue<string>(out var s) ? s : v.ToString();
            return def;
        }
        catch { return def; }
    }

    public static JsonObject? Obj(this JsonNode? n, string key) => n is JsonObject o && o[key] is JsonObject r ? r : null;
    public static JsonArray Arr(this JsonNode? n, string key) => n is JsonObject o && o[key] is JsonArray r ? r : new JsonArray();

    public static long Long(this JsonNode? n, string key, long def = 0)
    {
        try
        {
            var v = n?[key];
            return v is JsonValue jv && jv.TryGetValue<long>(out var l) ? l : def;
        }
        catch { return def; }
    }

    public static bool Bool(this JsonNode? n, string key, bool def = false)
    {
        try
        {
            var v = n?[key];
            return v is JsonValue jv && jv.TryGetValue<bool>(out var b) ? b : def;
        }
        catch { return def; }
    }

    public static IEnumerable<JsonObject> Objects(this JsonArray a) => a.OfType<JsonObject>();
    public static string Pretty(this JsonNode n) => n.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
}

/// <summary>Cliente mínimo de la API HTTP de Wichinion (usuario «opencode» por herencia del protocolo + contraseña).</summary>
public sealed class Api : IDisposable
{
    public string Base { get; }
    private readonly HttpClient _http;
    private readonly HttpClient _sse;

    public Api(string baseUrl, string password, string user = "opencode")
    {
        Base = baseUrl.Trim().TrimEnd('/');
        var auth = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes((string.IsNullOrWhiteSpace(user) ? "opencode" : user) + ":" + password)));
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        _http.DefaultRequestHeaders.Authorization = auth;
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        _sse = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        _sse.DefaultRequestHeaders.Authorization = auth;
    }

    private static string Friendly(int code, string body)
    {
        if (code == 401) return "Contraseña incorrecta o sesión no autorizada (401)";
        string msg = "";
        try { msg = JsonNode.Parse(body).Str("message"); } catch { }
        return msg.Length > 0 ? $"HTTP {code}: {msg}" : $"HTTP {code}";
    }

    public async Task<JsonNode?> CallAsync(string method, string path, JsonNode? body = null, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(new HttpMethod(method), Base + path);
        if (body != null) req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
        var text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode) throw new ApiError((int)res.StatusCode, Friendly((int)res.StatusCode, text));
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    public Task<JsonNode?> GetAsync(string path, CancellationToken ct = default) => CallAsync("GET", path, null, ct);
    public Task<JsonNode?> PostAsync(string path, JsonNode? body = null, CancellationToken ct = default) => CallAsync("POST", path, body, ct);
    public Task<JsonNode?> DeleteAsync(string path, CancellationToken ct = default) => CallAsync("DELETE", path, null, ct);
    public Task<JsonNode?> PatchAsync(string path, JsonNode body, CancellationToken ct = default) => CallAsync("PATCH", path, body, ct);

    /// <summary>true si el servidor contesta algo (incluso 401). Espera hasta ~70 s a que despierte.</summary>
    public async Task<bool> AwakeAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(75));
            using var res = await _http.GetAsync(Base + "/api/info", HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Flujo de eventos (SSE) de todo el servidor. Termina si se corta la conexión.</summary>
    /// <param name="onConnected">Se llama cuando el servidor aceptó el canal de eventos (a partir de ahí no se pierde nada de lo que pase).</param>
    public async IAsyncEnumerable<JsonObject> EventsAsync(Action? onConnected = null, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, Base + "/api/event");
        req.Headers.Accept.ParseAdd("text/event-stream");
        using var res = await _sse.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode) throw new ApiError((int)res.StatusCode, Friendly((int)res.StatusCode, ""));
        await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        onConnected?.Invoke();
        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line == null) yield break;
            if (!line.StartsWith("data:")) continue;
            var payload = line[5..].Trim();
            if (payload.Length == 0) continue;
            JsonObject? obj = null;
            try { obj = JsonNode.Parse(payload) as JsonObject; } catch { }
            if (obj != null) yield return obj;
        }
    }

    public static string Enc(string s) => Uri.EscapeDataString(s);
    public static string LocationQuery(string dir) => "location%5Bdirectory%5D=" + Enc(dir);

    public void Dispose() { _http.Dispose(); _sse.Dispose(); }
}
