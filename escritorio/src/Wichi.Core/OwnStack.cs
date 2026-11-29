using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Wichi.Core;

public sealed record OwnState(
    bool MotorFound, string? MotorDir, bool NodeOk, string NodeText,
    bool ServerUp, bool ModelLoaded, bool ModelLoading,
    bool ColibriFound, string? ColibriDir, bool PythonOk, bool ColibriUp,
    bool ModelDownloading, long ModelBytes, bool ModelComplete, string DownloadLog);

/// <summary>Progreso de instalar el motor de Colibri: una fase corta («Buscando tu GPU…») y, al descargar, 0–1.</summary>
public sealed record InstalarColibriProgreso(string Fase, double? Fraccion);

/// <summary>
/// Motor propio SIN Docker (Windows/Linux/macOS con Node): lanza Wichinion (node src/server.js) como proceso hijo y,
/// si se quiere un modelo local, Colibri (python coli serve) y su descarga. Todo escucha solo en 127.0.0.1.
/// Las claves (contraseña de Wichinion y clave de Colibri) viven en archivos de la carpeta «datos» y nunca se muestran ni se guardan en servidores.json.
/// No toca el contenedor opencode ni los puertos 4096/4097.
/// </summary>
public sealed class OwnStack
{
    public const int ColibriPort = 8000;
    /// <summary>Puerto del motor propio (4099). Solo para pruebas se puede cambiar con WICHI_OWN_PORT, para no pisar un Wichinion que ya corra.</summary>
    public static int ServerPort => int.TryParse(Environment.GetEnvironmentVariable("WICHI_OWN_PORT"), out var p) && p is > 1024 and < 65535 ? p : 4099;
    public const long ExpectedModelBytes = 19_400_000_000;   // qwen3-coder-30b (~19,4 GB)
    public const string ModelId = "qwen3-coder-30b";

    private readonly LocalStack _stack;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private string? _python;

    public OwnStack(LocalStack stack) { _stack = stack; }

    /// <summary>Si devuelve una carpeta (la bóveda a la que el usuario dio acceso), esa pasa a ser la carpeta de trabajo del agente en lugar de la habitual.</summary>
    public Func<string?>? WorkDirOverride { get; set; }

    /// <summary>Carpeta donde la propia app instaló el motor de Colibri (InstallColibriEngineAsync), si lo hizo. Tiene prioridad sobre las carpetas adivinadas.</summary>
    public Func<string?>? ColibriDirOverride { get; set; }

    /// <summary>Cupos simultáneos («kv-slots») que pide Colibri al arrancar (Ajustes → Colibrí → Equipo). 1 = por defecto.</summary>
    public Func<int>? ColibriEquipoCuposOverride { get; set; }

    /// <summary>1 a 5: cuántas respuestas puede generar Colibri a la vez. Más de 1 pide más memoria por cupo, así que solo
    /// rinde bien con un modelo más pequeño que el que se usa con 1 (serie, el valor de siempre).</summary>
    public int ColibriEquipoCupos => Math.Clamp(ColibriEquipoCuposOverride?.Invoke() ?? 1, 1, 5);

