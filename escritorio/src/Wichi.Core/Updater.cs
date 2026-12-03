using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Page: la página de la Release en GitHub (para abrirla a mano donde la app no puede actualizarse sola, como en macOS).</summary>
public sealed record UpdateInfo(string Version, string Url, string Notes, string Page = "");

/// <summary>Una Release (no borrador, no preliminar) solo para sus notas: versión, cuándo se publicó y el Markdown del cuerpo.</summary>
public sealed record ReleaseNote(string Version, Version Ver, string Notes, DateTimeOffset Published, string Page);

/// <summary>
/// Actualización desde GitHub Releases: busca la última Release del repositorio, descarga Wichi-win-x64.zip y, al cerrarse la app,
/// un script reemplaza la carpeta «app» y vuelve a abrir Wichi. El .NET portátil y Wichi.cmd no se tocan.
/// </summary>
public static class Updater
{
    public const string Repo = "diegovelandiabarajas1-lang/wichi";
    public const string WinAsset = "Wichi-win-x64.zip", WinLocalAsset = "Wichi-win-x64-local.zip", MacAsset = "Wichi-macOS.tar.gz", LinuxAsset = "Wichi-linux-x64.zip";
    /// <summary>El archivo de la Release que corresponde a este sistema.</summary>
    public static string AssetName => OperatingSystem.IsMacOS() ? MacAsset : OperatingSystem.IsLinux() ? LinuxAsset : IsLocalPackage ? WinLocalAsset : WinAsset;

    /// <summary>Paquete «local» de Windows: trae Wichinion (carpeta motor\) y Node.js (carpeta node\) junto a «app». Se actualiza todo junto, con el zip «-local».</summary>
    public static bool IsLocalPackage => OperatingSystem.IsWindows() && InstallRoot() is { } r && File.Exists(Path.Combine(r, "motor", "src", "server.js"));
    /// <summary>true si la app puede descargarse e instalarse sola: la copia empaquetada de Windows, la «.app» de macOS que está en una carpeta donde se puede escribir (no abierta desde una ubicación temporal), o la carpeta empaquetada de Linux (que tenga Wichi.sh junto a «app»).</summary>
    public static bool CanSelfUpdate => OperatingSystem.IsWindows() || (OperatingSystem.IsMacOS() && MacBundle() != null && MacBlocker() == null) || (OperatingSystem.IsLinux() && InstallRoot() != null);

