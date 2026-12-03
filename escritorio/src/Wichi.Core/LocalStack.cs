using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Wichi.Core;

public enum Level { Ok, Stopped, Missing, Unknown }

/// <summary>Estado de una pieza del stack local. Id: node, docker, container, server, bridge, gateway.</summary>
public sealed record ComponentState(string Id, string Title, string About, Level Level, string Detail, bool Optional = false)
{
    public bool IsOk => Level == Level.Ok;
}

public sealed record GuideAction(string Label, string Kind, string Value); // Kind: «url» (abre el navegador) o «copy» (copia al portapapeles)
public sealed record GuideStep(string Title, string Body, List<GuideAction> Actions);

/// <summary>
/// Maneja Wichinion «Mi PC» con Docker: Docker, el contenedor `wichi-motor` (puerto 4097), el puente de Chrome (8765)
/// y la pasarela de NVIDIA NIM (8780), pieza por pieza desde la app.
/// </summary>
public sealed class LocalStack
{
    public const int ServerPort = 4097, BridgePort = 8765, GatewayPort = 8780;
    /// <summary>Puerto del escritorio virtual de Wichi (carpeta «pantalla») y su token, que guarda pantalla.ps1 en la carpeta de datos de Wichi.</summary>
    public const int PantallaPort = 8931;
    /// <summary>Ruta de OrbStack en macOS (equivalente a Docker Desktop).</summary>
    public const string OrbStackApp = "/Applications/OrbStack.app";
    public const string OrbStackCLI = "/usr/local/bin/orbstack";
    /// <summary>Ruta de OrbStack en macOS (equivalente a Docker Desktop).</summary>
    public const string OrbStackApp = "/Applications/OrbStack.app";
    public const string OrbStackCLI = "/usr/local/bin/orbstack";
    /// <summary>Token de la pantalla (VM). Se guarda en el almacén seguro del sistema; si no hay, se lee del archivo legacy
    /// <c>pantalla.token</c> por compatibilidad con versiones anteriores.</summary>
    public static string? PantallaToken()
    {
        try
        {
            var tk = SecretStore.Create().Get("pantalla:token");
            if (tk is { Length: >= 16 }) return tk;
        }
        catch { /* ignora y prueba el archivo legacy */ }
        try
        {
            var f = Path.Combine(AppPaths.Root, "pantalla.token");
            return File.Exists(f) && File.ReadAllText(f).Trim() is { Length: >= 16 } t ? t : null;
        }
        catch { return null; }
    }
    /// <summary>Guarda el token de la pantalla en el almacén seguro del sistema.</summary>
    public static void PantallaTokenSet(string token)
    {
        try { SecretStore.Create().Set("pantalla:token", token); } catch { /* si el almacén no está disponible, se ignora */ }
    }
    /// <summary>Contraseña de VNC directa para entrar tú mismo. Se guarda en el almacén seguro del sistema.</summary>
    public static string? PantallaVncPasswordGet()
    {
        try { return SecretStore.Create().Get("pantalla:vnc:password"); } catch { return null; }
    }
    /// <summary>Guarda la contraseña de VNC directa en el almacén seguro del sistema.</summary>
    public static void PantallaVncPasswordSet(string password)
    {
        try { SecretStore.Create().Set("pantalla:vnc:password", password); } catch { /* ignora */ }
    }
    /// <summary>Nombre del contenedor de Wichinion: «wichi-motor» o, si ya tienes otro creado con su imagen, ese.</summary>
    public string ContainerName { get; private set; } = "wichi-motor";
    /// <summary>Programas encontrados (ruta completa o el nombre si está en el PATH). Null = no se encontró.</summary>
    public string? DockerExe { get; private set; }
    public string? NodeExe { get; private set; }
    /// <summary>Docker Desktop está instalado aunque «docker» no esté en el PATH.</summary>
    public bool DockerDesktopFound { get; private set; }
    public string DockerWhere { get; private set; } = "";
    public string NodeWhere { get; private set; } = "";

    /// <summary>Solo para pruebas de interfaz: si no es null, CheckAsync devuelve esto y no ejecuta nada.</summary>
    public static Func<Task<List<ComponentState>>>? CheckHook { get; set; }

