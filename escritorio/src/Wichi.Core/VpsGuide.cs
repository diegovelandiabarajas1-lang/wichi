namespace Wichi.Core;

/// <summary>
/// Comandos de la guía «Configurar VPS propio» (Ubuntu/Debian con systemd). Se arman aquí para poder probarlos; la app los copia al portapapeles
/// y NUNCA los muestra en pantalla porque el script de instalación lleva la contraseña de la cuenta.
/// </summary>
public static class VpsGuide
{
    public const int Port = 4097;

    private static string Or(string? v, string fallback) => string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();

    public static string SshCommand(string? user, string? ip) => $"ssh {Or(user, "root")}@{Or(ip, "IP_DEL_VPS")}";

    /// <summary>Node.js 22 desde NodeSource (Wichinion pide Node 20 o más).</summary>
    public static string NodeInstall() =>
        "curl -fsSL https://deb.nodesource.com/setup_22.x | sudo -E bash - && sudo apt-get install -y nodejs && node --version";

    /// <summary>Desde tu PC (PowerShell): copia solo el código de Wichinion (nunca sus carpetas de datos ni claves).</summary>
    public static string ScpCommand(string? motorDir, string? user, string? ip)
    {
        // En Windows la carpeta lleva «\» y por defecto está en D:; en macOS/Linux, «/» y por defecto en ~/Wichi/motor ($HOME dentro de las comillas sí se expande, «~» no).
        var win = OperatingSystem.IsWindows();
        var dir = Or(motorDir, win ? @"D:\Wichi\motor" : "$HOME/Wichi/motor").TrimEnd('\\', '/');
        var sep = win ? "\\" : "/";
        return $"scp -r \"{dir}{sep}src\" \"{dir}{sep}package.json\" {Or(user, "root")}@{Or(ip, "IP_DEL_VPS")}:~/";
    }

    /// <summary>En el VPS: instala Wichinion como servicio (systemd) que solo escucha en 127.0.0.1; el usuario y la contraseña son los de tu cuenta de Wichi.</summary>
    public static string InstallScript(string accountName, string accountPassword)
    {
        // El heredoc va entre comillas ('EOF'): la contraseña se escribe tal cual, sin que la shell interprete $, ` ni \.
        return string.Join("\n", new[]
        {
            "sudo mkdir -p /opt/wichinion /var/lib/wichinion/data /var/lib/wichinion/trabajo",
            "sudo rm -rf /opt/wichinion/src && sudo mv \"$HOME/src\" \"$HOME/package.json\" /opt/wichinion/",
            "id wichinion >/dev/null 2>&1 || sudo useradd --system --home /var/lib/wichinion --shell /usr/sbin/nologin wichinion",
            "sudo chown -R wichinion:wichinion /var/lib/wichinion",
            "sudo tee /etc/wichinion.env >/dev/null <<'WICHI_ENV'",
            "MOTOR_USER=" + accountName,
            "MOTOR_PASSWORD=" + accountPassword,
            "MOTOR_HOST=127.0.0.1",
            "MOTOR_PORT=" + Port,
            "MOTOR_DATA=/var/lib/wichinion/data",
            "MOTOR_WORKDIR=/var/lib/wichinion/trabajo",
            "WICHI_ENV",
            "sudo chmod 600 /etc/wichinion.env",
            "sudo tee /etc/systemd/system/wichinion.service >/dev/null <<'WICHI_UNIT'",
            "[Unit]",
            "Description=Wichinion (servidor de Wichi)",
            "After=network.target",
            "",
            "[Service]",
            "User=wichinion",
            "EnvironmentFile=/etc/wichinion.env",
            "ExecStart=/usr/bin/node /opt/wichinion/src/server.js",
            "Restart=always",
            "RestartSec=3",
            "NoNewPrivileges=true",
            "ProtectSystem=full",
            "ReadWritePaths=/var/lib/wichinion",
            "",
            "[Install]",
            "WantedBy=multi-user.target",
            "WICHI_UNIT",
            "sudo systemctl daemon-reload && sudo systemctl enable --now wichinion",
            "sleep 2 && curl -s -o /dev/null -w 'Wichinion responde: HTTP %{http_code}\\n' http://127.0.0.1:" + Port + "/api/info",
        }) + "\n";
    }

    /// <summary>HTTPS con Caddy (certificado gratis y automático). Necesita un dominio que apunte a la IP del VPS.</summary>
    public static string CaddyScript(string? domain)
    {
        var d = Or(domain, "TU_DOMINIO");
        return string.Join("\n", new[]
        {
            "sudo apt-get install -y caddy",
            "sudo tee /etc/caddy/Caddyfile >/dev/null <<'WICHI_CADDY'",
            d + " {",
            "    reverse_proxy 127.0.0.1:" + Port,
            "}",
            "WICHI_CADDY",
            "sudo systemctl reload caddy",
            "command -v ufw >/dev/null && sudo ufw allow 80,443/tcp || true",
        }) + "\n";
    }

    /// <summary>Un dominio válido para el paso HTTPS (solo letras, números, puntos y guiones; sin esquema ni rutas).</summary>
    public static bool ValidDomain(string? d) =>
        !string.IsNullOrWhiteSpace(d) && System.Text.RegularExpressions.Regex.IsMatch(d.Trim(), @"^(?=.{4,253}$)([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z]{2,}$");

    /// <summary>Un nombre de usuario SSH o una IP/host sin espacios ni caracteres de la shell.</summary>
    public static bool SafeToken(string? s) => !string.IsNullOrWhiteSpace(s) && System.Text.RegularExpressions.Regex.IsMatch(s.Trim(), @"^[A-Za-z0-9._-]+$");
}
