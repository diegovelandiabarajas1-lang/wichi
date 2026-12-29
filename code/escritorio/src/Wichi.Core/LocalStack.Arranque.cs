using System.Net;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Código de vinculación que entrega el motor y enlace que lleva el QR.</summary>
public sealed record CodigoVinculo(string Codigo, DateTimeOffset Vence);

public static class Emparejamiento
{
    /// <summary>opencodemovil://emparejar?c=CÓDIGO&amp;e=caducidad&amp;n=nombre&amp;u=dirección[&amp;u=otra]. Sin contraseña: el celular la pide con el código.</summary>
    public static string Enlace(CodigoVinculo c, string nombre, IEnumerable<string> direcciones) =>
        "opencodemovil://emparejar?c=" + Uri.EscapeDataString(c.Codigo) + "&e=" + c.Vence.ToUnixTimeSeconds() + "&n=" + Uri.EscapeDataString(nombre) +
        string.Concat(direcciones.Select(d => "&u=" + Uri.EscapeDataString(d)));

    /// <summary>Direcciones IPv4 de este equipo en la red de casa (tarjetas activas con puerta de enlace).</summary>
    public static IEnumerable<string> DireccionesRedLocal(int puerto)
    {
        foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            var p = n.GetIPProperties();
            if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            foreach (var a in p.UnicastAddresses)
                if (a.Address.AddressFamily == AddressFamily.InterNetwork && EsPrivada(a.Address)) yield return $"http://{a.Address}:{puerto}";
        }
    }

    public static bool EsPrivada(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168));
    }
}

public sealed partial class LocalStack
{
    private async Task<(int code, JsonNode? body)> MotorAsync(HttpMethod metodo, string ruta)
    {
        var pw = await ReadLocalPasswordAsync();
        if (string.IsNullOrEmpty(pw)) return (0, null);
        try
        {
            using var req = new HttpRequestMessage(metodo, $"http://127.0.0.1:{ServerPort}{ruta}");
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("opencode:" + pw)));
            using var r = await _http.SendAsync(req);
            var t = await r.Content.ReadAsStringAsync();
            return ((int)r.StatusCode, t.Length > 0 ? JsonNode.Parse(t) : null);
        }
        catch { return (0, null); }
    }

    /// <summary>Pide al motor un código nuevo para el QR. null si el motor no responde o no admite vincular.</summary>
    public async Task<CodigoVinculo?> CrearCodigoVinculoAsync()
    {
        var (code, body) = await MotorAsync(HttpMethod.Post, "/api/wichi/emparejar");
        if (code != 200 || body?["data"] is not JsonObject d) return null;
        return new CodigoVinculo(d["codigo"]!.GetValue<string>(), DateTimeOffset.FromUnixTimeMilliseconds(d["vence"]!.GetValue<long>()));
    }

    /// <summary>¿El celular ya canjeó el código? Devuelve su nombre, o null si aún no.</summary>
    public async Task<string?> VinculoCanjeadoAsync()
    {
        var (code, body) = await MotorAsync(HttpMethod.Get, "/api/wichi/emparejar");
        return code == 200 && body?["data"]?["canjeado"]?.GetValue<bool>() == true ? body["data"]!["dispositivo"]?.GetValue<string>() ?? "" : null;
    }

    public async Task<bool> EsperarSaludableAsync(int segundos = 45)
    {
        for (var i = 0; i < segundos; i++)
        {
            if (await IsServerUpAsync()) return true;
            await Task.Delay(1000);
        }
        return false;
    }

    /// <summary>El motor que corre no sabe vincular (versión anterior) y aquí está el código que sí sabe.</summary>
    public async Task<bool> MotorDesactualizadoAsync()
    {
        var dir = FindMotorDir();
        if (dir == null || !File.Exists(Path.Combine(dir, "src", "emparejar.js"))) return false;
        if (File.Exists(Path.Combine(dir, "src", "hablantes.js")) && (await MotorAsync(HttpMethod.Get, "/api/voz")).code == 404) return true;
        return (await MotorAsync(HttpMethod.Get, "/api/wichi/emparejar")).code == 404;
    }

    /// <summary>Reconstruye la imagen con el código actual y rehace el contenedor conservando contraseña y datos.</summary>
    public async Task<string?> ActualizarMotorAsync()
    {
        if (DockerExe == null) await ResolveToolsAsync();
        var dir = FindMotorDir();
        if (dir == null) return SinMotor;
        var b = await RunAsync(Docker, new[] { "build", "-t", "wichi-motor", dir }, 900_000);
        if (b.code != 0) return "No pude preparar la versión nueva de Wichi. " + ErrorSencillo(b.output);
        return await RehacerContenedorAsync("wichi-motor:latest");
    }

    /// <summary>Rehace el contenedor (por ejemplo al permitir o quitar la conexión por la red de casa).</summary>
    public async Task<string?> RehacerContenedorAsync(string? imagen = null)
    {
        if (DockerExe == null) await ResolveToolsAsync();
        if (await InspeccionarAsync() is not { } viejo) return null;   // aún no existe: se creará con los ajustes nuevos
        return await RepararAsync(viejo, imagen ?? viejo.Imagen);
    }
}