    private readonly Settings _s;
    private readonly ISecretStore _secrets;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };

    public LocalStack(Settings settings, ISecretStore secrets) { _s = settings; _secrets = secrets; }

    private static bool Win => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
    private static bool Mac => RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    // ───────── Carpetas ─────────
    /// <summary>Carpeta del stack (la que tiene tools\chrome-bridge y tools\nim-gateway): ajuste, variable WICHI_STACK o lugares habituales.</summary>
    public string? StackRoot
    {
        get
        {
            var home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ProyectNona");
            // Primero la carpeta nueva «ProyectNona\OpenCode» (configuración, docker, tools); la antigua «ProyectNona» sigue valiendo.
            var cands = new List<string?> { _s.StackRoot, Environment.GetEnvironmentVariable("WICHI_STACK"),
                @"D:\ProyectNona\OpenCode", @"C:\ProyectNona\OpenCode", Path.Combine(home, "OpenCode"),
                @"D:\ProyectNona", @"C:\ProyectNona", home };
            return cands.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && Directory.Exists(Path.Combine(c, "tools")));
        }
    }

    public string? BridgeDir => StackRoot is { } r && File.Exists(Path.Combine(r, "tools", "chrome-bridge", "server.js")) ? Path.Combine(r, "tools", "chrome-bridge") : null;
    public string? GatewayDir => StackRoot is { } r && File.Exists(Path.Combine(r, "tools", "nim-gateway", "gateway.js")) ? Path.Combine(r, "tools", "nim-gateway") : null;
    // ── Escritorio virtual (VM): estado, encender/apagar y vista en vivo ──
    private static readonly HttpClient _vistaHttp = new() { Timeout = TimeSpan.FromSeconds(4) };
    public const string VmContainer = "wichi-pantalla";

    /// <summary>«no» = la VM no está instalada, «apagada» = existe pero detenida, «encendida» = en marcha.</summary>
    public async Task<string> VmStateAsync()
    {
        if (DockerExe == null) await ResolveToolsAsync();
        if (DockerExe == null) return "no";
        var r = await RunAsync(DockerExe, new[] { "ps", "-a", "--filter", "name=^" + VmContainer + "$", "--format", "{{.State}}" }, 8000);
        var t = r.output.Trim();
        return r.code != 0 || t.Length == 0 ? "no" : t.StartsWith("running", StringComparison.OrdinalIgnoreCase) ? "encendida" : "apagada";
    }

    /// <summary>Enciende o apaga el contenedor de la VM (apagada no gasta RAM). Devuelve false si Docker no pudo.</summary>
    public async Task<bool> VmSetAsync(bool on)
    {
        if (DockerExe == null) return false;
        var r = await RunAsync(DockerExe, new[] { on ? "start" : "stop", VmContainer }, on ? 30_000 : 40_000);
        return r.code == 0;
    }

    /// <summary>Carpeta de «pantalla» (la que tiene pantalla.ps1 y el Dockerfile de la VM): variable WICHI_PANTALLA_DIR o lugares habituales.</summary>
    public static string? PantallaDir
    {
        get
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var cands = new[] { Environment.GetEnvironmentVariable("WICHI_PANTALLA_DIR"), @"D:\Wichi\pantalla", @"C:\Wichi\pantalla", Path.Combine(home, "Wichi", "pantalla") };
            return cands.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && File.Exists(Path.Combine(c, "pantalla.ps1")));
        }
    }

    /// <summary>Crea (o recrea, para que tome el catálogo nuevo) la VM con «pantalla.ps1 iniciar», montando de solo lectura el
    /// catálogo propio de aplicaciones (VmCatalogo) si ya tienes alguna agregada. Solo Windows: el script es PowerShell.</summary>
    public async Task<string?> CrearVmAsync(string? catalogoPath)
    {
        if (!Win) return "La VM se crea con pantalla.ps1 (PowerShell), disponible solo en Windows.";
        var dir = PantallaDir; if (dir == null) return "No encuentro la carpeta «pantalla» (con pantalla.ps1). Indica su ruta con la variable WICHI_PANTALLA_DIR.";
        if (DockerExe == null) await ResolveToolsAsync();
        if (DockerExe == null) return "Necesita Docker y no lo encuentro.";
        var args = new List<string> { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, "pantalla.ps1"), "iniciar" };
        if (catalogoPath != null) { args.Add("-Catalogo"); args.Add(catalogoPath); }
        var r = await RunAsync("powershell.exe", args, 180_000, dir);
        return r.code == 0 ? null : "No pude crear el escritorio virtual: " + string.Join("\n", r.output.Trim().Split('\n').TakeLast(6));
    }

    /// <summary>URL lista para abrir en el navegador: conecta DIRECTO a la pantalla de la VM (VNC por websocket), sin pasar
    /// por el modelo — para que el usuario mismo escriba contraseñas u otra cosa sensible ahí dentro. Null si no se pudo.</summary>
    public async Task<string?> VmVncUrlAsync(string? sesion = null)
    {
        if (!Win) return null;
        var dir = PantallaDir; if (dir == null) return null;
        var args = new List<string> { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(dir, "pantalla.ps1"), "vnc" };
        if (!string.IsNullOrEmpty(sesion)) { args.Add("-Sesion"); args.Add(sesion); }
        var r = await RunAsync("powershell.exe", args.ToArray(), 15_000, dir);
        if (r.code != 0) return null;
        try
        {
            var j = System.Text.Json.Nodes.JsonNode.Parse(r.output.Trim());
            var url = j?["url"]?.GetValue<string>(); var pass = j?["password"]?.GetValue<string>();
            return url == null || pass == null ? null : $"{url}?autoconnect=true&password={Uri.EscapeDataString(pass)}";
        }
        catch { return null; }
    }

    // El estado de Tailscale se consulta con Node (un proceso nuevo): como la vista se actualiza cada 6 s, se recuerda 30 s para no gastar CPU.
    private RemotoInfo? _tsInfo; private DateTime _tsAt;
    private async Task<RemotoInfo> RemotoCachedAsync()
    {
        if (_tsInfo != null && DateTime.UtcNow - _tsAt < TimeSpan.FromSeconds(30)) return _tsInfo;
        _tsInfo = await Remoto.RunAsync("estado"); _tsAt = DateTime.UtcNow;
        return _tsInfo;
    }
    /// <summary>Olvida el estado recordado de Tailscale (se llama tras publicar o detener).</summary>
    public void ForgetRemoto() => _tsAt = default;

    // ── Entorno de desarrollo aislado (wichi-proxy + wichi-dev): donde el agente compila y prueba sin tocar tu PC ──
    public static readonly string[] DevEnvContainers = { "wichi-proxy", "wichi-dev" };

    /// <summary>«no» = no existe, «apagado» = existe pero no está encendido por completo, «encendido» = proxy y entorno en marcha.</summary>
    public async Task<string> DevEnvStateAsync()
    {
        if (DockerExe == null) await ResolveToolsAsync();
        if (DockerExe == null) return "no";
        var r = await RunAsync(DockerExe, new[] { "ps", "-a", "--format", "{{.Names}} {{.State}}" }, 8000);
        if (r.code != 0) return "no";
        var lines = r.output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToList();
        var found = DevEnvContainers.Select(n => lines.FirstOrDefault(l => l.StartsWith(n + " "))).ToList();
        if (found.Any(f => f == null)) return "no";
        return found.All(f => f!.EndsWith("running", StringComparison.OrdinalIgnoreCase)) ? "encendido" : "apagado";
    }

    /// <summary>Enciende (primero el proxy) o apaga el entorno de desarrollo. null = bien; si no, el motivo.</summary>
    public async Task<string?> DevEnvSetAsync(bool on)
    {
        if (DockerExe == null) await ResolveToolsAsync();
        if (DockerExe == null) return "No encuentro Docker.";
        var orden = on ? DevEnvContainers : DevEnvContainers.AsEnumerable().Reverse().ToArray();
        foreach (var n in orden)
        {
            var r = await RunAsync(DockerExe, new[] { on ? "start" : "stop", n }, on ? 30_000 : 40_000);
            if (r.code != 0) return $"No pude {(on ? "encender" : "apagar")} «{n}»: " + r.output.Trim();
        }
        return null;
    }

    /// <summary>Una imagen de la pantalla de la VM (JPEG) y dónde está el puntero (en píxeles de la pantalla real), o null si no responde.</summary>
    public static async Task<(byte[] Jpeg, int X, int Y, int W, int H)?> VmViewAsync(string? sesion = null)
    {
        var tk = PantallaToken();
        if (tk == null) return null;
        try
        {
            var q = string.IsNullOrEmpty(sesion) ? "" : "?sesion=" + Uri.EscapeDataString(sesion);
            using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{PantallaPort}/vista{q}");
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tk);
            using var res = await _vistaHttp.SendAsync(req);
            if (!res.IsSuccessStatusCode) return null;
            var bytes = await res.Content.ReadAsByteArrayAsync();
            int x = -1, y = -1, w = 1280, h = 800;
            if (res.Headers.TryGetValues("X-Puntero", out var v) && v.FirstOrDefault()?.Split(',') is { Length: 4 } p
                && int.TryParse(p[0], out x) && int.TryParse(p[1], out y) && int.TryParse(p[2], out w) && int.TryParse(p[3], out h)) { }
            return (bytes, x, y, Math.Max(1, w), Math.Max(1, h));
        }
        catch { return null; }
    }

    public string WorkspaceDir => !string.IsNullOrWhiteSpace(_s.Workspace) ? _s.Workspace : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Wichi-trabajo");

    // ───────── Utilidades de proceso ─────────
    private static async Task<(int code, string output)> RunAsync(string file, IEnumerable<string> args, int timeoutMs = 10_000, string? cwd = null)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            if (cwd != null) psi.WorkingDirectory = cwd;
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(timeoutMs);
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException) { try { p.Kill(true); } catch { } return (-2, "tiempo agotado"); }
            return (p.ExitCode, (await outTask) + (await errTask));
        }
        catch { return (-1, ""); }
    }

    private async Task<bool> HttpAnswersAsync(string url)
    {
        try { using var r = await _http.GetAsync(url); return true; } // cualquier respuesta (incluso 401) = está arriba
        catch { return false; }
    }

    // ───────── Búsqueda de lo que ya está instalado (para no pedir instalar lo que ya tienes) ─────────
    private static bool OnPath(string exe) => true; // se comprueba ejecutándolo

    private static IEnumerable<string> DockerCandidates()
    {
        if (Win)
        {
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(pf, "Docker", "Docker", "resources", "bin", "docker.exe");
            yield return @"C:\Program Files\Docker\Docker\resources\bin\docker.exe";
            yield return Path.Combine(la, "Programs", "Docker", "Docker", "resources", "bin", "docker.exe");
            yield return Path.Combine(la, "Programs", "DockerDesktop", "resources", "bin", "docker.exe");
            yield return Path.Combine(la, "Docker", "wsl", "docker.exe");
        }
        else if (Mac)
        {
            // OrbStack primero: es el motor de contenedores que usa Wichi en el Mac (gasta mucha menos memoria que Docker Desktop)
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".orbstack", "bin", "docker");
            yield return "/Applications/OrbStack.app/Contents/MacOS/xbin/docker";
            yield return "/usr/local/bin/docker"; yield return "/opt/homebrew/bin/docker";
            yield return "/Applications/Docker.app/Contents/Resources/bin/docker";
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".docker", "bin", "docker");
        }
        else { yield return "/usr/bin/docker"; yield return "/usr/local/bin/docker"; yield return "/snap/bin/docker"; }
    }

    private static IEnumerable<string> DockerDesktopCandidates()
    {
        if (Win)
        {
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            yield return Path.Combine(pf, "Docker", "Docker", "Docker Desktop.exe");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Docker", "Docker", "Docker Desktop.exe");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DockerDesktop", "Docker Desktop.exe");
        }
        else if (Mac) { yield return "/Applications/OrbStack.app"; yield return "/Applications/Docker.app"; }
    }

    private IEnumerable<string> NodeCandidates()
    {
        if (Win)
        {
            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(pf, "nodejs", "node.exe");
            yield return Path.Combine(la, "Programs", "nodejs", "node.exe");
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "nodejs", "node.exe");
            var nvm = Environment.GetEnvironmentVariable("NVM_SYMLINK"); if (!string.IsNullOrEmpty(nvm)) yield return Path.Combine(nvm, "node.exe");
        }
        else { yield return "/usr/local/bin/node"; yield return "/opt/homebrew/bin/node"; yield return "/usr/bin/node"; }
        // Node portátil dentro del paquete del stack
        if (StackRoot is { } r)
            foreach (var dir in new[] { "node", "paquete", "nodejs" })
            {
                var d = Path.Combine(r, dir);
                if (!Directory.Exists(d)) continue;
                string? f = null;
                try { f = Directory.EnumerateFiles(d, Win ? "node.exe" : "node", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true }).FirstOrDefault(); } catch { }
                if (f != null) yield return f;
            }
    }

    /// <summary>Ruta de Docker Desktop.exe: junto al docker.exe encontrado (resources/bin sube a la carpeta de instalacion), en el registro (InstallLocation) o en lugares habituales.</summary>
    private string? FindDockerDesktopExe()
    {
        if (Win)
        {
            try
            {
                var candidates = new List<string>();
                if (DockerExe != null && DockerExe != "docker") candidates.Add(DockerExe);
                foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var d = Path.Combine(dir.Trim(), "docker.exe");
                    if (File.Exists(d)) candidates.Add(d);
                }
                foreach (var cli in candidates)
                {
                    var bin = Path.GetDirectoryName(cli);
                    var root = bin == null ? null : Directory.GetParent(bin)?.Parent?.FullName;
                    if (root != null && File.Exists(Path.Combine(root, "Docker Desktop.exe"))) return Path.Combine(root, "Docker Desktop.exe");
                }
            }
            catch { }
            var fromReg = RegistryInstallLocation("Docker Desktop");
            if (fromReg != null && File.Exists(Path.Combine(fromReg, "Docker Desktop.exe"))) return Path.Combine(fromReg, "Docker Desktop.exe");
        }
        return DockerDesktopCandidates().FirstOrDefault(p => File.Exists(p) || Directory.Exists(p));
    }

    private static string? RegistryInstallLocation(string nameContains)
    {
        if (!Win) return null;
        try
        {
            foreach (var hive in new[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser })
                foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                {
                    using var k = hive.OpenSubKey(path);
                    if (k == null) continue;
                    foreach (var sub in k.GetSubKeyNames())
                    {
                        using var s = k.OpenSubKey(sub);
                        if (s?.GetValue("DisplayName") is string n && n.Contains(nameContains, StringComparison.OrdinalIgnoreCase) && s.GetValue("InstallLocation") is string loc && loc.Length > 0) return loc;
                    }
                }
        }
        catch { }
        return null;
    }

    private static bool WindowsHasInstalled(string nameContains)
    {
        if (!Win) return false;
        try
        {
            foreach (var hive in new[] { Microsoft.Win32.Registry.LocalMachine, Microsoft.Win32.Registry.CurrentUser })
                foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                {
                    using var k = hive.OpenSubKey(path);
                    if (k == null) continue;
                    foreach (var sub in k.GetSubKeyNames())
                    {
                        using var s = k.OpenSubKey(sub);
                        if (s?.GetValue("DisplayName") is string n && n.Contains(nameContains, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
        }
        catch { }
        return false;
    }

    /// <summary>Busca Docker y Node: ruta indicada por la persona, PATH, ubicaciones habituales y (Windows) la lista de programas instalados.</summary>
    private async Task ResolveToolsAsync()
    {
        // Docker
        DockerExe = null; DockerWhere = "";
        var dockerTries = new List<string>();
        if (!string.IsNullOrWhiteSpace(_s.DockerPath)) dockerTries.Add(_s.DockerPath);
        dockerTries.Add("docker");
        dockerTries.AddRange(DockerCandidates().Where(File.Exists));
        foreach (var d in dockerTries)
        {
            if ((await RunAsync(d, new[] { "--version" }, 6000)).code == 0) { DockerExe = d; DockerWhere = d == "docker" ? "en el PATH" : d; break; }
        }
        DockerDesktopFound = DockerExe != null || DockerDesktopCandidates().Any(p => File.Exists(p) || Directory.Exists(p)) || WindowsHasInstalled("Docker Desktop");
        // Node
        NodeExe = null; NodeWhere = "";
        var nodeTries = new List<string>();
        if (!string.IsNullOrWhiteSpace(_s.NodePath)) nodeTries.Add(_s.NodePath);
        nodeTries.Add("node");
        nodeTries.AddRange(NodeCandidates().Where(File.Exists));
        foreach (var n in nodeTries)
        {
            if ((await RunAsync(n, new[] { "--version" }, 6000)).code == 0) { NodeExe = n; NodeWhere = n == "node" ? "en el PATH" : n; break; }
        }
    }

    /// <summary>Busca un contenedor de Wichinion ya creado (por nombre «wichi-motor» o por su imagen) para no crear otro. Devuelve (nombre, estado) o null.</summary>
    private async Task<(string name, string state)?> FindContainerAsync()
    {
        var r = await RunAsync(DockerExe!, new[] { "ps", "-a", "--format", "{{.Names}}|{{.Image}}|{{.State}}" }, 12_000);
        if (r.code != 0) return null;
        (string name, string state)? best = null;
        foreach (var line in r.output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = line.Trim().Split('|');
            if (p.Length < 3) continue;
            if (p[0] == "wichi-motor") return (p[0], p[2]);
            if (best == null && p[1].Contains("wichi-motor", StringComparison.OrdinalIgnoreCase)) best = (p[0], p[2]);
        }
        return best;
    }

    /// <summary>true si ya hay en este PC la imagen de Wichinion («wichi-motor»): crear el contenedor no la vuelve a construir.</summary>
    public async Task<bool> HasMotorImageAsync()
    {
        if (DockerExe == null) return false;
        var r = await RunAsync(DockerExe, new[] { "images", "--format", "{{.Repository}}:{{.Tag}}" }, 12_000);
        return r.code == 0 && r.output.Split('\n').Any(l => l.Contains("wichi-motor", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Solo hace falta «npm install» si package.json declara dependencias y todavía no existe node_modules (la pasarela NIM no tiene ninguna).</summary>
    private static bool NeedsNpmInstall(string? dir)
    {
        if (dir == null || Directory.Exists(Path.Combine(dir, "node_modules"))) return false;
        try
        {
            var pj = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "package.json")));
            return (pj?["dependencies"] as System.Text.Json.Nodes.JsonObject)?.Count > 0;
        }
        catch { return false; }
    }

    public bool BridgeNeedsInstall => NeedsNpmInstall(BridgeDir);
    public bool GatewayNeedsInstall => NeedsNpmInstall(GatewayDir);

    // ───────── Modo paquete (la .app de macOS): modelo MLX + Wichinion, sin Docker ni Node ─────────
    public const int ColibriPort = 8000, WichinionPort = 4097;

    /// <summary>Carpeta del paquete (variable WICHI_STACK_DIR) si trae iniciar-stack.sh; null = modo normal (Docker, puente, pasarela).</summary>
    public static string? PackageDir
    {
        get
        {
            var d = Environment.GetEnvironmentVariable("WICHI_STACK_DIR");
            return !string.IsNullOrWhiteSpace(d) && File.Exists(Path.Combine(d.Trim(), "iniciar-stack.sh")) ? d.Trim() : null;
        }
    }

    /// <summary>true si la URL responde con éxito (2xx). Distinto de HttpAnswersAsync, que da por buena cualquier respuesta.</summary>
    private async Task<bool> HttpOkAsync(string url)
    {
        try { using var r = await _http.GetAsync(url); return r.IsSuccessStatusCode; }
        catch { return false; }
    }

    public async Task<List<ComponentState>> CheckPackageAsync()
    {
        var colibriT = HttpOkAsync($"http://127.0.0.1:{ColibriPort}/health");
        var modelsT = HttpOkAsync($"http://127.0.0.1:{ColibriPort}/v1/models");
        var wichT = HttpOkAsync($"http://127.0.0.1:{WichinionPort}/health");
        bool colibri = await colibriT || await modelsT, wich = await wichT;
        return new List<ComponentState>
        {
            new("colibri", "MLX (modelo de IA)", "El motor de modelos de este equipo: MLX de Apple carga el modelo localmente en la GPU del Mac. La primera vez hay que descargar el modelo.", colibri ? Level.Ok : Level.Stopped,
                colibri ? $"Responde en http://127.0.0.1:{ColibriPort}" : "Apagado. Al encender por primera vez descarga el modelo: puede tardar y ocupar varios GB."),
            new("wichinion", "Wichinion", "El motor propio de Wichi (el servidor al que se conecta la app, puerto " + WichinionPort + ").", wich ? Level.Ok : Level.Stopped,
                wich ? $"Responde en http://127.0.0.1:{WichinionPort}" : "Apagado."),
        };
    }

    /// <summary>Ejecuta iniciar-stack.sh / detener-stack.sh con /bin/sh sin bloquear ni atar la salida (lo que arranque queda corriendo).</summary>
    public async Task<string?> RunPackageScriptAsync(string script, int timeoutMs = 240_000)
    {
        var dir = PackageDir; if (dir == null) return "No encuentro la carpeta del paquete (WICHI_STACK_DIR).";
        var file = Path.Combine(dir, script);
        if (!File.Exists(file)) return $"Falta {script} en {dir}.";
        try
        {
            var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, WorkingDirectory = dir, CreateNoWindow = true };
            psi.ArgumentList.Add(file);
            using var p = Process.Start(psi)!;
            using var cts = new CancellationTokenSource(timeoutMs);
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException) { return $"{script} sigue ejecutándose (tarda más de {timeoutMs / 1000} s: quizá está descargando el modelo)."; }
            return p.ExitCode == 0 ? null : $"{script} terminó con error (código {p.ExitCode}).";
        }
        catch (Exception e) { return $"No pude ejecutar {script}: " + e.Message; }
    }

    // ── Modelo de IA de MLX (modelo-stack.sh) ──
    public sealed record ModelStatus(bool Ready, string? Dir, bool Downloading, string ModelsFolder, string ColiStatus);

    /// <summary>Ejecuta modelo-stack.sh con /bin/sh y devuelve su salida. Recoge la salida por eventos (no se queda colgado si algo queda corriendo en segundo plano).</summary>
    public async Task<(int Code, string Output)> ModelScriptAsync(int timeoutMs, params string[] args)
    {
        var dir = PackageDir; if (dir == null) return (-1, "ERROR: no encuentro la carpeta del paquete (WICHI_STACK_DIR).");
        var file = Path.Combine(dir, "modelo-stack.sh");
        if (!File.Exists(file)) return (-1, "ERROR: falta modelo-stack.sh en " + dir);
        try
        {
            var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, WorkingDirectory = dir, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            psi.ArgumentList.Add(file);
            foreach (var a in args) psi.ArgumentList.Add(a);
            var sb = new StringBuilder(); var gate = new object();
            using var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (gate) sb.AppendLine(e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (gate) sb.AppendLine(e.Data); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            using var cts = new CancellationTokenSource(timeoutMs);
            try { await p.WaitForExitAsync(cts.Token); }
            catch (OperationCanceledException) { lock (gate) return (-2, sb.ToString() + "ERROR: tiempo agotado"); }
            await Task.Delay(300); // deja llegar las últimas líneas
            lock (gate) return (p.ExitCode, sb.ToString());
        }
        catch (Exception e) { return (-1, "ERROR: " + e.Message); }
    }

    public async Task<ModelStatus> ModelStatusAsync() => ParseModelStatus((await ModelScriptAsync(600_000, "estado")).Output);

    /// <summary>Interpreta la salida de «modelo-stack.sh estado».</summary>
    public static ModelStatus ParseModelStatus(string output)
    {
        var r = (Code: 0, Output: output);
        bool ready = false, down = false; string? mdir = null; string folder = "";
        var cli = new StringBuilder(); bool inCli = false;
        foreach (var raw in r.Output.Replace("\r", "").Split('\n'))
        {
            if (inCli) { cli.AppendLine(raw); continue; }
            if (raw.StartsWith("--- coli status")) { inCli = true; continue; }
            if (raw.StartsWith("modelo_listo=")) ready = raw.EndsWith("=si");
            else if (raw.StartsWith("modelo_dir=")) mdir = raw["modelo_dir=".Length..].Trim();
            else if (raw.StartsWith("modelo_descargando=")) down = raw.EndsWith("=si");
            else if (raw.StartsWith("carpeta_modelos=")) folder = raw["carpeta_modelos=".Length..].Trim();
        }
        var text = cli.ToString().Trim();
        if (text.Length == 0 && !r.Output.Contains("modelo_listo=")) text = r.Output.Trim();   // un error del script se muestra tal cual
        return new ModelStatus(ready, mdir, down, folder, text);
    }

    public async Task<string> ModelCatalogAsync() => (await ModelScriptAsync(300_000, "catalogo")).Output.Trim();
    public async Task<string> ModelDownloadAsync(string? id) => (await ModelScriptAsync(120_000, string.IsNullOrWhiteSpace(id) ? new[] { "descargar" } : new[] { "descargar", id.Trim() })).Output.Trim();
    public async Task<string> ModelUseAsync(string dir) => (await ModelScriptAsync(120_000, "usar", dir)).Output.Trim();
    public async Task<string> ModelCancelAsync() => (await ModelScriptAsync(60_000, "cancelar")).Output.Trim();

    public async Task<(bool Running, string Log)> ModelProgressAsync()
    {
        var o = (await ModelScriptAsync(60_000, "progreso")).Output.Replace("\r", "");
        var lines = o.Split('\n').ToList();
        bool running = lines.Any(l => l.Trim() == "en_curso=si");
        var log = string.Join("\n", lines.Where(l => !l.StartsWith("en_curso="))).Trim();
        return (running, log);
    }

    public Task EnsureToolsAsync() => ResolveToolsAsync();

    public Task<string?> StartPackageAsync() => RunPackageScriptAsync("iniciar-stack.sh");
    public Task<string?> StopPackageAsync() => RunPackageScriptAsync("detener-stack.sh");

    // ───────── Comprobación de estado ─────────
    public async Task<List<ComponentState>> CheckAsync()
    {
        if (CheckHook != null) return await CheckHook();
        if (PackageDir != null) return await CheckPackageAsync();
        await ResolveToolsAsync();
        var serverT = HttpAnswersAsync($"http://127.0.0.1:{ServerPort}/api/info");
        var bridgeT = HttpAnswersAsync($"http://127.0.0.1:{BridgePort}/health");
        var gatewayT = HttpAnswersAsync($"http://127.0.0.1:{GatewayPort}/health");

        var list = new List<ComponentState>();
        bool dockerCli = DockerExe != null;
        bool dockerRunning = false;
        (string name, string state)? cont = null;
        string dockerVersion = "";
        if (dockerCli)
        {
            var info = await RunAsync(DockerExe!, new[] { "info", "--format", "{{.ServerVersion}}" }, 12_000);
            dockerRunning = info.code == 0;
            if (dockerRunning) { dockerVersion = "versión " + info.output.Trim(); cont = await FindContainerAsync(); if (cont != null) ContainerName = cont.Value.name; }
        }
        const string DockerAbout = "Corre el contenedor de Wichinion.";
        if (dockerRunning) list.Add(new("docker", "Docker", DockerAbout, Level.Ok, dockerVersion + " · encontrado " + DockerWhere));
        else if (dockerCli) list.Add(new("docker", "Docker", DockerAbout, Level.Stopped, "Ya está instalado (" + DockerWhere + "), pero Docker Desktop no está abierto. Pulsa «Encender Docker»."));
        else if (DockerDesktopFound) list.Add(new("docker", "Docker", DockerAbout, Level.Stopped, "Docker Desktop ya está instalado en este PC (no estaba en el PATH). Pulsa «Encender Docker»; no hace falta instalar nada."));
        else list.Add(new("docker", "Docker", DockerAbout, Level.Missing, "No lo encuentro: busqué en el PATH, las carpetas habituales y la lista de programas instalados. Si lo tienes en otro lugar, indica su ruta abajo, en «Carpetas»."));

        // OrbStack para macOS (equivalente a Docker Desktop)
        if (Mac)
        {
            var orbStackOk = Directory.Exists(OrbStackApp) || File.Exists(OrbStackCLI);
            if (orbStackOk)
                list.Add(new("orbstack", "OrbStack", "Motor de contenedores ligero para macOS.", Level.Ok, "Encontrado en /Applications/OrbStack.app"));
            else
                list.Add(new("orbstack", "OrbStack", "Motor de contenedores ligero para macOS.", Level.Missing, "No encontrado. Instala OrbStack desde orbstack.dev."));
        }

        bool serverUp = await serverT;
        const string ContAbout = "Wichinion, el servidor de Wichi, en el puerto 4097.";
        if (!dockerCli && !DockerDesktopFound)
            list.Add(new("container", "Wichinion (contenedor)", ContAbout, serverUp ? Level.Ok : Level.Stopped, serverUp ? "Responde (corre fuera de Docker o ya estaba activo)." : "Necesita Docker."));
        else if (!dockerRunning)
            list.Add(new("container", "Wichinion (contenedor)", ContAbout, serverUp ? Level.Ok : Level.Stopped, serverUp ? "Responde (ya estaba activo)." : "Necesita Docker encendido para revisar si ya lo tienes creado."));
        else if (cont == null)
        {
            bool img = await HasMotorImageAsync();
            list.Add(new("container", "Wichinion (contenedor)", ContAbout, Level.Missing,
                img ? "Aún no hay contenedor, pero la imagen de Wichinion YA está en este PC: crearlo no la construye de nuevo." : "Aún no hay contenedor ni imagen de Wichinion: crearlo construye la imagen (ocupa espacio en disco)."));
        }
        else if (cont.Value.state == "running")
            list.Add(new("container", "Wichinion (contenedor)", ContAbout, serverUp ? Level.Ok : Level.Stopped,
                serverUp ? $"«{cont.Value.name}» activo en http://localhost:{ServerPort}" : $"«{cont.Value.name}» corre, pero el servidor aún no responde (espera unos segundos)."));
        else list.Add(new("container", "Wichinion (contenedor)", ContAbout, Level.Stopped, $"Ya tienes el contenedor «{cont.Value.name}» (apagado). Solo hay que encenderlo."));

        // Piezas opcionales: necesitan Node y la carpeta del stack
        bool nodeOk = NodeExe != null;
        string BridgeNeeds() => !nodeOk ? "Necesita Node.js." : BridgeDir == null ? "Falta la carpeta del stack (tools\\chrome-bridge)." : "Apagado.";
        string GatewayNeeds() => !nodeOk ? "Necesita Node.js." : GatewayDir == null ? "Falta la carpeta del stack (tools\\nim-gateway)." : "Apagada.";
        var bridgeOk = await bridgeT; var gatewayOk = await gatewayT;
        // Escritorio virtual, entorno de desarrollo y acceso desde fuera de casa: también se manejan desde aquí
        {
            var vm = dockerRunning ? await VmStateAsync() : "docker-apagado";
            const string VmAbout = "Un escritorio Linux aislado donde el agente ve la pantalla y usa ratón y teclado.";
            list.Add(new("vm", "Escritorio virtual (VM)", VmAbout,
                vm == "encendida" ? Level.Ok : vm == "no" ? Level.Missing : Level.Stopped,
                vm switch { "encendida" => "Encendido.", "apagada" => "Apagado: no gasta memoria.", "no" => "Aún no está creado: se crea desde la carpeta D:\\Wichi\\pantalla (pantalla.ps1 iniciar).", _ => "Necesita Docker encendido." }, true));
            var dev = dockerRunning ? await DevEnvStateAsync() : "docker-apagado";
            const string DevAbout = "Donde el agente compila y prueba tus proyectos sin tocar tu PC (sin internet libre).";
            list.Add(new("entorno", "Entorno de desarrollo", DevAbout,
                dev == "encendido" ? Level.Ok : dev == "no" ? Level.Missing : Level.Stopped,
                dev switch { "encendido" => "Encendido. Se apaga solo tras 30 minutos sin comandos.", "apagado" => "Apagado.", "no" => "Aún no está creado: se crea con entorno.ps1 iniciar.", _ => "Necesita Docker encendido." }, true));
            var tsInfo = Remoto.Script() == null ? null : await RemotoCachedAsync();
            if (tsInfo == null) list.Add(new("tailscale", "Acceso desde fuera de casa", "Llegar a Wichi desde el celular por una red privada (Tailscale).", Level.Missing, "Falta la herramienta entorno\\remoto.mjs.", true));
            else list.Add(new("tailscale", "Acceso desde fuera de casa", "Llegar a Wichi desde el celular por una red privada (Tailscale).",
                tsInfo.Ok && tsInfo.Publicado ? Level.Ok : tsInfo.Estado == "sin-instalar" ? Level.Missing : Level.Stopped,
                tsInfo.Ok ? tsInfo.Mensaje : tsInfo.Mensaje, true));
        }
        list.Add(new("bridge", "Puente de Chrome", $"Deja que el agente use tu Chrome (puerto {BridgePort}).",
            bridgeOk ? Level.Ok : (!nodeOk || BridgeDir == null) ? Level.Missing : Level.Stopped, bridgeOk ? "Activo." : BridgeNeeds(), true));
        list.Add(new("gateway", "Pasarela de NVIDIA NIM", $"Reintentos y respaldos para los modelos de NVIDIA (puerto {GatewayPort}).",
            gatewayOk ? Level.Ok : (!nodeOk || GatewayDir == null) ? Level.Missing : Level.Stopped, gatewayOk ? "Activa." : GatewayNeeds(), true));
        if (VsixPath != null)
        {
            var code = FindVsCode();
            bool inst = code != null && await VsCodeHasWichiAsync(code);
            list.Add(new("vscode", "Wichi para VS Code", "Chat de Wichi dentro de VS Code.", inst ? Level.Ok : code == null ? Level.Missing : Level.Stopped,
                inst ? "Instalada en VS Code." : code == null ? "No encuentro VS Code en este PC (instálalo desde code.visualstudio.com y vuelve aquí)." : "VS Code está listo: pulsa «Instalar» y reinicia VS Code.", true));
        }
        list.Add(new("node", "Node.js", "Lo usan el puente y la pasarela.", nodeOk ? Level.Ok : Level.Missing, nodeOk ? "Encontrado " + NodeWhere : "No lo encuentro (busqué en el PATH y las carpetas habituales). Si lo tienes en otro lugar, indica su ruta abajo, en «Carpetas».", true));
        return list;
    }

    /// <summary>true si Wichinion en Docker (puerto 4097) ya está respondiendo.</summary>
    public Task<bool> IsServerUpAsync() => HttpAnswersAsync($"http://127.0.0.1:{ServerPort}/api/info");

    // ───────── Acciones ─────────
    public async Task<string?> StartDockerAsync(CancellationToken ct = default)
    {
        if (DockerExe == null && !DockerDesktopFound) await ResolveToolsAsync();
        if (DockerExe != null && (await RunAsync(DockerExe, new[] { "info" }, 8000)).code == 0) return null;
        try
        {
            if (Win)
            {
                var exe = FindDockerDesktopExe();
                if (exe == null) return "No encuentro el programa «Docker Desktop». Ábrelo desde el menú Inicio (o indica la ruta de docker.exe en «Carpetas»).";
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
            }
            else if (Mac)
            {
                if (Directory.Exists(OrbStackApp) || File.Exists(OrbStackCLI))
                    Process.Start("open", new[] { "-a", "OrbStack" });
                else
                    Process.Start("open", new[] { "-a", "Docker" });
            }
            else return "En Linux, enciende el servicio con: sudo systemctl start docker";
        }
        catch (Exception e) { return "No pude abrir Docker: " + e.Message; }
        for (int i = 0; i < 30; i++)
        {
            await Task.Delay(3000, ct);
            if ((await RunAsync(DockerExe ?? "docker", new[] { "info" }, 8000)).code == 0) return null;
        }
        return "Docker no terminó de arrancar en 90 s. Ábrelo a mano y vuelve a intentarlo.";
    }

    /// <summary>Cierra Docker Desktop (y con él su motor) para liberar memoria. «docker desktop stop»; si no existe, cierra sus procesos.</summary>
    public async Task<string?> StopDockerAsync()
    {
        if (DockerExe == null) return null;
        if ((await RunAsync(DockerExe, new[] { "info" }, 8000)).code != 0) return null; // ya estaba apagado
        var r = await RunAsync(DockerExe, new[] { "desktop", "stop" }, 120_000);
        if (r.code != 0 && Win)
        {
            await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", "Get-Process 'Docker Desktop','com.docker.backend','com.docker.build' -ErrorAction SilentlyContinue | Stop-Process -Force; wsl.exe --terminate docker-desktop 2>$null" }, 30_000);
        }
        for (int i = 0; i < 15; i++)
        {
            await Task.Delay(2000);
            if ((await RunAsync(DockerExe, new[] { "info" }, 8000)).code != 0) return null;
        }
        return "Docker sigue encendido: ciérralo desde su icono en la bandeja del sistema.";
    }

    public async Task<string?> StartContainerAsync()
    {
        // Si el contenedor existe pero tiene configuración antigua (NIM en la nube en lugar de local),
        // lo recrea automáticamente con los parámetros correctos. Así el usuario nunca tiene que hacer nada manual.
        var envCheck = await RunAsync(DockerExe ?? "docker", new[] { "inspect", "--format", "{{json .Config.Env}}", ContainerName }, 10_000);
        if (envCheck.code == 0 && !envCheck.output.Contains("MOTOR_NIM_BASE=http://host.docker.internal:8780/v1"))
        {
            var recreando = await StopContainerAsync();
            if (recreando != null) return recreando;
            var creado = await CreateContainerAsync();
            if (creado != null) return creado;
        }
        var r = await RunAsync(DockerExe ?? "docker", new[] { "start", ContainerName }, 30_000);
        return r.code == 0 ? null : "No pude encender el contenedor: " + r.output.Trim();
    }

    public async Task<string?> StopContainerAsync()
    {
        var r = await RunAsync(DockerExe ?? "docker", new[] { "stop", ContainerName }, 40_000);
        return r.code == 0 ? null : "No pude apagar el contenedor: " + r.output.Trim();
    }

    /// <summary>La carpeta de Wichinion (la que tiene src\\server.js y el Dockerfile): variable WICHI_MOTOR_DIR o lugares habituales.</summary>
    public static string? FindMotorDir()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var cands = new[] { Environment.GetEnvironmentVariable("WICHI_MOTOR_DIR"), @"D:\Wichi\motor", @"C:\Wichi\motor", Path.Combine(home, "Wichi", "motor") };
        return cands.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && File.Exists(Path.Combine(c, "src", "server.js")) && File.Exists(Path.Combine(c, "Dockerfile")));
    }

    /// <summary>Crea el contenedor «wichi-motor» (construye la imagen de Wichinion si no existe) con una carpeta de trabajo y una contraseña que se guarda en el almacén seguro.</summary>
    public async Task<string?> CreateContainerAsync()
    {
        if (DockerExe == null) return "Docker no está disponible.";
        if (await FindContainerAsync() is { } ya) { ContainerName = ya.name; return $"Ya tienes un contenedor de Wichinion («{ya.name}»): no hace falta crear otro. Enciéndelo."; }
        Directory.CreateDirectory(WorkspaceDir);
        if (!await HasMotorImageAsync())
        {
            var dir = FindMotorDir();
            if (dir == null) return "No encuentro la carpeta de Wichinion (la que tiene src\\server.js y el Dockerfile). Indica su ruta con la variable WICHI_MOTOR_DIR.";
            var b = await RunAsync(DockerExe, new[] { "build", "-t", "wichi-motor", dir }, 900_000); // la primera vez descarga la imagen base de Node
            if (b.code != 0) return "No pude preparar la imagen de Wichinion: " + string.Join("\n", b.output.Trim().Split('\n').TakeLast(4));
        }
        var pw = _secrets.Get("local:password") ?? Wichi.Core.Passwords.Generate();
        _secrets.Set("local:password", pw);
        var extra = new List<string>();
        if (PantallaToken() is { } tk) { extra.Add("-e"); extra.Add($"MOTOR_PANTALLA_URL=http://host.docker.internal:{PantallaPort}/mcp"); extra.Add("-e"); extra.Add("MOTOR_PANTALLA_TOKEN=" + tk); }
        var r = await RunAsync(DockerExe, new[]
        {
            // Solo este equipo: sin "127.0.0.1:" delante, Docker publica en 0.0.0.0 (toda la LAN y la red de Tailscale), igual que si no hubiera contraseña.
            "create", "--name", ContainerName, "-p", $"127.0.0.1:{ServerPort}:4097", "-v", "wichi-motor-data:/data", "-v", WorkspaceDir + ":/workspace",
            "-e", "MOTOR_PASSWORD=" + pw, "-e", "MOTOR_NIM_BASE=http://host.docker.internal:8780/v1", "--add-host", "host.docker.internal:host-gateway", "--restart", "unless-stopped",
        }.Concat(extra).Append("wichi-motor"), 120_000);
        return r.code == 0 ? null : "No pude crear el contenedor: " + r.output.Trim();
    }

    public async Task<string?> StartNodeAsync(string? dir, string script, int port, string name)
    {
        if (dir == null) return $"Falta la carpeta de {name}.";
        if (await HttpAnswersAsync($"http://127.0.0.1:{port}/health")) return null;
        if (NeedsNpmInstall(dir))
        {
            var npm = await RunAsync(Win ? "npm.cmd" : "npm", new[] { "install" }, 300_000, dir);
            if (npm.code != 0) return $"No pude instalar las dependencias de {name}: " + npm.output.Trim();
        }
        try
        {
            Process.Start(new ProcessStartInfo(NodeExe ?? "node", script) { WorkingDirectory = dir, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden }); // desacoplado: no hereda la salida de la app
        }
        catch (Exception e) { return $"No pude arrancar {name}: " + e.Message; }
        for (int i = 0; i < 10; i++) { await Task.Delay(1000); if (await HttpAnswersAsync($"http://127.0.0.1:{port}/health")) return null; }
        return $"{name} no respondió en 10 s.";
    }

    public async Task<string?> StartBridgeAsync()
    {
        var e = await StartNodeAsync(BridgeDir, "server.js", BridgePort, "el puente de Chrome");
        if (e == null) await OpenBridgePairingAsync();   // deja 60 s para que la extensión se empareje sola
        return e;
    }

    /// <summary>El token del puente de Chrome (lo crea el puente al arrancar). Nunca se muestra ni se guarda en otro lado.</summary>
    public string? BridgeToken()
    {
        try { var f = BridgeDir == null ? null : Path.Combine(BridgeDir, "token.txt"); return f != null && File.Exists(f) && File.ReadAllText(f).Trim() is { Length: >= 16 } t ? t : null; } catch { return null; }
    }

    /// <summary>Abre por 60 s la ventana en la que la extensión de Chrome puede pedir su token (una vez, solo desde el propio Chrome).</summary>
    public async Task<string?> OpenBridgePairingAsync()
    {
        var tk = BridgeToken(); if (tk == null) return "El puente aún no creó su token.";
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{BridgePort}/pair/open");
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tk);
            using var r = await http.SendAsync(req);
            return r.IsSuccessStatusCode ? null : "El puente no abrió el emparejamiento (" + (int)r.StatusCode + ").";
        }
        catch (Exception e) { return "No pude hablar con el puente: " + e.Message; }
    }

    // ───────── Wichi para VS Code ─────────
    /// <summary>El .vsix que viene en el paquete (stack\extras\wichi-vscode.vsix), si está.</summary>
    public string? VsixPath => StackRoot is { } r && Directory.Exists(Path.Combine(r, "extras")) && Directory.GetFiles(Path.Combine(r, "extras"), "wichi-*.vsix").OrderBy(f => f).LastOrDefault() is { } f ? f : null;

    public static string? FindVsCode()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var cands = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            cands.Add(Path.Combine(local, "Programs", "Microsoft VS Code", "bin", "code.cmd"));
            cands.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "bin", "code.cmd"));
        }
        else { cands.Add("/usr/local/bin/code"); cands.Add("/usr/bin/code"); cands.Add("/Applications/Visual Studio Code.app/Contents/Resources/app/bin/code"); }
        foreach (var c in cands) if (File.Exists(c)) return c;
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            foreach (var n in OperatingSystem.IsWindows() ? new[] { "code.cmd" } : new[] { "code" })
                try { var f = Path.Combine(d.Trim(), n); if (File.Exists(f)) return f; } catch { }
        return null;
    }

    private static async Task<bool> VsCodeHasWichiAsync(string code)
    {
        var r = await RunAsync(code, new[] { "--list-extensions" }, 20_000);
        return r.code == 0 && r.output.Split('\n').Any(l => l.Trim().Equals("diegovelandia.wichi", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Instala (o actualiza) la extensión de Wichi en VS Code con el .vsix del paquete. Hay que reiniciar VS Code.</summary>
    public async Task<string?> InstallVsCodeAsync()
    {
        var vsix = VsixPath; if (vsix == null) return "No encuentro el archivo .vsix de Wichi en el paquete.";
        var code = FindVsCode(); if (code == null) return "No encuentro VS Code en este PC.";
        var r = await RunAsync(code, new[] { "--install-extension", vsix, "--force" }, 120_000);
        return r.code == 0 ? null : "VS Code no la instaló: " + r.output.Trim();
    }
    public Task<string?> StartGatewayAsync() => StartNodeAsync(GatewayDir, "gateway.js", GatewayPort, "la pasarela NIM");

    /// <summary>Apaga lo que escucha en ese puerto, pero solo si es un proceso de Node (nunca otra cosa).</summary>
    public async Task<string?> StopPortAsync(int port)
    {
        if (Win)
        {
            var script = $"Get-NetTCPConnection -State Listen -LocalPort {port} -ErrorAction SilentlyContinue | ForEach-Object {{ $p = Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue; if ($p -and $p.ProcessName -eq 'node') {{ Stop-Process -Id $p.Id -Force }} }}";
            await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", script }, 15_000);
        }
        else
        {
            var r = await RunAsync("sh", new[] { "-c", $"for p in $(lsof -ti tcp:{port} -sTCP:LISTEN 2>/dev/null); do case \"$(ps -p $p -o comm= 2>/dev/null)\" in *node*) kill $p;; esac; done" }, 10_000);
        }
        await Task.Delay(800);
        return await HttpAnswersAsync($"http://127.0.0.1:{port}/health") ? "Sigue activo: ciérralo desde su propia ventana." : null;
    }

    public Task<string?> StopBridgeAsync() => StopPortAsync(BridgePort);
    public Task<string?> StopGatewayAsync() => StopPortAsync(GatewayPort);

    /// <summary>La contraseña de Wichinion en Docker: del propio contenedor (docker inspect) o la guardada por la app.</summary>
    public async Task<string?> ReadLocalPasswordAsync()
    {
        var r = await RunAsync(DockerExe ?? "docker", new[] { "inspect", "-f", "{{range .Config.Env}}{{println .}}{{end}}", ContainerName }, 12_000);
        if (r.code == 0)
        {
            var line = r.output.Split('\n').FirstOrDefault(l => l.StartsWith("MOTOR_PASSWORD=")) ?? r.output.Split('\n').FirstOrDefault(l => l.StartsWith("OPENCODE_SERVER_PASSWORD="));
            if (line != null) return line[(line.IndexOf('=') + 1)..].Trim();
        }
        return _secrets.Get("local:password");
    }

    // ───────── Guía de instalación de lo que falte ─────────
    public static List<GuideStep> GuideFor(string id)
    {
        GuideAction Url(string l, string u) => new(l, "url", u);
        GuideAction Copy(string l, string v) => new(l, "copy", v);
        switch (id)
        {
            case "docker":
                if (Win) return new()
                {
                    new("0. Antes de instalar: revisa que no lo tengas", "Esta guía solo sale si no encontré Docker (busqué en el PATH, las carpetas habituales y los programas instalados). Si crees que ya lo tienes en otro lugar, escribe la ruta de docker.exe abajo, en «Carpetas» (suele ser C:\\Program Files\\Docker\\Docker\\resources\\bin\\docker.exe) y pulsa «Actualizar estado»: así no se instala dos veces ni gasta espacio de nuevo.", new()),
                    new("1. Instala Docker Desktop", "Descárgalo del sitio oficial (gratis para uso personal) o instálalo con winget desde una ventana de PowerShell.",
                        new() { Url("Abrir la descarga", "https://www.docker.com/products/docker-desktop/"), Copy("Copiar comando winget", "winget install -e --id Docker.DockerDesktop") }),
                    new("2. Activa lo que Docker necesita", "Docker usa WSL 2. Si el instalador lo pide, acepta; en la BIOS debe estar activada la virtualización. Puede pedir reiniciar el PC.",
                        new() { Url("Guía de WSL 2", "https://learn.microsoft.com/windows/wsl/install"), Copy("Copiar «wsl --install»", "wsl --install") }),
                    new("3. Ábrelo una vez", "Abre Docker Desktop, acepta los términos y espera a que diga «Engine running». Vuelve aquí y pulsa «Actualizar estado».", new()),
                };
                if (Mac) return new()
                {
                    new("1. Instala Docker Desktop", "Descárgalo del sitio oficial o con Homebrew.", new() { Url("Abrir la descarga", "https://www.docker.com/products/docker-desktop/"), Copy("Copiar comando brew", "brew install --cask docker") }),
                    new("2. Ábrelo una vez", "Abre Docker, acepta los permisos y espera a que diga «Engine running». Luego pulsa «Actualizar estado».", new()),
                };
                return new()
                {
                    new("1. Instala Docker Engine", "En Linux se instala el motor de Docker según tu distribución.", new() { Url("Guía oficial", "https://docs.docker.com/engine/install/") }),
                    new("2. Enciéndelo y permítete usarlo", "Arranca el servicio y añade tu usuario al grupo docker (cierra sesión y vuelve a entrar).", new() { Copy("Copiar comandos", "sudo systemctl enable --now docker && sudo usermod -aG docker $USER") }),
                };
            case "container":
                return new()
                {
                    new("Crear el contenedor de Wichinion", "Pulsa «Crear contenedor»: la app construye la imagen de Wichinion con la carpeta de Wichinion de este PC (la primera vez tarda unos minutos), crea una carpeta de trabajo para el agente y una contraseña (se guarda en el almacén seguro del sistema). Necesita Docker encendido.", new()),
                };
            case "node":
                return new()
                {
                    new("Instala Node.js (versión LTS)", "Solo hace falta para el puente de Chrome y la pasarela NIM. Wichinion funciona sin ellos.",
                        new() { Url("Abrir nodejs.org", "https://nodejs.org/"), Copy(Win ? "Copiar comando winget" : "Copiar comando brew", Win ? "winget install -e --id OpenJS.NodeJS.LTS" : "brew install node") }),
                    new("Reabre la app", "Después de instalar Node, cierra y vuelve a abrir Wichi para que lo encuentre; luego pulsa «Actualizar estado».", new()),
                };
            case "bridge":
                return new()
                {
                    new("1. Falta la carpeta del stack", "El puente vive en la carpeta del stack (tools\\chrome-bridge). Si la tienes en otro lugar, elígela abajo en «Carpeta del stack». Si no la tienes, pide a Diego el paquete portátil del stack.", new()),
                    new("2. Instala la extensión en Chrome (una sola vez)", "Enciende el puente. En Chrome abre chrome://extensions, activa «Modo de desarrollador» (arriba a la derecha), pulsa «Cargar descomprimida» y elige la carpeta de la extensión (el botón «Copiar ruta de la extensión» te la da). La extensión solo controla las pestañas del grupo naranja «Wichi».", new() { Copy("Copiar chrome://extensions", "chrome://extensions") }),
                    new("3. Emparejar (sin copiar claves)", "Con la extensión recién instalada, ya está: se empareja sola durante el minuto siguiente a encender el puente. Si pasó ese tiempo, pulsa «Emparejar Chrome». La insignia «ON» en la extensión confirma que está conectada.", new()),
                };
            case "gateway":
                return new()
                {
                    new("Falta la carpeta del stack", "La pasarela vive en la carpeta del stack (tools\\nim-gateway). Elígela abajo en «Carpeta del stack». Es opcional: sin ella, Wichinion puede hablar directo con NVIDIA usando tu clave.", new()),
                };
        }
        return new();
    }
}

public static class Passwords
{
    public static string Generate(int n = 24)
    {
        const string abc = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var sb = new StringBuilder();
        for (int i = 0; i < n; i++) sb.Append(abc[System.Security.Cryptography.RandomNumberGenerator.GetInt32(abc.Length)]);
        return sb.ToString();
    }
}