    /// <summary>La cuenta de Wichi: su nombre es el usuario (MOTOR_USER) y su contraseña la de Wichinion. Sin cuenta, se usa el archivo de siempre.</summary>
    public Func<AccountInfo?>? AccountProvider { get; set; }
    private AccountInfo? Acc => AccountProvider?.Invoke();
    private string UserName => Acc?.Name is { Length: > 0 } n ? n : "opencode";

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string? First(params string?[] cands) =>
        cands.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && Directory.Exists(c));

    /// <summary>Carpeta de Wichinion (la que tiene src/server.js).</summary>
    public string? MotorDir
    {
        get
        {
            var c = First(Environment.GetEnvironmentVariable("WICHI_MOTOR_DIR"), @"D:\Wichi\motor", @"C:\Wichi\motor", Path.Combine(Home, "Wichi", "motor"));
            return c != null && File.Exists(Path.Combine(c, "src", "server.js")) ? c : null;
        }
    }

    /// <summary>Carpeta de Colibri (con motor\coli, modelos\ y datos\).</summary>
    public string? ColibriDir
    {
        get
        {
            bool Valida(string? d) => !string.IsNullOrWhiteSpace(d) && Directory.Exists(d) && File.Exists(Path.Combine(d, "motor", "coli"));
            var propia = ColibriDirOverride?.Invoke();
            if (Valida(propia)) return propia;
            var env = Environment.GetEnvironmentVariable("WICHI_COLIBRI_DIR");
            // Paquete local (Wichi.cmd fija WICHI_START_MODE): sin WICHI_COLIBRI_DIR ni una instalación propia no se adivinan carpetas; se usa NVIDIA (con la pasarela).
            if (string.IsNullOrWhiteSpace(env) && Environment.GetEnvironmentVariable("WICHI_START_MODE") == "propio") return null;
            var c = First(env, @"D:\Wichi\Colibri", @"C:\Wichi\Colibri", Path.Combine(Home, "Wichi", "Colibri"));
            return Valida(c) ? c : null;
        }
    }

    /// <summary>Carpeta por defecto donde instalar el motor de Colibri si el usuario pide "instalar" desde la app (no pisa una instalación que ya tenga).</summary>
    public static string CarpetaInstalacionPorDefecto => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wichi", "Colibri");

    /// <summary>Carpeta de datos (claves, registros, datos de Wichinion): la de Colibri si existe; si no, la de la app.</summary>
    public string DataDir
    {
        get
        {
            var over = Environment.GetEnvironmentVariable("WICHI_OWN_DATA");   // solo pruebas: datos aparte, sin tocar los de un Wichinion que ya corra
            var d = !string.IsNullOrWhiteSpace(over) ? over : ColibriDir != null ? Path.Combine(ColibriDir, "datos") : Path.Combine(AppPaths.Root, "propio");
            Directory.CreateDirectory(d);
            return d;
        }
    }

    public string ModelsDir => Path.Combine(ColibriDir ?? Path.Combine(AppPaths.Root, "propio"), "modelos");
    public string ModelDir => Path.Combine(ModelsDir, ModelId);
    private string WorkDir => WorkDirOverride?.Invoke() is { Length: > 0 } w && Directory.Exists(w) ? w : ColibriDir != null ? Path.Combine(ColibriDir, "trabajo") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Wichi-trabajo");
    // Con cuenta, la contraseña va a un archivo propio de la app (no se pisa el clave-wichinion.txt de quien ya use Wichinion por su cuenta).
    private string PasswordFile => Acc != null ? Path.Combine(AppPaths.Dir("propio"), "clave-wichinion-cuenta.txt") : Path.Combine(DataDir, "clave-wichinion.txt");
    private string ColibriKeyFile => Path.Combine(DataDir, "clave-colibri.txt");
    private string DownloadLogFile => Path.Combine(DataDir, "descarga.log");
    private string DownloadPidFile => Path.Combine(DataDir, "descarga.pid");

    private static string ReadOrCreate(string file)
    {
        try { if (File.Exists(file) && File.ReadAllText(file).Trim() is { Length: > 0 } v) return v; } catch { }
        var k = Passwords.Generate();
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, k);
        return k;
    }

    /// <summary>La contraseña del motor propio (para que la app se conecte). Se crea si falta; nunca se escribe en servidores.json.</summary>
    public string Password()
    {
        if (Acc is { } a) { try { File.WriteAllText(PasswordFile, a.Password); } catch { } return a.Password; }
        return ReadOrCreate(PasswordFile);
    }

    public Server AsServer() => new("Wichinion (este PC)", $"http://127.0.0.1:{ServerPort}", Password(), "local", UserName);

    // ───────── Estado ─────────
    private static async Task<(int code, string output)> RunAsync(string file, IEnumerable<string> args, int timeoutMs = 8000)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(timeoutMs);
            try { await p.WaitForExitAsync(cts.Token); } catch (OperationCanceledException) { try { p.Kill(true); } catch { } return (-2, ""); }
            return (p.ExitCode, (await o) + (await e));
        }
        catch { return (-1, ""); }
    }

    public async Task<string?> FindPythonAsync()
    {
        if (_python != null) return _python;
        foreach (var c in new[] { "python", "python3", "py" })
        {
            var r = await RunAsync(c, new[] { "--version" });
            if (r.code == 0 && r.output.Contains("Python 3")) return _python = c;
        }
        return null;
    }

    private async Task<bool> OkAsync(string url, string? basicPassword = null)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (basicPassword != null) req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(UserName + ":" + basicPassword)));
            using var r = await _http.SendAsync(req);
            return r.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    private async Task<int?> StatusAsync(string url, string password)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(UserName + ":" + password)));
            using var r = await _http.SendAsync(req);
            return (int)r.StatusCode;
        }
        catch { return null; }
    }

    private static long DirSize(string dir)
    {
        try { return Directory.Exists(dir) ? new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0; }
        catch { return 0; }
    }

    /// <summary>true si hay un «coli setup» corriendo (el nuestro o uno lanzado a mano): así nunca se empieza una segunda descarga encima.</summary>
    public async Task<bool> DownloadRunningAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            var r = await RunAsync("sh", new[] { "-c", "pgrep -f 'coli.* setup' >/dev/null && echo si || echo no" });
            return r.output.Trim() == "si";
        }
        var script = "$p = Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'coli' -and $_.CommandLine -match '\\bsetup\\b' -and $_.Name -match 'python|py|colibri' }; if ($p) { 'si' } else { 'no' }";
        return (await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", script }, 15_000)).output.Trim() == "si";
    }

    public async Task<OwnState> CheckAsync()
    {
        await _stack.EnsureToolsAsync();
        var motor = MotorDir; var col = ColibriDir;
        var pw = motor != null ? Password() : "";
        var serverT = OkAsync($"http://127.0.0.1:{ServerPort}/health");
        var colT = OkAsync($"http://127.0.0.1:{ColibriPort}/health");
        var colT2 = OkAsync($"http://127.0.0.1:{ColibriPort}/v1/models");
        var pyT = FindPythonAsync();
        var downT = col != null ? DownloadRunningAsync() : Task.FromResult(false);
        bool server = await serverT, colUp = await colT || await colT2;
        bool loaded = false, loading = false;
        if (server)
        {
            var st = await StatusAsync($"http://127.0.0.1:{ServerPort}/api/model/default", pw);
            loaded = st is >= 200 and < 300; loading = st == 503;
        }
        long bytes = col != null ? DirSize(ModelDir) : 0;
        bool down = await downT;
        string log = "";
        try { if (File.Exists(DownloadLogFile)) log = string.Join("\n", File.ReadLines(DownloadLogFile).TakeLast(12)); } catch { }
        return new OwnState(motor != null, motor, _stack.NodeExe != null, _stack.NodeExe != null ? "Node.js " + _stack.NodeWhere : "No encuentro Node.js",
            server, loaded, loading, col != null, col, await pyT != null, colUp, down, bytes, bytes >= ExpectedModelBytes * 0.95 && !down, log);
    }

    // ───────── Acciones ─────────
    private static ProcessStartInfo Cmd(string commandLine, string workDir)
    {
        var psi = new ProcessStartInfo(OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = workDir };
        if (OperatingSystem.IsWindows()) psi.Arguments = "/c \"" + commandLine + "\"";
        else { psi.ArgumentList.Add("-c"); psi.ArgumentList.Add(commandLine); }
        return psi;
    }

    /// <summary>Arranca Wichinion como proceso hijo (sin Docker). Si Colibri responde, lo usa como modelo; si no, queda listo para otro modelo.</summary>
    public async Task<string?> StartServerAsync()
    {
        var motor = MotorDir; if (motor == null) return "No encuentro la carpeta de Wichinion (con src\\server.js). Indica su ruta con la variable WICHI_MOTOR_DIR.";
        await _stack.EnsureToolsAsync();
        var node = _stack.NodeExe; if (node == null) return "Wichinion necesita Node.js y no lo encuentro.";
        if (await OkAsync($"http://127.0.0.1:{ServerPort}/health")) return null;
        try
        {
            var data = Path.Combine(DataDir, "wichinion"); Directory.CreateDirectory(data); Directory.CreateDirectory(WorkDir);
            _ = Password();
            var log = Path.Combine(DataDir, "wichinion.log");
            var psi = Cmd($"\"{node}\" \"{Path.Combine(motor, "src", "server.js")}\" > \"{log}\" 2>&1", motor);
            psi.Environment["MOTOR_PASSWORD_FILE"] = PasswordFile;     // con esto escucha solo en 127.0.0.1
            psi.Environment["MOTOR_USER"] = UserName;
            psi.Environment["MOTOR_PORT"] = ServerPort.ToString();
            psi.Environment["MOTOR_DATA"] = data;
            psi.Environment["MOTOR_WORKDIR"] = WorkDir;
            // Piezas que vienen en el paquete (carpeta «stack»): la pasarela NIM y el puente de Chrome se encienden solas, ocultas.
            if (_stack.GatewayDir != null && ColibriDir == null && !await OkAsync("http://127.0.0.1:8780/health")) _ = await _stack.StartGatewayAsync();
            if (_stack.BridgeDir != null) { _ = await _stack.StartBridgeAsync(); }
            if (_stack.BridgeToken() is { } bt) { psi.Environment["MOTOR_NAVEGADOR_URL"] = $"http://127.0.0.1:{LocalStack.BridgePort}/mcp"; psi.Environment["MOTOR_NAVEGADOR_TOKEN"] = bt; }
            // Sin modelo local: si la pasarela NIM (puerto 8780) no está encendida, Wichinion habla directo con NVIDIA
            if (ColibriDir == null && !await OkAsync("http://127.0.0.1:8780/health")) psi.Environment["MOTOR_NIM_BASE"] = "https://integrate.api.nvidia.com/v1";
            if (ColibriDir != null)
            {
                psi.Environment["MOTOR_BACKEND"] = "colibri";
                psi.Environment["MOTOR_NIM_BASE"] = $"http://127.0.0.1:{ColibriPort}/v1";
                psi.Environment["MOTOR_BACKEND_KEY"] = ReadOrCreate(ColibriKeyFile);
                psi.Environment["MOTOR_CONTEXT_TOKENS"] = "8192";
            }
            // Escritorio virtual (carpeta «pantalla»): si ya generaste su token (pantalla.ps1), Wichinion lo declara solo
            if (LocalStack.PantallaToken() is { } tk) { psi.Environment["MOTOR_PANTALLA_URL"] = $"http://127.0.0.1:{LocalStack.PantallaPort}/mcp"; psi.Environment["MOTOR_PANTALLA_TOKEN"] = tk; }
            Process.Start(psi);
        }
        catch (Exception e) { return "No pude arrancar Wichinion: " + e.Message; }
        for (int i = 0; i < 15; i++) { await Task.Delay(1000); if (await OkAsync($"http://127.0.0.1:{ServerPort}/health")) return null; }
        return $"Wichinion no respondió en 15 s (mira {Path.Combine(DataDir, "wichinion.log")}).";
    }

    /// <summary>Apaga lo que escucha en el puerto, pero solo si el proceso es de los nuestros (node / python / colibri).</summary>
    private async Task<string?> StopPortAsync(int port, string namePattern)
    {
        if (OperatingSystem.IsWindows())
        {
            var s = $"Get-NetTCPConnection -State Listen -LocalPort {port} -ErrorAction SilentlyContinue | ForEach-Object {{ $p = Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue; if ($p -and $p.ProcessName -match '{namePattern}') {{ Stop-Process -Id $p.Id -Force }} }}";
            await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", s }, 15_000);
        }
        else await RunAsync("sh", new[] { "-c", $"for p in $(lsof -ti tcp:{port} -sTCP:LISTEN 2>/dev/null); do case \"$(ps -p $p -o comm= 2>/dev/null)\" in *{namePattern.Replace("|", "*|*")}*) kill $p;; esac; done" }, 10_000);
        await Task.Delay(800);
        return await OkAsync($"http://127.0.0.1:{port}/health") || await OkAsync($"http://127.0.0.1:{port}/v1/models") ? "Sigue activo: ciérralo desde su propia ventana." : null;
    }

    public Task<string?> StopServerAsync() => StopPortAsync(ServerPort, "^node$");
    public Task<string?> StopColibriAsync() => StopPortAsync(ColibriPort, "python|colibri|^py$");

    // ───────── Instalar Colibri sola, sin que la persona toque una terminal ─────────
    /// <summary>Repo público de Colibri en GitHub (el motor de inferencia local, de código abierto, sin clave ni cuotas).</summary>
    public const string ColibriRepo = "JustVugg/colibri";

    /// <summary>Qué tarjeta gráfica tiene este equipo, para decidir qué motor de Colibri instalar y qué decirle a la persona.
    /// Nvidia usa el motor con CUDA (el más rápido); AmdOIntel usa el motor normal, que igual puede acelerar por Vulkan
    /// (confirmado en este mismo equipo: una Intel UHD Graphics, sin CUDA, ya se detecta y se usa por Vulkan).</summary>
    public enum TipoGpu { Ninguna, Nvidia, AmdOIntel }

    /// <summary>Detecta la tarjeta gráfica con WMI (Win32_VideoController): no hace falta nvidia-smi instalado ni nada aparte,
    /// y funciona igual para NVIDIA, AMD e Intel. Si no se puede consultar (equipo raro, u otro sistema operativo), «Ninguna»:
    /// Colibri sigue funcionando por procesador.</summary>
    public static async Task<TipoGpu> DetectarGpuAsync()
    {
        if (!OperatingSystem.IsWindows()) return TipoGpu.Ninguna;
        var r = await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command",
            "(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name) -join ';'" }, 8000);
        if (r.code != 0) return TipoGpu.Ninguna;
        if (r.output.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)) return TipoGpu.Nvidia;
        if (r.output.Contains("AMD", StringComparison.OrdinalIgnoreCase) || r.output.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || r.output.Contains("Intel", StringComparison.OrdinalIgnoreCase)) return TipoGpu.AmdOIntel;
        return TipoGpu.Ninguna;
    }

    /// <summary>¿Hay una tarjeta NVIDIA en este equipo? Se mantiene para quien ya la use; prefiere DetectarGpuAsync(), que también reconoce AMD e Intel.</summary>
    public static async Task<bool> HasNvidiaGpuAsync() => await DetectarGpuAsync() == TipoGpu.Nvidia;

    /// <summary>¿Hay un Python 3 en este equipo? (lo que necesitan StartColibriAsync y StartDownloadAsync).</summary>
    public async Task<bool> HasPythonAsync() => await FindPythonAsync() != null;

    /// <summary>Instala Python para el usuario actual con winget (igual que hace el propio instalador de Colibri, START-HERE.bat),
    /// sin pedir permisos de administrador. No pregunta nada por sí sola: quien la llama debe haber confirmado antes con la persona.</summary>
    public async Task<string?> InstallPythonAsync()
    {
        if (!OperatingSystem.IsWindows()) return "La instalación automática de Python solo está hecha para Windows. Instálalo desde python.org (3.10 o más nuevo) y vuelve a intentarlo.";
        var winget = await RunAsync("winget", new[] { "--version" }, 5000);
        if (winget.code != 0) return "No encuentro «winget» (el instalador de aplicaciones de Windows) en este equipo. Instala Python 3.10 o más nuevo desde python.org y vuelve a intentarlo.";
        var r = await RunAsync("winget", new[] { "install", "-e", "--id", "Python.Python.3.12", "--scope", "user", "--accept-source-agreements", "--accept-package-agreements" }, 180_000);
        _python = null; // para que la próxima vez FindPythonAsync lo busque de nuevo, en vez de recordar que no estaba
        if (r.code != 0 && await FindPythonAsync() == null) return "No pude instalar Python automáticamente. Instálalo desde python.org (3.10 o más nuevo) y vuelve a intentarlo.";
        return null;
    }

    /// <summary>
    /// Descarga e instala el MOTOR de Colibri (los programas que hacen la inferencia; todavía no el modelo, eso lo hace
    /// StartDownloadAsync) desde las Releases públicas de GitHub del proyecto, sin que la persona toque una terminal.
    /// Elige la versión con CUDA si detecta una tarjeta NVIDIA (la más rápida en NVIDIA); con AMD o Intel instala la versión
    /// normal, que igual puede acelerar por Vulkan (el motor lo decide solo, con «--backend auto», al arrancar). Comprueba
    /// el SHA-256 que el propio proyecto publica junto a cada versión, para no instalar un archivo dañado o alterado.
    /// </summary>
    public async Task<string?> InstallEngineAsync(string destDir, IProgress<InstalarColibriProgreso>? progress = null, CancellationToken ct = default)
    {
        try
        {
            progress?.Report(new("Buscando la última versión de Colibri…", null));
            using var h = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("Wichi-instalador");
            h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            var rel = JsonNode.Parse(await h.GetStringAsync($"https://api.github.com/repos/{ColibriRepo}/releases/latest", ct).ConfigureAwait(false)) as JsonObject
                ?? throw new InvalidOperationException("GitHub no devolvió la versión de Colibri.");
            var assets = (rel["assets"] as JsonArray) ?? new JsonArray();
            progress?.Report(new("Buscando una tarjeta gráfica en tu equipo…", null));
            var gpu = await DetectarGpuAsync();
            var tag = rel["tag_name"]?.ToString() ?? "";   // tal cual la publica GitHub ("v2.2.0"): el nombre del archivo SÍ lleva la "v"
            string NombreDe(bool cuda) => $"colibri-{tag}-windows-x86_64{(cuda ? "-cuda" : "")}.zip";
            var elegido = (gpu == TipoGpu.Nvidia ? assets.FirstOrDefault(a => a?["name"]?.ToString() == NombreDe(true)) : null)
                ?? assets.FirstOrDefault(a => a?["name"]?.ToString() == NombreDe(false));
            if (elegido == null) return "No encontré el archivo de Colibri para Windows en la última versión publicada (" + tag + ").";
            var nombreElegido = elegido!["name"]!.ToString();
            var url = elegido["browser_download_url"]!.ToString();

            string? hashEsperado = null;
            try
            {
                var sums = assets.FirstOrDefault(a => a?["name"]?.ToString() == "SHA256SUMS.txt");
                if (sums != null)
                {
                    var texto = await h.GetStringAsync(sums["browser_download_url"]!.ToString(), ct).ConfigureAwait(false);
                    foreach (var linea in texto.Split('\n'))
                    {
                        var partes = linea.Trim().Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                        if (partes.Length == 2 && partes[1].TrimStart('*').Equals(nombreElegido, StringComparison.OrdinalIgnoreCase)) { hashEsperado = partes[0].Trim(); break; }
                    }
                }
            }
            catch { /* si no se puede comprobar el hash, se sigue: GitHub ya sirve por HTTPS */ }

            Directory.CreateDirectory(destDir);
            var zip = Path.Combine(Path.GetTempPath(), "wichi-colibri-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                var paraQue = gpu switch { TipoGpu.Nvidia => "con tu tarjeta NVIDIA (CUDA)", TipoGpu.AmdOIntel => "intentará usar tu tarjeta gráfica (Vulkan)", _ => "para tu procesador" };
                progress?.Report(new($"Descargando el motor de Colibri ({paraQue})…", 0));
                using (var res = await h.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    res.EnsureSuccessStatusCode();
                    var total = res.Content.Headers.ContentLength ?? 0;
                    await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    await using var dst = File.Create(zip);
                    var buf = new byte[81920]; long got = 0; int n;
                    while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                        got += n; if (total > 0) progress?.Report(new("Descargando…", got / (double)total));
                    }
                }
                if (hashEsperado != null)
                {
                    progress?.Report(new("Comprobando que el archivo llegó bien…", null));
                    var real = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(zip, ct))).ToLowerInvariant();
                    if (!real.Equals(hashEsperado, StringComparison.OrdinalIgnoreCase)) return "El archivo descargado no coincide con el que publicó Colibri (verificación de integridad fallida): puede estar dañado. Inténtalo de nuevo.";
                }
                progress?.Report(new("Instalando…", null));
                var motorDir = Path.Combine(destDir, "motor");
                if (Directory.Exists(motorDir)) Directory.Delete(motorDir, true);
                Directory.CreateDirectory(motorDir);
                ZipFile.ExtractToDirectory(zip, motorDir);
                if (!File.Exists(Path.Combine(motorDir, "coli"))) return "Se descargó el archivo pero no encontré «coli» dentro: puede que el paquete haya cambiado de forma.";
            }
            finally { try { File.Delete(zip); } catch { } }
            progress?.Report(new("Listo", 1));
            return null;
        }
        catch (OperationCanceledException) { return "Se canceló la instalación."; }
        catch (Exception e) { return "No pude instalar el motor de Colibri: " + e.Message; }
    }

    /// <summary>Arranca Colibri (python coli serve) con el modelo descargado, solo en 127.0.0.1. Cargar el modelo tarda minutos.</summary>
    public async Task<string?> StartColibriAsync()
    {
        var col = ColibriDir; if (col == null) return "No encuentro la carpeta de Colibri (con motor\\coli). Indica su ruta con la variable WICHI_COLIBRI_DIR.";
        var py = await FindPythonAsync(); if (py == null) return "Colibri necesita Python 3 y no lo encuentro.";
        if (!Directory.Exists(ModelDir)) return "Aún no hay modelo: descárgalo primero.";
        if (await OkAsync($"http://127.0.0.1:{ColibriPort}/health") || await OkAsync($"http://127.0.0.1:{ColibriPort}/v1/models")) return null;
        try
        {
            var key = ReadOrCreate(ColibriKeyFile);
            var log = Path.Combine(DataDir, "colibri.log");
            // Sin "--gpu": Colibri detecta solo si hay una GPU compatible y la usa (documentado como su comportamiento por
            // defecto); forzar "--gpu none" lo dejaba siempre en CPU, incluso en un equipo con una tarjeta capaz.
            // "--kv-slots": cupos de generación simultánea (de serie, 1: una respuesta a la vez, así que el Modo Equipo
            // trabaja en fila). Solo se manda si Ajustes → Colibrí → Equipo pide más de 1; ahí cada cupo pide su propia
            // memoria, así que solo rinde bien con un modelo más pequeño que el que se usa en serie.
            var cupos = ColibriEquipoCupos > 1 ? $" --kv-slots {ColibriEquipoCupos}" : "";
            Process.Start(Cmd($"{py} coli serve --model \"{ModelDir}\" --ctx 8192 --host 127.0.0.1 --port {ColibriPort} --api-key {key}{cupos} > \"{log}\" 2>&1", Path.Combine(col, "motor")));
        }
        catch (Exception e) { return "No pude arrancar Colibri: " + e.Message; }
        for (int i = 0; i < 20; i++) { await Task.Delay(1000); if (await OkAsync($"http://127.0.0.1:{ColibriPort}/health") || await OkAsync($"http://127.0.0.1:{ColibriPort}/v1/models")) return null; }
        return "Colibri está arrancando: cargar el modelo tarda varios minutos. Mira el estado en un rato.";
    }

    /// <summary>Descarga el modelo en segundo plano (reanudable). Devuelve un texto de error o null si arrancó.</summary>
    public async Task<string?> StartDownloadAsync()
    {
        var col = ColibriDir; if (col == null) return "No encuentro la carpeta de Colibri (con motor\\coli).";
        var py = await FindPythonAsync(); if (py == null) return "La descarga necesita Python 3 y no lo encuentro.";
        if (await DownloadRunningAsync()) return "Ya hay una descarga en curso.";
        try
        {
            Directory.CreateDirectory(ModelsDir);
            // Sin "--backend": por defecto es "auto" (CUDA, luego Vulkan, luego CPU); forzar "cpu" aquí era la causa real de que
            // Colibri quedara en CPU siempre (se veía en setup.log: "Engine: qwen36 with CPU (CPU only, as requested)").
            var psi = Cmd($"{py} coli setup --yes --model {ModelId} --dir \"{ModelsDir}\" --no-start --no-browser > \"{DownloadLogFile}\" 2>&1", Path.Combine(col, "motor"));
            var p = Process.Start(psi);
            if (p != null) File.WriteAllText(DownloadPidFile, p.Id.ToString());
        }
        catch (Exception e) { return "No pude iniciar la descarga: " + e.Message; }
        return null;
    }

    /// <summary>Detiene la descarga (se puede reanudar).</summary>
    public async Task<string?> CancelDownloadAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            var s = "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'coli' -and $_.CommandLine -match '\\bsetup\\b' -and $_.Name -match 'python|py|colibri|cmd' } | ForEach-Object { & taskkill /PID $_.ProcessId /T /F | Out-Null }";
            await RunAsync("powershell.exe", new[] { "-NoProfile", "-NonInteractive", "-Command", s }, 20_000);
        }
        else await RunAsync("sh", new[] { "-c", "pkill -f 'coli.* setup'" }, 10_000);
        await Task.Delay(800);
        return await DownloadRunningAsync() ? "No pude detenerla: ciérrala desde su propia ventana." : null;
    }
}
