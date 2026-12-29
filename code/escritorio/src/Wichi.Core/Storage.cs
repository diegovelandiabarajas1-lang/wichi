using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Carpeta de datos de la app (en cada sistema, la carpeta de configuración del usuario).</summary>
public static class AppPaths
{
    public static string Root { get; set; } = DefaultRoot();

    /// <summary>
    /// Windows y Linux: la carpeta de configuración del usuario. macOS: «~/Library/Application Support/Wichi», que es donde los scripts del
    /// paquete (logs, contraseña de Wichinion) ya guardan sus cosas; .NET en macOS daría «~/.config/Wichi», así que los datos quedarían partidos.
    /// Si ya había datos en la carpeta antigua, se copian (sin pisar nada) a la nueva; la antigua no se borra.
    /// </summary>
    private static string DefaultRoot()
    {
        var antigua = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Wichi");
        if (!OperatingSystem.IsMacOS()) return antigua;
        var nueva = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Wichi");
        try
        {
            if (!string.Equals(antigua, nueva, StringComparison.Ordinal) && Directory.Exists(antigua)) CopyMissing(antigua, nueva);
            Directory.CreateDirectory(nueva);
            return nueva;
        }
        catch { return Directory.Exists(antigua) ? antigua : nueva; }
    }

    private static void CopyMissing(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) { var d = Path.Combine(to, Path.GetFileName(f)); if (!File.Exists(d)) File.Copy(f, d); }
        foreach (var sub in Directory.GetDirectories(from)) CopyMissing(sub, Path.Combine(to, Path.GetFileName(sub)));
    }

    public static string Dir(string sub)
    {
        var d = Path.Combine(Root, sub);
        Directory.CreateDirectory(d);
        return d;
    }
}

/// <summary>
/// Almacén de secretos (contraseñas de servidores y claves de NVIDIA) con la protección del sistema:
/// Windows = DPAPI (solo tu usuario puede descifrar), macOS = Llavero (security), Linux = libsecret (secret-tool).
/// Si el sistema no ofrece un almacén, los secretos se quedan solo en memoria (nunca en texto plano en disco).
/// </summary>
public interface ISecretStore
{
    string Name { get; }
    string? Get(string key);
    void Set(string key, string value);
    void Remove(string key);
}

public static class SecretStore
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static ISecretStore CreateWindows() => new DpapiSecretStore();

    public static ISecretStore Create()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows)) return CreateWindows();
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) return new MacKeychainSecretStore();
        return LinuxSecretStore.Available() ? new LinuxSecretStore() : new MemorySecretStore();
    }
}

public sealed class MemorySecretStore : ISecretStore
{
    private readonly Dictionary<string, string> _d = new();
    public string Name => "memoria (sin almacén del sistema)";
    public string? Get(string key) => _d.TryGetValue(key, out var v) ? v : null;
    public void Set(string key, string value) => _d[key] = value;
    public void Remove(string key) => _d.Remove(key);
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class DpapiSecretStore : ISecretStore
{
    public string Name => "Windows (DPAPI, ligado a tu usuario)";
    private static string FileFor(string key)
    {
        var h = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24].ToLowerInvariant();
        return Path.Combine(AppPaths.Dir("secretos"), h + ".bin");
    }

