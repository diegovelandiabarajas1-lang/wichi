using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Encender, crear y reparar el contenedor de Wichinion. Los problemas conocidos se arreglan solos,
/// sin que la persona tenga que saber de Docker. Nunca se borra nada: el contenedor dañado se guarda con otro nombre.</summary>
public sealed partial class LocalStack
{
    /// <summary>Parte del nombre de los contenedores guardados tras una reparación.</summary>
    public const string MarcaAnterior = "-anterior-";

    private sealed record DatosContenedor(string Imagen, string Estado, string Reinicio, Dictionary<string, string> Env, List<string> Montajes);

    // ───────── Diagnóstico (sin efectos: se prueba sin Docker) ─────────

    /// <summary>null = la configuración sirve; si no, qué pasa, en palabras sencillas.</summary>
    public static string? Diagnosticar(IReadOnlyDictionary<string, string> env, bool hayPasarela, bool pasarelaAlcanzable = true)
    {
        string V(string k) => env.TryGetValue(k, out var v) ? v.Trim() : "";
        static bool RutaDeWindows(string v) => v.Length > 2 && char.IsLetter(v[0]) && v[1] == ':' && v[2] is '\\' or '/';

        if (new[] { "MOTOR_DATA", "MOTOR_WORKDIR", "MOTOR_VM_WORKDIR" }.Any(k => RutaDeWindows(V(k))))
            return "Wichinion quedó configurado con carpetas que no puede usar y se cierra al arrancar";

        var modelo = V("MOTOR_NIM_BASE");
        if (modelo.Contains("//127.0.0.1") || modelo.Contains("//localhost") || (modelo.Length == 0 && V("MOTOR_BACKEND") == "colibri"))
            return "Wichinion busca el modelo de IA en un sitio donde no hay nada";

        // No hay pasarela en este equipo, o (Linux sin Docker Desktop) el contenedor no puede llegar a ella.
        if (!pasarelaAlcanzable && (modelo.Length == 0 || modelo.Contains("host.docker.internal:8780")))
            return "Wichinion intenta llegar al modelo por un camino que en este equipo no funciona";

        // Configuración antigua: hablaba directo con la nube. Solo se cambia si la pasarela está en este PC.
        if (hayPasarela && pasarelaAlcanzable && modelo.Contains("integrate.api.nvidia.com"))
            return "Wichinion tiene una configuración antigua";

        return null;
    }

    /// <summary>De las imágenes «repo:etiqueta», la de Wichinion: «latest» o, si no está, la versión más alta.</summary>
    public static string? ElegirImagen(IEnumerable<string> imagenes)
    {
        var mias = imagenes.Select(i => i.Trim())
            .Where(i => i.StartsWith("wichi-motor:", StringComparison.Ordinal) && !i.EndsWith(":<none>"))
            .ToList();
        return mias.FirstOrDefault(i => i == "wichi-motor:latest")
            ?? mias.OrderByDescending(i => Version.TryParse(i["wichi-motor:".Length..], out var v) ? v : new Version(0, 0)).FirstOrDefault();
    }

    /// <summary>Carpetas y volúmenes que hay que conservar al rehacer el contenedor: los datos y lo que cuelga de /workspace.</summary>
    public static List<string> MontajesAConservar(IEnumerable<string> montajes) => montajes.Where(m =>
    {
        var d = Destino(m);
        return d == "/data" || d == "/workspace" || d.StartsWith("/workspace/");
    }).ToList();

    private static string Destino(string montaje)
    {
        var m = montaje.EndsWith(":ro") || montaje.EndsWith(":rw") ? montaje[..^3] : montaje;
        return m[(m.LastIndexOf(':') + 1)..];
    }

    /// <summary>Traduce los errores habituales de Docker.</summary>
    public static string ErrorSencillo(string salida)
    {
        if (salida.Contains("port is already allocated") || salida.Contains("Only one usage of each socket address") || salida.Contains("ports are not available"))
            return $"Otro programa está usando la conexión que Wichi necesita (puerto {ServerPort}). Cierra otras copias de Wichi o reinicia el equipo y vuelve a intentarlo.";
        if (salida.Contains("no space left on device"))
            return "No queda espacio en el disco. Libera algo de espacio y vuelve a intentarlo.";
        return "Detalle: " + salida.Trim().Split('\n').LastOrDefault()?.Trim();
    }

    // ───────── Consultas ─────────

    private string Docker => DockerExe ?? "docker";

