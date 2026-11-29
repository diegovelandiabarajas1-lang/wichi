using System.Diagnostics;
using System.IO.Compression;
using System.Text;

namespace Wichi.Core;

public sealed class ImportException : Exception { public ImportException(string m) : base(m) { } }

public sealed record ImportLimits(long MaxTotalBytes = 2L << 30, int MaxFiles = 50_000, long MaxEntryBytes = 512L << 20, double MaxRatio = 200);
public sealed record ImportResult(string VaultRoot, int Files, long Bytes, List<string> Warnings);

/// <summary>
/// Importa una bóveda desde un .zip, un .7z o una carpeta, SIN ejecutar nada. Protege contra zip-slip (rutas con «..», absolutas, con unidad o «:»),
/// bombas de compresión (límites de tamaño total, de archivos y de proporción) y enlaces simbólicos. Nunca escribe en una carpeta que ya tenga contenido.
/// Los plugins de «.obsidian» se copian tal cual, pero Wichi no los ejecuta.
/// </summary>
public static class VaultImporter
{
    private static readonly char[] BadChars = { '<', '>', '"', '|', '?', '*', ':' };

    /// <summary>Ruta de una entrada del archivo, normalizada y segura; lanza ImportException si intenta salirse de la carpeta de destino.</summary>
    public static string SafeRel(string entryName)
    {
        var n = entryName.Replace('\\', '/');
        if (n.Length == 0) throw new ImportException("El archivo tiene una entrada sin nombre.");
        if (n.StartsWith('/') || n.StartsWith("//")) throw new ImportException($"Ruta absoluta rechazada: «{entryName}».");
        if (n.Contains('\0')) throw new ImportException("Nombre con caracteres no válidos rechazado.");
        var parts = n.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) throw new ImportException($"Entrada vacía: «{entryName}».");
        foreach (var p in parts)
        {
            if (p == ".." || p == ".") throw new ImportException($"Ruta con «..» rechazada (intento de escribir fuera de la carpeta): «{entryName}».");
            if (p.IndexOfAny(BadChars) >= 0 || p.Any(char.IsControl)) throw new ImportException($"Nombre con caracteres no permitidos rechazado: «{entryName}».");
            if (p.EndsWith('.') || p.EndsWith(' ')) throw new ImportException($"Nombre no permitido en Windows rechazado: «{entryName}».");
        }
        return string.Join('/', parts);
    }

    private static string Dest(string root, string rel)
    {
        var full = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
        var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(r, StringComparison.OrdinalIgnoreCase)) throw new ImportException($"Ruta fuera de la carpeta de destino rechazada: «{rel}».");
        return full;
    }

    private static void PrepareDest(string dest)
    {
        if (Directory.Exists(dest) && Directory.EnumerateFileSystemEntries(dest).Any())
            throw new ImportException("La carpeta de destino ya tiene contenido; elige una carpeta nueva o vacía (no se sobrescribe nada).");
        Directory.CreateDirectory(dest);
    }

    private static void Cleanup(string dest, bool createdByUs) { if (createdByUs) { try { Directory.Delete(dest, true); } catch { } } }

    // ───────── .zip ─────────
    public static ImportResult ImportZip(string zipPath, string destDir, ImportLimits? limits = null)
    {
        limits ??= new ImportLimits();
        PrepareDest(destDir);
        long total = 0; int files = 0; var warnings = new List<string>();
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count > limits.MaxFiles) throw new ImportException($"El archivo trae demasiadas entradas ({zip.Entries.Count}; el máximo es {limits.MaxFiles}).");
            // 1.ª pasada: validar TODO antes de escribir nada
            long declared = 0;
            foreach (var e in zip.Entries)
            {
                var rel = SafeRel(e.FullName);
                if (e.FullName.EndsWith('/')) continue;
                if (IsSymlink(e)) { warnings.Add("Se omitió un enlace simbólico: " + rel); continue; }
                declared += e.Length;
                if (e.Length > limits.MaxEntryBytes) throw new ImportException($"«{rel}» es demasiado grande ({e.Length / 1048576} MB).");
                if (e.Length > (1 << 20) && e.CompressedLength > 0 && e.Length / (double)e.CompressedLength > limits.MaxRatio) throw new ImportException($"«{rel}» tiene una proporción de compresión sospechosa (posible bomba de compresión).");
            }
            if (declared > limits.MaxTotalBytes) throw new ImportException($"El contenido descomprimido pesa {declared / 1048576} MB; el máximo permitido es {limits.MaxTotalBytes / 1048576} MB.");
            // 2.ª pasada: extraer contando los bytes REALES (no se confía en el tamaño declarado)
            foreach (var e in zip.Entries)
            {
                var rel = SafeRel(e.FullName);
                if (e.FullName.EndsWith('/')) { Directory.CreateDirectory(Dest(destDir, rel)); continue; }
                if (IsSymlink(e)) continue;
                var target = Dest(destDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target)) throw new ImportException($"El archivo trae dos entradas con la misma ruta: «{rel}».");
                using var src = e.Open(); using var dst = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
                var buf = new byte[81920]; long entryBytes = 0; int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    entryBytes += n; total += n;
                    if (entryBytes > limits.MaxEntryBytes || total > limits.MaxTotalBytes) throw new ImportException("El contenido real supera los límites permitidos (posible bomba de compresión).");
                    dst.Write(buf, 0, n);
                }
                files++;
            }
        }
        catch (ImportException) { Cleanup(destDir, true); throw; }
        catch (InvalidDataException) { Cleanup(destDir, true); throw new ImportException("El .zip está dañado o no es un .zip válido."); }
        catch { Cleanup(destDir, true); throw; }
        return new ImportResult(Vault.FindRoot(destDir), files, total, warnings);
    }

    private static bool IsSymlink(ZipArchiveEntry e) => ((e.ExternalAttributes >> 16) & 0xF000) == 0xA000;

    // ───────── .7z (con 7z.exe si está instalado) ─────────
    public static string? Find7z()
    {
        foreach (var c in new[] { @"C:\Program Files\7-Zip\7z.exe", @"C:\Program Files (x86)\7-Zip\7z.exe", "/usr/bin/7z", "/usr/local/bin/7z", "/opt/homebrew/bin/7z", "/usr/bin/7zz", "/usr/local/bin/7zz" })
            if (File.Exists(c)) return c;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            foreach (var n in new[] { "7z.exe", "7z", "7zz" })
                try { var p = Path.Combine(dir.Trim(), n); if (File.Exists(p)) return p; } catch { }
        return null;
    }

    private static (int code, string output) Run(string exe, IEnumerable<string> args, int timeoutMs)
    {
        var psi = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } throw new ImportException("7-Zip tardó demasiado."); }
        return (p.ExitCode, o.Result + e.Result);
    }

    public static ImportResult Import7z(string archive, string destDir, ImportLimits? limits = null, string? sevenZip = null)
    {
        limits ??= new ImportLimits();
        var exe = sevenZip ?? Find7z() ?? throw new ImportException("Para abrir un .7z hace falta 7-Zip (gratis, 7-zip.org). Instálalo o conviértelo a .zip.");
        PrepareDest(destDir);
        var warnings = new List<string>();
        try
        {
            // 1) listar y validar sin extraer nada
            var list = Run(exe, new[] { "l", "-slt", "-ba", "-sccUTF-8", archive }, 120_000);
            if (list.code != 0) throw new ImportException("No pude leer el .7z (¿está dañado o tiene contraseña?).");
            long declared = 0; int count = 0; string? path = null; long size = 0; bool folder = false; string attr = "";
            void Flush()
            {
                if (path == null) return;
                SafeRel(path);
                if (!folder)
                {
                    count++; declared += size;
                    if (size > limits.MaxEntryBytes) throw new ImportException($"«{path}» es demasiado grande.");
                    if (attr.Contains('l') || attr.Contains('L')) warnings.Add("Se omitirá un enlace simbólico: " + path);
                }
                path = null; size = 0; folder = false; attr = "";
            }
            foreach (var raw in list.output.Replace("\r", "").Split('\n'))
            {
                if (raw.Length == 0) { Flush(); continue; }
                int eq = raw.IndexOf(" = ", StringComparison.Ordinal); if (eq < 0) continue;
                var k = raw[..eq]; var v = raw[(eq + 3)..];
                switch (k) { case "Path": Flush(); path = v; break; case "Size": long.TryParse(v, out size); break; case "Folder": folder = v == "+"; break; case "Attributes": attr = v; break; }
            }
            Flush();
            if (count > limits.MaxFiles) throw new ImportException($"El archivo trae demasiados archivos ({count}).");
            if (declared > limits.MaxTotalBytes) throw new ImportException($"El contenido descomprimido pesa {declared / 1048576} MB; el máximo permitido es {limits.MaxTotalBytes / 1048576} MB.");
            // 2) extraer solo aquí (sin enlaces, sin sobrescribir)
            var x = Run(exe, new[] { "x", archive, "-o" + destDir, "-y", "-aos", "-bd" }, 600_000);
            if (x.code != 0 && x.code != 1) throw new ImportException("7-Zip no pudo extraer el archivo: " + x.output.Trim().Split('\n').LastOrDefault());
            // 3) comprobar lo extraído: nada fuera de la carpeta, sin enlaces, dentro de los límites
            long total = 0; int files = 0;
            foreach (var f in new DirectoryInfo(destDir).EnumerateFileSystemInfos("*", SearchOption.AllDirectories))
            {
                Dest(destDir, Path.GetRelativePath(destDir, f.FullName));
                if ((f.Attributes & FileAttributes.ReparsePoint) != 0) { try { if (f is DirectoryInfo di) di.Delete(); else f.Delete(); } catch { } warnings.Add("Se eliminó un enlace simbólico: " + f.Name); continue; }
                if (f is FileInfo fi) { total += fi.Length; files++; }
            }
            if (total > limits.MaxTotalBytes || files > limits.MaxFiles) throw new ImportException("El contenido real supera los límites permitidos.");
            return new ImportResult(Vault.FindRoot(destDir), files, total, warnings);
        }
        catch { Cleanup(destDir, true); throw; }
    }

    // ───────── carpeta ─────────
    /// <summary>Copia una carpeta (por ejemplo, una bóveda descomprimida a mano). No sigue enlaces simbólicos ni sobrescribe.</summary>
    public static ImportResult ImportFolder(string srcDir, string destDir, ImportLimits? limits = null)
    {
        limits ??= new ImportLimits();
        if (!Directory.Exists(srcDir)) throw new ImportException("La carpeta de origen no existe.");
        PrepareDest(destDir);
        long total = 0; int files = 0; var warnings = new List<string>();
        try
        {
            void Copy(string from, string to)
            {
                Directory.CreateDirectory(to);
                foreach (var d in Directory.EnumerateDirectories(from))
                {
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) { warnings.Add("Se omitió un enlace simbólico: " + Path.GetFileName(d)); continue; }
                    var name = Path.GetFileName(d); SafeRel(name);
                    Copy(d, Path.Combine(to, name));
                }
                foreach (var f in Directory.EnumerateFiles(from))
                {
                    if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0) { warnings.Add("Se omitió un enlace simbólico: " + Path.GetFileName(f)); continue; }
                    var len = new FileInfo(f).Length; total += len; files++;
                    if (total > limits.MaxTotalBytes || files > limits.MaxFiles || len > limits.MaxEntryBytes) throw new ImportException("La carpeta supera los límites permitidos (tamaño o número de archivos).");
                    File.Copy(f, Path.Combine(to, Path.GetFileName(f)), false);
                }
            }
            Copy(srcDir, destDir);
        }
        catch { Cleanup(destDir, true); throw; }
        return new ImportResult(destDir, files, total, warnings);
    }

    /// <summary>Elige el método según la extensión.</summary>
    public static ImportResult Import(string source, string destDir, ImportLimits? limits = null)
    {
        if (Directory.Exists(source)) return ImportFolder(source, destDir, limits);
        var ext = Path.GetExtension(source).ToLowerInvariant();
        return ext switch
        {
            ".zip" => ImportZip(source, destDir, limits),
            ".7z" => Import7z(source, destDir, limits),
            _ => throw new ImportException("Formatos admitidos: .zip, .7z o una carpeta."),
        };
    }
}