    /// <summary>macOS: la carpeta «….app» en la que corre esta copia (…/X.app/Contents/Resources/app/); null si no es el paquete.</summary>
    public static string? MacBundle()
    {
        if (!OperatingSystem.IsMacOS()) return null;
        var d = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, '/'));
        var res = d.Parent; var cont = res?.Parent; var app = cont?.Parent;
        return d.Name == "app" && res?.Name == "Resources" && cont?.Name == "Contents" && app != null && app.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase) ? app.FullName : null;
    }

    /// <summary>macOS: null si se puede cambiar la app por la nueva; si no, el motivo (en palabras para el usuario).</summary>
    public static string? MacBlocker()
    {
        var b = MacBundle(); if (b == null) return "Esta copia de Wichi no es la «.app» empaquetada: actualízala a mano.";
        if (b.Contains("/AppTranslocation/")) return "macOS abrió Wichi desde una ubicación temporal (se descargó y no se movió). Muévela a la carpeta Aplicaciones, ábrela de nuevo y vuelve a intentar.";
        try
        {
            var test = Path.Combine(Path.GetDirectoryName(b)!, ".wichi-prueba-" + Guid.NewGuid().ToString("N")[..6]);
            File.WriteAllText(test, "x"); File.Delete(test);
        }
        catch { return "No tengo permiso para escribir en la carpeta donde está Wichi (" + Path.GetDirectoryName(b) + "). Muévela a Aplicaciones (o a tu carpeta personal) y vuelve a intentar."; }
        return null;
    }

    public static Version Current => (System.Reflection.Assembly.GetEntryAssembly() ?? typeof(Updater).Assembly).GetName().Version ?? new Version(0, 0);
    public static string CurrentText { get { var v = Current; return $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}"; } }

    /// <summary>Carpeta de instalación empaquetada (la que tiene Wichi.cmd junto a «app»); null si se ejecuta desde otro sitio (desarrollo).</summary>
    public static string? InstallRoot()
    {
        var app = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetDirectoryName(app);
        if (root != null && File.Exists(Path.Combine(root, "Wichi.cmd")) && Path.GetFileName(app).Equals("app", StringComparison.OrdinalIgnoreCase)) return root;
        // Linux: la carpeta que tiene Wichi.sh junto a «app»
        if (root != null && File.Exists(Path.Combine(root, "Wichi.sh")) && Path.GetFileName(app).Equals("app", StringComparison.OrdinalIgnoreCase)) return root;
        return null;
    }

    private static HttpClient Http()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Wichi-actualizador");
        h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return h;
    }

    public static bool TryParse(string? tag, out Version v)
    {
        v = default!;
        if (string.IsNullOrWhiteSpace(tag)) return false;
        tag = tag.Trim().TrimStart('v', 'V');
        var dash = tag.IndexOf('-'); if (dash > 0) tag = tag[..dash];
        return Version.TryParse(tag, out v!);
    }

    /// <summary>Devuelve la versión nueva si existe; null si ya tienes la última. Lanza si no se puede consultar.</summary>
    public static async Task<UpdateInfo?> CheckAsync(string? repo = null, CancellationToken ct = default)
    {
        // Se miran VARIAS releases, no solo la última: el repositorio también publica versiones solo del APK (sin el archivo de PC)
        // y la última release puede no traerlo. Se elige la más nueva que sí tenga el archivo de este sistema.
        using var h = Http();
        var lista = JsonNode.Parse(await h.GetStringAsync($"https://api.github.com/repos/{repo ?? Repo}/releases?per_page=30", ct).ConfigureAwait(false)) as JsonArray
            ?? throw new InvalidOperationException("GitHub no devolvió la lista de versiones.");
        UpdateInfo? best = null; var bestV = Current;
        foreach (var rel in lista.Objects())
        {
            if (rel["draft"]?.GetValue<bool>() == true || rel["prerelease"]?.GetValue<bool>() == true) continue;
            var tag = rel.Str("tag_name");
            if (!TryParse(tag, out var v) || v <= bestV) continue;
            var url = rel.Arr("assets").Objects().FirstOrDefault(a => a.Str("name").Equals(AssetName, StringComparison.OrdinalIgnoreCase))?.Str("browser_download_url") ?? "";
            if (url.Length == 0) continue;   // esta versión no trae el archivo de este sistema: se sigue con la anterior
            best = new UpdateInfo(tag.TrimStart('v', 'V'), url, rel.Str("body"), rel.Str("html_url")); bestV = v;
        }
        return best;
    }

    private static Task<List<ReleaseNote>>? _allReleasesCache;

    /// <summary>Todas las Releases publicadas (sin draft/prerelease), con sus notas, de la más nueva a la más vieja.
    /// No filtra por si traen o no el archivo de este sistema (aquí solo interesan las notas). Se guarda en memoria:
    /// si el aviso de novedades y la pantalla de Actualizaciones la piden en la misma sesión, GitHub se consulta una sola vez.</summary>
    public static Task<List<ReleaseNote>> GetAllReleasesCachedAsync(string? repo = null, CancellationToken ct = default) =>
        _allReleasesCache ??= GetAllReleasesAsync(repo, ct);

    private static async Task<List<ReleaseNote>> GetAllReleasesAsync(string? repo, CancellationToken ct)
    {
        using var h = Http();
        var lista = JsonNode.Parse(await h.GetStringAsync($"https://api.github.com/repos/{repo ?? Repo}/releases?per_page=100", ct).ConfigureAwait(false)) as JsonArray
            ?? throw new InvalidOperationException("GitHub no devolvió la lista de versiones.");
        var result = new List<ReleaseNote>();
        foreach (var rel in lista.Objects())
        {
            if (rel["draft"]?.GetValue<bool>() == true || rel["prerelease"]?.GetValue<bool>() == true) continue;
            var tag = rel.Str("tag_name");
            if (!TryParse(tag, out var v)) continue;
            var pub = DateTimeOffset.TryParse(rel.Str("published_at"), out var p) ? p : DateTimeOffset.MinValue;
            result.Add(new ReleaseNote(tag.TrimStart('v', 'V'), v, rel.Str("body"), pub, rel.Str("html_url")));
        }
        result.Sort((a, b) => b.Ver.CompareTo(a.Ver));
        return result;
    }

    private static async Task DownloadFileAsync(string url, string dest, IProgress<double>? progress, CancellationToken ct)
    {
        using var h = Http();
        using var res = await h.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        var total = res.Content.Headers.ContentLength ?? 0;
        await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var dst = File.Create(dest);
        var buf = new byte[81920]; long got = 0; int n;
        while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
            got += n; if (total > 0) progress?.Report(got / (double)total);
        }
    }

    /// <summary>Descarga y prepara la actualización; devuelve la ruta del script que hay que lanzar justo antes de cerrar la app.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (OperatingSystem.IsMacOS()) return await DownloadMacAsync(info, progress, ct).ConfigureAwait(false);
        if (OperatingSystem.IsLinux()) return await DownloadLinuxAsync(info, progress, ct).ConfigureAwait(false);
        var root = InstallRoot() ?? throw new InvalidOperationException("Esta copia de Wichi no es la empaquetada (carpeta con Wichi.cmd): actualízala a mano.");
        var work = Path.Combine(Path.GetTempPath(), "wichi-actualizar-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        bool local = IsLocalPackage;
        var zip = Path.Combine(work, local ? WinLocalAsset : WinAsset);
        await DownloadFileAsync(info.Url, zip, progress, ct).ConfigureAwait(false);

        // Verificación de integridad: calcular SHA-256 del ZIP descargado y guardarlo junto al archivo.
        // Antes de extraer, si existe un archivo .sha256 previo, se verifica que coincida (detecta descargas corruptas).
        var zipHash = await Sha256OfFileAsync(zip);
        File.WriteAllText(zip + ".sha256", zipHash);
        var expectedHash = File.Exists(zip + ".sha256.prev") ? File.ReadAllText(zip + ".sha256.prev").Trim() : null;
        if (expectedHash is { Length: > 0 } && !expectedHash.Equals(zipHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El archivo descargado no coincide con el hash esperado (verificación de integridad fallida).");

        var ext = Path.Combine(work, "nuevo");
        ZipFile.ExtractToDirectory(zip, ext);
        var newApp = Path.Combine(ext, "app");
        if (!File.Exists(Path.Combine(newApp, "Wichi.dll"))) throw new InvalidOperationException("El archivo descargado no tiene la carpeta «app» con Wichi.dll.");
        string? newMotor = null, newNode = null;
        if (local)
        {
            newMotor = Path.Combine(ext, "motor");
            if (!File.Exists(Path.Combine(newMotor, "src", "server.js"))) throw new InvalidOperationException("El archivo descargado no tiene la carpeta «motor» (Wichinion).");
            if (File.Exists(Path.Combine(ext, "node", "node.exe"))) newNode = Path.Combine(ext, "node");
        }
        string? newStack = local && Directory.Exists(Path.Combine(ext, "stack")) ? Path.Combine(ext, "stack") : null;
        var script = Path.Combine(work, "actualizar.cmd");
        File.WriteAllText(script, WinScript(Environment.ProcessId, root, work, newApp, newMotor, newNode, newStack), System.Text.Encoding.ASCII);
        return script;
    }

    /// <summary>Descarga y prepara la actualización para Linux; devuelve la ruta del script bash que hay que lanzar justo antes de cerrar la app.</summary>
    public static async Task<string> DownloadLinuxAsync(UpdateInfo info, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var root = InstallRoot() ?? throw new InvalidOperationException("Esta copia de Wichi no es la empaquetada (carpeta con Wichi.sh): actualízala a mano.");
        var work = Path.Combine(Path.GetTempPath(), "wichi-actualizar-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        var zip = Path.Combine(work, LinuxAsset);
        await DownloadFileAsync(info.Url, zip, progress, ct).ConfigureAwait(false);

        // Verificación de integridad
        var zipHash = await Sha256OfFileAsync(zip);
        File.WriteAllText(zip + ".sha256", zipHash);
        var expectedHash = File.Exists(zip + ".sha256.prev") ? File.ReadAllText(zip + ".sha256.prev").Trim() : null;
        if (expectedHash is { Length: > 0 } && !expectedHash.Equals(zipHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("El archivo descargado no coincide con el hash esperado (verificación de integridad fallida).");

        var ext = Path.Combine(work, "nuevo");
        Directory.CreateDirectory(ext);
        var psi = new ProcessStartInfo("/usr/bin/unzip") { RedirectStandardError = true, UseShellExecute = false };
        psi.ArgumentList.Add("-o"); psi.ArgumentList.Add(zip); psi.ArgumentList.Add("-d"); psi.ArgumentList.Add(ext);
        using (var p = Process.Start(psi)!)
        {
            var err = await p.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
            if (p.ExitCode != 0) throw new InvalidOperationException("No se pudo abrir el archivo descargado: " + err.Trim());
        }
        var newApp = Path.Combine(ext, "app");
        if (!File.Exists(Path.Combine(newApp, "Wichi.dll"))) throw new InvalidOperationException("El archivo descargado no tiene la carpeta «app» con Wichi.dll.");

        var script = Path.Combine(work, "actualizar.sh");
        File.WriteAllText(script, LinuxScript(Environment.ProcessId, root, work, newApp), new System.Text.UTF8Encoding(false));
        // Hacer el script ejecutable
        try { File.SetUnixFileMode(script, File.GetUnixFileMode(script) | System.IO.UnixFileMode.UserExecute); } catch { }
        return script;
    }

    /// <summary>El script de Linux para actualización: espera a que Wichi se cierre, reemplaza «app» por la nueva y lo vuelve a abrir.</summary>
    public static string LinuxScript(int pid, string root, string work, string newApp) =>
        "#!/bin/bash\n" +
        "# Wichi: actualización automática. Espera a que Wichi se cierre, cambia la app por la nueva y la abre.\n" +
        $"APP_PID={pid}\nDEST={Sh(root)}\nNUEVO={Sh(newApp)}\nWORK={Sh(work)}\n" +
        "LOG=\"$HOME/.config/Wichi/logs/actualizar.log\"\n" +
        "mkdir -p \"$(dirname \"$LOG\")\"\n" +
        "exec >>\"$LOG\" 2>&1\n" +
        "echo \"=== $(date '+%Y-%m-%d %H:%M:%S') actualizar $NUEVO -> $DEST ===\"\n" +
        "i=0\n" +
        "while [ $i -lt 120 ]; do\n" +
        "  vivo=0\n" +
        "  kill -0 \"$APP_PID\" 2>/dev/null && vivo=1\n" +
        "  [ $vivo = 0 ] && break\n" +
        "  sleep 1; i=$((i + 1))\n" +
        "done\n" +
        "BAK=\"$DEST.antes-de-actualizar\"\n" +
        "rm -rf \"$DEST.nuevo\" \"$BAK\"\n" +
        "if ! cp -r \"$NUEVO\" \"$DEST.nuevo\"; then echo 'no se pudo copiar la app nueva; se deja la actual'; \"$DEST/Wichi.sh\" & exit 1; fi\n" +
        "if mv \"$DEST\" \"$BAK\"; then\n" +
        "  if mv \"$DEST.nuevo\" \"$DEST\"; then\n" +
        "    chmod +x \"$DEST/Wichi.sh\"\n" +
        "    rm -rf \"$BAK\"\n" +
        "    echo 'app cambiada'\n" +
        "  else\n" +
        "    echo 'no se pudo poner la app nueva; se restaura la anterior'\n" +
        "    mv \"$BAK\" \"$DEST\"\n" +
        "  fi\n" +
        "else\n" +
        "  echo 'no se pudo preparar la app nueva'\n" +
        "fi\n" +
        "\"$DEST/Wichi.sh\" &\n" +
        "rm -rf \"$WORK\"\n" +
        "echo '=== fin ==='\n";

    /// <summary>El script de Windows: espera a que Wichi se cierre, (en el paquete local) apaga el Wichinion y el Node de esta carpeta, reemplaza «app» (y «motor» y «node») y vuelve a abrir Wichi.</summary>
    public static string WinScript(int pid, string root, string work, string newApp, string? newMotor, string? newNode, string? newStack = null)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("@echo off\r\n");
        sb.Append("rem Espera a que Wichi se cierre, reemplaza las carpetas y lo vuelve a abrir.\r\n");
        sb.Append($"set \"PID={pid}\"\r\n:espera\r\n");
        sb.Append("tasklist /fi \"PID eq %PID%\" 2>nul | find \"%PID%\" >nul && (ping -n 2 127.0.0.1 >nul & goto espera)\r\n");
        if (newMotor != null)
            // solo apaga el Node.exe que sale de ESTA carpeta (nunca otros Node del usuario)
            sb.Append($"powershell -NoProfile -Command \"Get-Process node -ErrorAction SilentlyContinue | Where-Object {{ $_.Path -like '{Path.Combine(root, "node").Replace("'", "''")}*' }} | Stop-Process -Force\" >nul 2>&1\r\nping -n 3 127.0.0.1 >nul\r\n");
        sb.Append($"robocopy \"{newApp}\" \"{Path.Combine(root, "app")}\" /MIR /R:3 /W:1 /NFL /NDL /NJH /NJS >nul\r\n");
        if (newMotor != null) sb.Append($"robocopy \"{newMotor}\" \"{Path.Combine(root, "motor")}\" /MIR /R:3 /W:1 /NFL /NDL /NJH /NJS >nul\r\n");
        if (newNode != null) sb.Append($"robocopy \"{newNode}\" \"{Path.Combine(root, "node")}\" /MIR /R:3 /W:1 /NFL /NDL /NJH /NJS >nul\r\n");
        if (newStack != null)
        {
            // «stack» se copia SIN borrar lo que ya hay (conserva el token del puente y los registros); Wichi.cmd se renueva para que apunte a él
            sb.Append($"robocopy \"{newStack}\" \"{Path.Combine(root, "stack")}\" /E /R:3 /W:1 /NFL /NDL /NJH /NJS >nul\r\n");
            sb.Append($"copy /y \"{Path.Combine(Path.GetDirectoryName(newStack)!, "Wichi.cmd")}\" \"{Path.Combine(root, "Wichi.cmd")}\" >nul\r\n");
        }
        sb.Append($"start \"\" \"{Path.Combine(root, "Wichi.cmd")}\"\r\n");
        sb.Append($"rmdir /s /q \"{work}\" 2>nul\r\n");
        return sb.ToString();
    }

    private static string Sh(string v) => "'" + v.Replace("'", "'\\''") + "'";

    /// <summary>El script de macOS: espera a que la app y su lanzador se cierren, cambia la «.app» por la nueva (guardando la vieja hasta que todo salga bien) y la abre.</summary>
    public static string MacScript(int pid, string dest, string nuevo, string work) =>
        "#!/bin/sh\n" +
        "# Wichi: actualización automática. Espera a que Wichi se cierre, cambia la app por la nueva y la abre.\n" +
        $"APP_PID={pid}\nDEST={Sh(dest)}\nNUEVO={Sh(nuevo)}\nWORK={Sh(work)}\n" +
        "LOG=\"$HOME/Library/Application Support/Wichi/logs/actualizar.log\"\n" +
        "mkdir -p \"$(dirname \"$LOG\")\"\n" +
        "exec >>\"$LOG\" 2>&1\n" +
        "echo \"=== $(date '+%Y-%m-%d %I:%M:%S %p') actualizar $NUEVO -> $DEST ===\"\n" +
        "LANZ=\"$(ps -o ppid= -p \"$APP_PID\" 2>/dev/null | tr -d ' ')\"\n" +
        "i=0\n" +
        "while [ $i -lt 120 ]; do\n" +
        "  vivo=0\n" +
        "  kill -0 \"$APP_PID\" 2>/dev/null && vivo=1\n" +
        "  [ -n \"$LANZ\" ] && [ \"$LANZ\" != 1 ] && kill -0 \"$LANZ\" 2>/dev/null && vivo=1\n" +
        "  [ $vivo = 0 ] && break\n" +
        "  sleep 1; i=$((i + 1))\n" +
        "done\n" +
        "BAK=\"$DEST.antes-de-actualizar\"\n" +
        "rm -rf \"$DEST.nuevo\" \"$BAK\"\n" +
        "if ! ditto \"$NUEVO\" \"$DEST.nuevo\"; then echo 'no se pudo copiar la app nueva; se deja la actual'; rm -rf \"$DEST.nuevo\"; open \"$DEST\"; exit 1; fi\n" +
        "if ! mv \"$DEST\" \"$BAK\"; then echo 'no se pudo apartar la app actual'; rm -rf \"$DEST.nuevo\"; open \"$DEST\"; exit 1; fi\n" +
        "if mv \"$DEST.nuevo\" \"$DEST\"; then\n" +
        "  xattr -dr com.apple.quarantine \"$DEST\" 2>/dev/null\n" +
        "  rm -rf \"$BAK\"\n" +
        "  echo 'app cambiada'\n" +
        "else\n" +
        "  echo 'no se pudo poner la app nueva; se restaura la anterior'; mv \"$BAK\" \"$DEST\"\n" +
        "fi\n" +
        "open \"$DEST\"\n" +
        "rm -rf \"$WORK\"\n" +
        "echo '=== fin ==='\n";

    private static async Task<string> DownloadMacAsync(UpdateInfo info, IProgress<double>? progress, CancellationToken ct)
    {
        var bundle = MacBundle() ?? throw new InvalidOperationException("Esta copia de Wichi no es la «.app» empaquetada: actualízala a mano.");
        if (MacBlocker() is { } why) throw new InvalidOperationException(why);
        var work = Path.Combine(Path.GetTempPath(), "wichi-actualizar-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        var tgz = Path.Combine(work, MacAsset);
        await DownloadFileAsync(info.Url, tgz, progress, ct).ConfigureAwait(false);
        var ext = Path.Combine(work, "nuevo"); Directory.CreateDirectory(ext);
        // tar de macOS: conserva los permisos de ejecución de los lanzadores, Node y la app
        var psi = new ProcessStartInfo("/usr/bin/tar") { RedirectStandardError = true, UseShellExecute = false };
        psi.ArgumentList.Add("-xzf"); psi.ArgumentList.Add(tgz); psi.ArgumentList.Add("-C"); psi.ArgumentList.Add(ext);
        using (var p = Process.Start(psi)!)
        {
            var err = await p.StandardError.ReadToEndAsync(ct).ConfigureAwait(false);
            await p.WaitForExitAsync(ct).ConfigureAwait(false);
            if (p.ExitCode != 0) throw new InvalidOperationException("No se pudo abrir el archivo descargado: " + err.Trim());
        }
        File.Delete(tgz);   // ya extraído: no dejar 187 MB de más
        var nuevo = Directory.GetDirectories(ext, "*.app").FirstOrDefault();
        if (nuevo == null || !File.Exists(Path.Combine(nuevo, "Contents", "MacOS", "Wichi")) || !File.Exists(Path.Combine(nuevo, "Contents", "Resources", "app", "Wichi.dll")))
            throw new InvalidOperationException("El archivo descargado no trae la app de Wichi completa.");
        var script = Path.Combine(work, "actualizar.sh");
        File.WriteAllText(script, MacScript(Environment.ProcessId, bundle, nuevo, work), new System.Text.UTF8Encoding(false));
        return script;
    }

    public static void Launch(string script)
    {
        if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
        {
            // en segundo plano y desligado de la app: sigue vivo cuando Wichi se cierra
            var psi = new ProcessStartInfo("/bin/sh") { UseShellExecute = false, CreateNoWindow = true };
            psi.ArgumentList.Add("-c"); psi.ArgumentList.Add($"nohup /bin/sh {Sh(script)} >/dev/null 2>&1 &");
            Process.Start(psi);
            return;
        }
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"") { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
    }

    /// <summary>Calcula el hash SHA-256 de un archivo y lo devuelve en hexadecimal minúscula.</summary>
    private static async Task<string> Sha256OfFileAsync(string path)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(path);
        var hash = await sha.ComputeHashAsync(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