    private async Task<DatosContenedor?> InspeccionarAsync()
    {
        var r = await RunAsync(Docker, new[] { "inspect", "--type", "container", ContainerName }, 12_000);
        if (r.code != 0) return null;
        try
        {
            var c = JsonNode.Parse(r.output)![0]!;
            var env = new Dictionary<string, string>();
            foreach (var e in c["Config"]!["Env"]?.AsArray() ?? new JsonArray())
            {
                var p = e!.GetValue<string>().Split('=', 2);
                if (p.Length == 2) env[p[0]] = p[1];
            }
            var montajes = c["HostConfig"]!["Binds"]?.AsArray().Select(b => b!.GetValue<string>()).ToList() ?? new List<string>();
            return new DatosContenedor(c["Config"]!["Image"]!.GetValue<string>(), c["State"]!["Status"]!.GetValue<string>(),
                c["HostConfig"]!["RestartPolicy"]?["Name"]?.GetValue<string>() ?? "no", env, montajes);
        }
        catch { return null; }
    }

    private async Task<string?> ProblemaContenedorAsync() =>
        await InspeccionarAsync() is { } d ? Diagnosticar(d.Env, GatewayDir != null, await PasarelaAlcanzableAsync()) : null;

    /// <summary>La pasarela tiene que existir (o estar ya encendida) y el contenedor poder llegar: con el Docker de Linux no puede.</summary>
    private async Task<bool> PasarelaAlcanzableAsync()
    {
        if (GatewayDir == null && !await HttpAnswersAsync($"http://127.0.0.1:{GatewayPort}/health")) return false;
        if (!Linux) return true;
        var r = await RunAsync(Docker, new[] { "info", "--format", "{{.OperatingSystem}}" }, 12_000);
        return r.code != 0 || r.output.Contains("Docker Desktop");
    }

    /// <summary>Enciende Docker en Linux o da permiso al usuario. El sistema pide la contraseña con su propia ventana.
    /// Devuelve null si hay que esperar a que arranque; si no, qué hacer.</summary>
    private async Task<string?> ArreglarDockerLinuxAsync()
    {
        var info = await RunAsync(Docker, new[] { "info" }, 8000);
        if (info.output.Contains("permission denied", StringComparison.OrdinalIgnoreCase))
        {
            var permiso = await RunAsync("bash", new[] { "-c", "pkexec usermod -aG docker \"$(id -un)\"" }, 120_000);
            return permiso.code == 0
                ? "Listo: ya tienes permiso. Cierra tu sesión del equipo, vuelve a entrar y abre Wichi."
                : "No pude darte permiso para usar Docker. Pide ayuda a quien administra este equipo.";
        }
        var r = await RunAsync("bash", new[] { "-c", "systemctl --user start docker-desktop 2>/dev/null || pkexec systemctl enable --now docker" }, 120_000);
        return r.code == 0 ? null : "No pude encender Docker. Pide ayuda a quien administra este equipo.";
    }

    private async Task<string?> ImagenMotorAsync()
    {
        if (DockerExe == null) return null;
        var r = await RunAsync(DockerExe, new[] { "images", "--format", "{{.Repository}}:{{.Tag}}" }, 12_000);
        return r.code == 0 ? ElegirImagen(r.output.Split('\n')) : null;
    }

    // ───────── Acciones ─────────

    public async Task<string?> StartContainerAsync()
    {
        if (DockerExe == null) await ResolveToolsAsync();
        var viejo = await InspeccionarAsync();
        var error = viejo != null && Diagnosticar(viejo.Env, GatewayDir != null, await PasarelaAlcanzableAsync()) != null
            ? await RepararAsync(viejo) : await EncenderAsync();
        // Si Wichinion llega al modelo por la pasarela, se enciende con él: sin ella no respondería.
        if (error == null && GatewayDir != null && await InspeccionarAsync() is { } ahora
            && ahora.Env.GetValueOrDefault("MOTOR_NIM_BASE", "").Contains($":{GatewayPort}/"))
            error = await StartGatewayAsync();
        return error;
    }

    /// <summary>Enciende y comprueba que no se cierre enseguida.</summary>
    private async Task<string?> EncenderAsync()
    {
        var r = await RunAsync(Docker, new[] { "start", ContainerName }, 30_000);
        if (r.code != 0) return "No pude encender Wichinion. " + ErrorSencillo(r.output);
        await Task.Delay(4000);
        if (await InspeccionarAsync() is not { } d || d.Estado == "running") return null;
        var log = await RunAsync(Docker, new[] { "logs", "--tail", "40", ContainerName }, 12_000);
        var causa = log.output.Split('\n').LastOrDefault(l => l.TrimStart().StartsWith("Error"))?.Trim();
        return "Wichinion se cierra al arrancar y no reconozco la causa." + (causa == null ? "" : " Detalle para soporte: " + causa);
    }