    public string? Get(string key)
    {
        try
        {
            var f = FileFor(key);
            if (!File.Exists(f)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(f), Encoding.UTF8.GetBytes("wichi:" + key), DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch { return null; }
    }

    public void Set(string key, string value)
    {
        var blob = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Encoding.UTF8.GetBytes("wichi:" + key), DataProtectionScope.CurrentUser);
        File.WriteAllBytes(FileFor(key), blob);
    }

    public void Remove(string key)
    {
        try { File.Delete(FileFor(key)); } catch { }
    }
}

internal static class Proc
{
    public static (int code, string output) Run(string file, IEnumerable<string> args, string? stdin = null)
    {
        try
        {
            var psi = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = stdin != null, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            if (stdin != null) { p.StandardInput.Write(stdin); p.StandardInput.Close(); }
            var o = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(8000);
            return (p.ExitCode, o);
        }
        catch { return (-1, ""); }
    }
}

public sealed class MacKeychainSecretStore : ISecretStore
{
    public string Name => "Llavero de macOS";
    public string? Get(string key)
    {
        var (c, o) = Proc.Run("security", new[] { "find-generic-password", "-s", "Wichi", "-a", key, "-w" });
        return c == 0 ? o.TrimEnd('\n', '\r') : null;
    }
    public void Set(string key, string value) => Proc.Run("security", new[] { "add-generic-password", "-U", "-s", "Wichi", "-a", key, "-w", value });
    public void Remove(string key) => Proc.Run("security", new[] { "delete-generic-password", "-s", "Wichi", "-a", key });
}

public sealed class LinuxSecretStore : ISecretStore
{
    public string Name => "libsecret (secret-tool)";
    public static bool Available() => Proc.Run("secret-tool", new[] { "--version" }).code != -1;
    public string? Get(string key)
    {
        var (c, o) = Proc.Run("secret-tool", new[] { "lookup", "app", "wichi", "key", key });
        return c == 0 && o.Length > 0 ? o : null;
    }
    public void Set(string key, string value) => Proc.Run("secret-tool", new[] { "store", "--label=Wichi", "app", "wichi", "key", key }, value);
    public void Remove(string key) => Proc.Run("secret-tool", new[] { "clear", "app", "wichi", "key", key });
}

/// <summary>Servidores guardados. El archivo solo lleva nombre, dirección y tipo; la contraseña va al almacén seguro.</summary>
public sealed class ServerStore
{
    private readonly ISecretStore _secrets;
    private string FilePath => Path.Combine(AppPaths.Root, "servidores.json");
    public ServerStore(ISecretStore secrets) { _secrets = secrets; }

    private static string Norm(string url) => url.Trim().TrimEnd('/');
    private static string PwKey(string url) => "servidor:" + Norm(url);

    public List<Server> Load()
    {
        var list = new List<Server>();
        try
        {
            if (!File.Exists(FilePath)) return list;
            var arr = JsonNode.Parse(File.ReadAllText(FilePath)) as JsonArray;
            foreach (var o in arr?.Objects() ?? Enumerable.Empty<JsonObject>())
            {
                var url = o.Str("url");
                var kind = o.Str("kind", "local");
                list.Add(new Server(o.Str("name"), url, _secrets.Get(PwKey(url)) ?? "", kind.Length == 0 ? "local" : kind, o.Str("user", "opencode").Length == 0 ? "opencode" : o.Str("user", "opencode")));
            }
        }
        catch { }
        return list;
    }

    public void Save(List<Server> list)
    {
        Directory.CreateDirectory(AppPaths.Root);
        var arr = new JsonArray();
        foreach (var s in list)
        {
            arr.Add(new JsonObject { ["name"] = s.Name, ["url"] = Norm(s.Url), ["kind"] = s.Kind, ["user"] = string.IsNullOrWhiteSpace(s.User) ? "opencode" : s.User });
            if (!string.IsNullOrEmpty(s.Password)) _secrets.Set(PwKey(s.Url), s.Password);
        }
        File.WriteAllText(FilePath, arr.ToJsonString());
    }

    public void Forget(Server s) => _secrets.Remove(PwKey(s.Url));

    public static string DefaultName(string url)
    {
        try { return new Uri(url).Host; } catch { return url; }
    }

    /// <summary>El enlace que lleva el QR de un servidor (incluye su contraseña: mostrarlo solo a quien debe conectarse).</summary>
    public static string Link(Server s) =>
        "opencodemovil://conectar?u=" + Uri.EscapeDataString(s.Url) + "&p=" + Uri.EscapeDataString(s.Password) +
        "&n=" + Uri.EscapeDataString(s.Name) + "&k=" + s.Kind + (s.User is { Length: > 0 } uu && uu != "opencode" ? "&w=" + Uri.EscapeDataString(uu) : "");

    /// <summary>opencodemovil://conectar?u=&lt;url&gt;&amp;p=&lt;contraseña&gt;&amp;n=&lt;nombre&gt;&amp;k=&lt;cowork|local&gt;</summary>
    public static Server? ParseLink(string text)
    {
        try
        {
            var t = text.Trim();
            if (!Uri.TryCreate(t, UriKind.Absolute, out var u) || u.Scheme != "opencodemovil") return null;
            var q = ParseQuery(u.Query);
            if (!q.TryGetValue("u", out var url) || !q.TryGetValue("p", out var pw)) return null;
            var name = q.TryGetValue("n", out var n) && n.Length > 0 ? n : DefaultName(url);
            return new Server(name, url, pw, q.GetValueOrDefault("k") == "cowork" ? "cowork" : "local", q.GetValueOrDefault("w") is { Length: > 0 } w ? w : "opencode");
        }
        catch { return null; }
    }