/// <summary>Los pasos reales del arranque sobre <see cref="LocalStack"/>.</summary>
public sealed class PasosLocales : IPasosArranque
{
    private readonly LocalStack _s;
    public PasosLocales(LocalStack s) { _s = s; }

    private static bool Paquete => LocalStack.PackageDir != null;   // paquete de macOS: MLX + Wichinion, sin Docker

    private async Task<ComponentState?> PiezaAsync(string id) => (await _s.CheckAsync()).FirstOrDefault(x => x.Id == id);

    public async Task<PiezaDocker> DockerAsync()
    {
        if (Paquete) return PiezaDocker.Listo;
        return (await PiezaAsync("docker"))?.Level switch { Level.Ok => PiezaDocker.Listo, Level.Missing => PiezaDocker.Falta, _ => PiezaDocker.Apagado };
    }

    public async Task<string?> InstalarDockerAsync()
    {
        if (OperatingSystem.IsWindows())
            return await Correr("winget", new[] { "install", "-e", "--id", "Docker.DockerDesktop", "--accept-package-agreements", "--accept-source-agreements" });
        if (OperatingSystem.IsMacOS())
        {
            var brew = new[] { "/opt/homebrew/bin/brew", "/usr/local/bin/brew" }.FirstOrDefault(File.Exists);
            return brew == null ? "No puedo instalar Docker automáticamente en este Mac (falta Homebrew). Instala OrbStack desde orbstack.dev."
                : await Correr(brew, new[] { "install", "--cask", "orbstack" });
        }
        // Paquetes de la propia distribución; el sistema pide la contraseña con su ventana.
        return await Correr("pkexec", new[] { "sh", "-c",
            "if command -v apt-get >/dev/null; then apt-get update && apt-get install -y docker.io; " +
            "elif command -v dnf >/dev/null; then dnf install -y moby-engine; " +
            "elif command -v pacman >/dev/null; then pacman -S --noconfirm docker; else exit 1; fi && systemctl enable --now docker" });

        static async Task<string?> Correr(string exe, string[] args)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
                foreach (var a in args) psi.ArgumentList.Add(a);
                using var p = System.Diagnostics.Process.Start(psi)!;
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(20));
                await p.WaitForExitAsync(cts.Token);
                return p.ExitCode == 0 ? null : $"No pude instalar Docker automáticamente (código {p.ExitCode}).";
            }
            catch (Exception e) { return "No pude instalar Docker automáticamente. Detalle: " + e.Message; }
        }
    }

    public Task<string?> EncenderDockerAsync() => _s.StartDockerAsync();

    public async Task<PiezaContenedor> ContenedorAsync()
    {
        if (Paquete) return await _s.IsServerUpAsync() ? PiezaContenedor.Encendido : PiezaContenedor.Apagado;
        var c = await PiezaAsync("container");
        if (c?.Level == Level.Missing) return PiezaContenedor.NoExiste;
        if (c?.Detail.StartsWith("Encontré un problema", StringComparison.Ordinal) == true) return PiezaContenedor.Danado;
        return c?.Level == Level.Ok ? PiezaContenedor.Encendido : PiezaContenedor.Apagado;
    }

    public Task<string?> CrearAsync() => _s.CreateContainerAsync();
    public Task<string?> EncenderAsync() => Paquete ? _s.StartPackageAsync() : _s.StartContainerAsync();
    public Task<bool> SaludableAsync() => _s.EsperarSaludableAsync();
    public async Task<bool> DesactualizadoAsync() => !Paquete && await _s.MotorDesactualizadoAsync();
    public Task<string?> ActualizarAsync() => _s.ActualizarMotorAsync();

    public async Task ExtrasAsync(Action<string> avisar)
    {
        if (Paquete) return;
        var todo = await _s.CheckAsync();
        bool Apagado(string id) => todo.Any(x => x.Id == id && x.Level == Level.Stopped);
        async Task Probar(string id, string texto, Func<Task> accion)
        {
            if (!Apagado(id)) return;
            avisar(texto);
            try { await accion(); } catch { }
        }
        await Probar("bridge", "Encendiendo el puente de Chrome…", () => _s.BridgeNeedsInstall ? Task.CompletedTask : _s.StartBridgeAsync());
        await Probar("entorno", "Encendiendo el entorno de desarrollo…", () => _s.DevEnvSetAsync(true));
        await Probar("vm", "Encendiendo el escritorio virtual…", () => _s.VmSetAsync(true));
        await Probar("tailscale", "Activando el acceso desde fuera de casa…", async () => { await Remoto.RunAsync("publicar"); _s.ForgetRemoto(); });
    }

    public async Task<string?> ApagarAsync()
    {
        if (Paquete) return await _s.StopPackageAsync();
        var todo = await _s.CheckAsync();
        bool On(string id) => todo.Any(x => x.Id == id && x.IsOk);
        if (On("tailscale")) { await Remoto.RunAsync("detener"); _s.ForgetRemoto(); }
        if (On("vm")) await _s.VmSetAsync(false);
        if (On("entorno")) await _s.DevEnvSetAsync(false);
        if (On("gateway")) await _s.StopGatewayAsync();
        if (On("bridge")) await _s.StopBridgeAsync();
        return On("container") ? await _s.StopContainerAsync() : null;   // Docker se deja encendido: puede usarlo otro programa
    }
}