    /// <summary>Rehace el contenedor conservando contraseña, carpetas y datos. Si algo falla, deja todo como estaba.</summary>
    private async Task<string?> RepararAsync(DatosContenedor viejo, string? imagenFija = null)
    {
        var (imagen, error) = imagenFija != null ? (imagenFija, null) : await PrepararImagenAsync();
        if (imagen == null) return error;

        var nombre = ContainerName;
        var guardado = nombre + MarcaAnterior + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        await RunAsync(Docker, new[] { "stop", nombre }, 40_000);
        await RunAsync(Docker, new[] { "update", "--restart=no", nombre }, 20_000);
        var r = await RunAsync(Docker, new[] { "rename", nombre, guardado }, 20_000);
        if (r.code != 0) return "No pude arreglar Wichinion. " + ErrorSencillo(r.output);

        // La misma contraseña (y secreto) de antes: con ella están cifradas las claves guardadas.
        error = await NuevoContenedorAsync(imagen, viejo.Env.GetValueOrDefault("MOTOR_PASSWORD"), viejo.Env.GetValueOrDefault("MOTOR_SECRET"), MontajesAConservar(viejo.Montajes));
        if (error != null)
        {
            await RunAsync(Docker, new[] { "rm", "-f", nombre }, 20_000);   // solo el que se acaba de intentar crear
            await RunAsync(Docker, new[] { "rename", guardado, nombre }, 20_000);
            await RunAsync(Docker, new[] { "update", "--restart=" + (viejo.Reinicio.Length == 0 ? "no" : viejo.Reinicio), nombre }, 20_000);
            return error;
        }
        return await EncenderAsync();
    }

    public const string SinMotor = "No encuentro la carpeta de Wichinion (la que tiene src\\server.js, package.json y el Dockerfile). Indica su ruta con la variable WICHI_MOTOR_DIR.";

    /// <summary>Usa la imagen que ya exista (cualquier etiqueta) o la construye.</summary>
    private async Task<(string? imagen, string? error)> PrepararImagenAsync()
    {
        if (DockerExe == null) await ResolveToolsAsync();
        if (await ImagenMotorAsync() is { } ya) return (ya, null);
        var dir = FindMotorDir();
        if (dir == null) return (null, SinMotor);
        var b = await RunAsync(Docker, new[] { "build", "-t", "wichi-motor", dir }, 900_000); // la primera vez descarga la imagen base de Node
        return b.code == 0 ? ("wichi-motor:latest", null) : (null, "No pude preparar Wichinion. " + ErrorSencillo(b.output));
    }

    /// <summary>Crea el contenedor «wichi-motor» (construye la imagen de Wichinion si no existe) con una carpeta de trabajo y una contraseña que se guarda en el almacén seguro.</summary>
    public async Task<string?> CreateContainerAsync()
    {
        if (DockerExe == null) return "Docker no está disponible.";
        if (await FindContainerAsync() is { } ya) { ContainerName = ya.name; return await StartContainerAsync(); }
        var (imagen, error) = await PrepararImagenAsync();
        return imagen == null ? error : await NuevoContenedorAsync(imagen, null, null, new List<string>());
    }

    private async Task<string?> NuevoContenedorAsync(string imagen, string? password, string? secreto, List<string> montajes)
    {
        var pw = password ?? _secrets.Get("local:password") ?? Passwords.Generate();
        _secrets.Set("local:password", pw);
        if (!montajes.Any(m => Destino(m) == "/data")) montajes.Add("wichi-motor-data:/data");
        if (!montajes.Any(m => Destino(m) == "/workspace"))
        {
            Directory.CreateDirectory(WorkspaceDir);
            montajes.Add(WorkspaceDir + ":/workspace");
        }
        var modelo = await PasarelaAlcanzableAsync() ? $"http://host.docker.internal:{GatewayPort}/v1" : "https://integrate.api.nvidia.com/v1";
        var args = new List<string>
        {
            // Solo este equipo: sin "127.0.0.1:" delante, Docker publica en 0.0.0.0 (toda la LAN y la red de Tailscale), igual que si no hubiera contraseña.
            "create", "--name", ContainerName, "-p", _s.RedLocal ? $"{ServerPort}:4097" : $"127.0.0.1:{ServerPort}:4097",
            "-e", "MOTOR_PASSWORD=" + pw, "-e", "MOTOR_NIM_BASE=" + modelo, "--add-host", "host.docker.internal:host-gateway", "--restart", "unless-stopped",
        };
        foreach (var m in montajes) { args.Add("-v"); args.Add(m); }
        if (!string.IsNullOrEmpty(secreto)) { args.Add("-e"); args.Add("MOTOR_SECRET=" + secreto); }
        if (PantallaToken() is { } tk) { args.Add("-e"); args.Add($"MOTOR_PANTALLA_URL=http://host.docker.internal:{PantallaPort}/mcp"); args.Add("-e"); args.Add("MOTOR_PANTALLA_TOKEN=" + tk); }
        args.Add(imagen);
        var r = await RunAsync(Docker, args, 120_000);
        return r.code == 0 ? null : "No pude crear Wichinion. " + ErrorSencillo(r.output);
    }
}