    private static Dictionary<string, string> ParseQuery(string q)
    {
        var d = new Dictionary<string, string>();
        foreach (var part in q.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = part.IndexOf('=');
            if (i < 0) continue;
            d[Uri.UnescapeDataString(part[..i])] = Uri.UnescapeDataString(part[(i + 1)..].Replace('+', ' '));
        }
        return d;
    }
}


/// <summary>La cuenta de Wichi en este equipo: nombre + contraseña. Son también el usuario y la contraseña de tu servidor Wichinion. El nombre va en cuenta.json; la contraseña, solo en el almacén seguro del sistema.</summary>
public sealed record AccountInfo(string Name, string Password);

public sealed class AccountStore
{
    private readonly ISecretStore _secrets;
    private static string FilePath => Path.Combine(AppPaths.Root, "cuenta.json");
    private const string PwKey = "cuenta:password";
    public AccountStore(ISecretStore secrets) { _secrets = secrets; }

    /// <summary>Wichinion exige contraseñas de al menos 12 caracteres; el nombre se usa como usuario de HTTP Basic, así que no admite «:» ni espacios.</summary>
    public const int MinPassword = 12;

    /// <summary>null si todo está bien; si no, el mensaje (en español) para mostrar. repeat = null en «Iniciar sesión».</summary>
    public static string? Validate(string name, string password, string? repeat = null)
    {
        name = name.Trim();
        if (name.Length < 3 || name.Length > 32) return "El nombre debe tener entre 3 y 32 caracteres.";
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[\p{L}\p{N}._-]+$")) return "El nombre solo puede llevar letras, números, punto, guion y guion bajo (sin espacios).";
        if (password.Length < MinPassword) return $"La contraseña debe tener al menos {MinPassword} caracteres (así lo exige Wichinion).";
        if (repeat != null && password != repeat) return "Las contraseñas no coinciden.";
        return null;
    }

    public AccountInfo? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var name = JsonNode.Parse(File.ReadAllText(FilePath)).Str("name");
            var pw = _secrets.Get(PwKey);
            return name.Length > 0 && !string.IsNullOrEmpty(pw) ? new AccountInfo(name, pw) : null;
        }
        catch { return null; }
    }

    public void Save(AccountInfo a)
    {
        Directory.CreateDirectory(AppPaths.Root);
        File.WriteAllText(FilePath, new JsonObject { ["name"] = a.Name }.ToJsonString());
        _secrets.Set(PwKey, a.Password);
    }

    public void Clear() { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { } _secrets.Remove(PwKey); }
}

/// <summary>
/// Copia de las conversaciones en este equipo. Un servidor gratuito en la nube pierde sus datos cuando se duerme
/// o se reinicia; con esta copia la app puede devolverlas al servidor.
/// </summary>
public static class Backup
{
    private static string Folder(string url)
    {
        var h = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url.Trim().TrimEnd('/'))))[..12].ToLowerInvariant();
        return AppPaths.Dir(Path.Combine("respaldo", h));
    }

    public static bool Exists(string url, string id) => File.Exists(Path.Combine(Folder(url), id + ".json"));

    public static void Save(string url, string id, string json)
    {
        if (json.Length > 20_000_000) return; // conversaciones enormes (con muchas imágenes): no se copian
        var d = Folder(url);
        var tmp = Path.Combine(d, id + ".tmp");
        File.WriteAllText(tmp, json);
        File.Move(tmp, Path.Combine(d, id + ".json"), true);
    }

    public static Dictionary<string, string> List(string url) =>
        Directory.GetFiles(Folder(url), "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), f => f);

    public static void Delete(string url, string id)
    {
        try { File.Delete(Path.Combine(Folder(url), id + ".json")); } catch { }
    }

    public static void DeleteAll(string url)
    {
        try { foreach (var f in Directory.GetFiles(Folder(url))) File.Delete(f); } catch { }
    }
}
