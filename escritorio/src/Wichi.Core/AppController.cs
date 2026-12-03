using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using Wichi.Core.Logging;
using Wichi.Core.Services;

namespace Wichi.Core;

public enum AppScreen { Connect, Setup, Home, Chat, History, Settings, LocalStack, Usage, Vault, Proyectos, Account, Mode, LocalChoice, CloudChoice, Vps, Perfil, ProveedoresModelos }

/// <summary>Avisos de escritorio (cuando el agente termina o pide permiso). Lo implementa la app.</summary>
public interface INotifier
{
    void Notify(string title, string text);
}

/// <summary>Preferencias sencillas (no secretas) en un JSON dentro de la carpeta de la app.</summary>
public sealed class Settings
{
    private static string FilePath => Path.Combine(AppPaths.Root, "ajustes.json");
    public string LastUrl { get; set; } = "";
    public string Dir { get; set; } = "/workspace";
    public bool Notifications { get; set; } = true;
    /// <summary>Carpeta del stack local (la que tiene tools/chrome-bridge y tools/nim-gateway). Vacío = se busca sola.</summary>
    public string StackRoot { get; set; } = "";
    /// <summary>Carpeta de trabajo del agente cuando la app crea el contenedor de Wichinion.</summary>
    public string Workspace { get; set; } = "";
    /// <summary>Si ya tienes Docker o Node en un lugar poco habitual, aquí se indica la ruta del programa.</summary>
    public string DockerPath { get; set; } = "";
    public string NodePath { get; set; } = "";
    /// <summary>Cómo arranca el servidor de este PC: «docker» (contenedor, por defecto) o «propio» (Wichinion directo con Node, sin Docker).</summary>
    public string StartMode { get; set; } = "docker";
    /// <summary>Base de conocimiento (bóvedas tipo Obsidian): las que conoce la app y la activa. Solo rutas locales; nada se sube a ningún sitio.</summary>
    public List<string> Vaults { get; set; } = new();
    public string ActiveVault { get; set; } = "";
    /// <summary>true si el usuario dio al agente acceso a la bóveda activa (en «Sin Docker» pasa a ser su carpeta de trabajo).</summary>
    public bool VaultAgent { get; set; }
    /// <summary>Tamaño de la interfaz (1,0 = normal).</summary>
    public double UiScale { get; set; } = 1.0;
    /// <summary>Última versión que la persona ya vio en el aviso de novedades (clave nueva, no reutiliza ninguna otra). Vacío = nunca se guardó (primera vez con esta función).</summary>
    public string UltimaVersionVista { get; set; } = "";
    /// <summary>Carpeta donde la app instaló el motor de Colibri con OwnStack.InstallEngineAsync (botón «Instalar modelo local»). Vacío = no se ha instalado desde aquí; se siguen adivinando las carpetas de siempre.</summary>
    public string ColibriDir { get; set; } = "";
    /// <summary>Cuántos cupos simultáneos («kv-slots») pide Colibri al arrancar: 1 (por defecto) = el equipo trabaja en serie,
    /// uno a la vez; más de 1 deja que varios miembros generen a la vez, pero cada cupo pide su propia memoria, así que
    /// solo rinde bien con un modelo más pequeño que el que se usa en serie. Se ve y se cambia en Ajustes → Colibrí → Equipo.</summary>
    public int ColibriEquipoCupos { get; set; } = 1;
    /// <summary>Tema de interfaz: "system", "dark" o "light".</summary>
    public string Theme { get; set; } = "system";

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var n = JsonNode.Parse(File.ReadAllText(FilePath));
                return new Settings { LastUrl = n.Str("lastUrl"), Dir = n.Str("dir", "/workspace"), Notifications = n.Bool("notifications", true), StackRoot = n.Str("stackRoot"), Workspace = n.Str("workspace"), DockerPath = n.Str("dockerPath"), NodePath = n.Str("nodePath"), StartMode = n.Str("startMode", "docker") == "propio" ? "propio" : "docker", Vaults = n.Arr("vaults").OfType<JsonValue>().Select(x => x.ToString()).Where(x => x.Length > 0).ToList(), ActiveVault = n.Str("activeVault"), VaultAgent = n.Bool("vaultAgent"), UiScale = n?["uiScale"] is JsonValue sv && sv.TryGetValue<double>(out var sd) && sd is >= 0.8 and <= 1.6 ? sd : 1.0, UltimaVersionVista = n.Str("ultimaVersionVista"), ColibriDir = n.Str("colibriDir"), ColibriEquipoCupos = n?["colibriEquipoCupos"] is JsonValue cv && cv.TryGetValue<int>(out var ci) && ci is >= 1 and <= 5 ? ci : 1, Theme = n.Str("theme", "system") };
            }
        }
        catch { }
        return new Settings();
    }

    public void Save()
    {
        Directory.CreateDirectory(AppPaths.Root);
        File.WriteAllText(FilePath, new JsonObject { ["lastUrl"] = LastUrl, ["dir"] = Dir, ["notifications"] = Notifications, ["stackRoot"] = StackRoot, ["workspace"] = Workspace, ["dockerPath"] = DockerPath, ["nodePath"] = NodePath, ["startMode"] = StartMode, ["vaults"] = new JsonArray(Vaults.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()), ["activeVault"] = ActiveVault, ["vaultAgent"] = VaultAgent, ["uiScale"] = UiScale, ["ultimaVersionVista"] = UltimaVersionVista, ["colibriDir"] = ColibriDir, ["colibriEquipoCupos"] = ColibriEquipoCupos, ["theme"] = Theme }.ToJsonString());
    }
}

/// <summary>
/// Toda la lógica de Wichi para PC: conexión, sesiones, chat en directo, permisos, modelos, clave de NVIDIA,
/// copia de seguridad y servidor Cowork. Es el equivalente de AppViewModel.kt de la app móvil.
/// Las propiedades notifican cambios; la interfaz solo las pinta.
/// </summary>
public sealed partial class AppController : ObservableObject
{
    public const string RenderTemplate = "https://render.com/deploy?repo=https://github.com/diegovelandiabarajas1-lang/ai-mobile-render";

    private readonly ISecretStore _secrets;
    private readonly ServerStore _store;
    private readonly AccountStore _accounts;
    private readonly Settings _settings;
    public INotifier? Notifier { get; set; }
    /// <summary>Logger de Wichi para diagnóstico y registro de auditoría.</summary>
    public IWichiLogger Logger { get; }
    /// <summary>Servicio de actualizaciones.</summary>
    public IUpdateService UpdateService { get; }
    /// <summary>Servicio de seguridad (pantalla, VNC).</summary>
    public ISecurityService SecurityService { get; }
    /// <summary>Servicio de conexión a servidores.</summary>
    public IConnectionService ConnectionService { get; }
    /// <summary>Servicio de sesiones de chat.</summary>
    public ISessionService SessionService { get; }
    /// <summary>Servicio de permisos del agente.</summary>
    public IPermissionService PermissionService { get; }
    /// <summary>Servicio de bóvedas de conocimiento.</summary>
    public IVaultService VaultService { get; }
    /// <summary>Servicio de monitoreo y respuesta a incidentes (Wichi Oncall).</summary>
    public IWichiOncallService OncallService { get; }
    /// <summary>Servicio de proveedores de tickets (Jira, Linear, GitHub).</summary>
    public ITicketProviderService TicketProviderService { get; }
    /// <summary>Servicio de historial de auditoría.</summary>
    public IAuditLogService AuditLogService { get; }
    /// <summary>Servicio de temas de interfaz.</summary>
    public IThemeService ThemeService { get; }
    /// <summary>Servicio de panel de control del agente.</summary>
    public IDashboardService DashboardService { get; }
    /// <summary>Servicio de plugins/skills comunitarias.</summary>
    public IPluginManager PluginService { get; }
    /// <summary>Servicio de cliente MCP seguro para integraciones externas.</summary>
    public IMcpClientService McpClientService { get; }
    /// <summary>Servicio de mensajería (Slack, Discord) para enviar y leer desde la app de escritorio.</summary>
    public IMensajeriaService Mensajeria { get; }
    /// <summary>La interfaz indica si la ventana está en primer plano (para no avisar de lo que ya se está viendo).</summary>
    public Func<bool> IsWindowActive { get; set; } = () => false;
    public string SecretStoreName => _secrets.Name;
    public Settings Prefs => _settings;
    /// <summary>Wichinion de este PC en Docker (contenedor, puente de Chrome, pasarela NIM).</summary>
    public LocalStack Stack { get; }
    /// <summary>Motor propio sin Docker: Wichinion como proceso hijo + Colibri.</summary>
    public OwnStack Own { get; }
    /// <summary>Catálogo propio de aplicaciones instalables en el escritorio virtual (VM «pantalla»), gestionado desde la app.</summary>
    public VmCatalogo VmApps { get; } = new();
    /// <summary>Libro de consumo de tokens guardado en este PC.</summary>
    public UsageLedger Usage { get; } = new();

    public AppController(ISecretStore? secrets = null)
    {
        _secrets = secrets ?? SecretStore.Create();
        _store = new ServerStore(_secrets);
        _accounts = new AccountStore(_secrets);
        _account = _accounts.Load();
        _settings = Settings.Load();
        Logger = new WichiLogger();
        UpdateService = new UpdateService(Logger);
        SecurityService = new SecurityService();
        ConnectionService = new ConnectionService(this);
        SessionService = new SessionService(this);
        PermissionService = new PermissionService(this);
        VaultService = new VaultService(this);
        OncallService = new WichiOncallService(Logger, Notifier, Stack, Own);
        TicketProviderService = new TicketProviderService(Logger);
        AuditLogService = new AuditLogService();
        ThemeService = new ThemeService();
        ThemeService.CurrentTheme = _settings.Theme;
        DashboardService = new DashboardService(this);
        PluginService = new PluginManager(Logger);
        McpClientService = new McpClientService(Logger);
        Mensajeria = new MensajeriaService(_secrets, Logger);

        Stack = new LocalStack(_settings, _secrets);
        Own = new OwnStack(Stack) { AccountProvider = () => _account, WorkDirOverride = () => _settings.VaultAgent && _settings.ActiveVault.Length > 0 ? _settings.ActiveVault : null, ColibriDirOverride = () => _settings.ColibriDir.Length > 0 ? _settings.ColibriDir : null, ColibriEquipoCuposOverride = () => _settings.ColibriEquipoCupos };
        Servers = _store.Load();
        _lastDirectory = _settings.Dir;
        _uiScale = _settings.UiScale;
        NotificationsEnabled = _settings.Notifications;
        // Paquete «local» de Windows (con Wichinion y Node dentro): arranca en «Sin Docker» por defecto
        _startMode = Environment.GetEnvironmentVariable("WICHI_START_MODE") == "propio" ? "propio" : _settings.StartMode;
        // Primera vez sin servidores: guía para crear el propio. Con servidores: se reconecta al último usado.
        var last = Servers.FirstOrDefault(s => s.Url == _settings.LastUrl) ?? Servers.FirstOrDefault();
        if (_startMode == "propio" && Own.MotorDir != null && (last != null || _account != null))
        {
            // Modo «Sin Docker»: el servidor es el Wichinion propio (puerto 4099), no uno viejo guardado (p. ej. «Mi PC» en el 4096). Y se enciende solo.
            var o = Own.AsServer();
            ServerName = o.Name; ServerUrl = o.Url; Password = o.Password; ServerKind = o.Kind; ServerUser = o.User;
            _ = EnsureOwnUpAsync();
        }
        else if (last != null)
        {
            ServerName = last.Name; ServerUrl = last.Url; Password = last.Password; ServerKind = last.Kind; ServerUser = last.User;
        }
        // Instalación nueva (sin servidores): primero la cuenta, luego «¿Local o Cloud?». Quien ya tenía servidores sigue como antes.
        else Screen = _account == null ? AppScreen.Account : AppScreen.Mode;
    }

    // ───────── Estado observable ─────────
    [ObservableProperty] private AppScreen _screen = AppScreen.Connect;
    [ObservableProperty] private Api? _api;
    [ObservableProperty] private string _serverUrl = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _serverName = "";
    [ObservableProperty] private string _serverKind = "local";
    [ObservableProperty] private string _serverUser = "opencode";
    [ObservableProperty] private List<Server> _servers;
    [ObservableProperty] private bool _connecting;
    /// <summary>true mientras se espera a que despierte un servidor en la nube (plan gratuito).</summary>
    [ObservableProperty] private bool _waking;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _notice;
    /// <summary>Aviso emergente (con botón a Ajustes → Colibrí → Equipo) cuando Modo Equipo y Colibri quedan activos juntos
    /// y los cupos están en 1 (serie): null = nada que avisar. Lo pone CheckEquipoColibriAviso.</summary>
    [ObservableProperty] private string? _avisoEquipoColibri;
    /// <summary>null = aún no se sabe; true = el servidor no tiene clave de NVIDIA; false = ya la tiene.</summary>
    [ObservableProperty] private bool? _needsKey;
    [ObservableProperty] private bool _welcomeDismissed;
    [ObservableProperty] private bool _restoringKey;
    [ObservableProperty] private bool _restoredKey;
    [ObservableProperty] private int _restoredChats;
    [ObservableProperty] private string? _keyMsg;
    [ObservableProperty] private bool _keySavedNote;
    [ObservableProperty] private string? _setupKind;

    [ObservableProperty] private List<SessionInfo> _sessions = new();
    [ObservableProperty] private bool _loadingSessions;
    [ObservableProperty] private SessionInfo? _current;
    public ObservableCollection<ChatItem> Items { get; } = new();
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private string _tokensLine = "";
    public ObservableCollection<PermissionReq> Permissions { get; } = new();
    [ObservableProperty] private List<ModelInfo> _models = new();
    /// <summary>Proveedores de modelos configurados en el servidor (para GUI de escritorio).</summary>
    [ObservableProperty] private List<ProveedorInfo> _proveedores = new();
    /// <summary>Modelo por defecto seleccionado para cada proveedor (clave = proveedorId, valor = modeloId).</summary>
    [ObservableProperty] private Dictionary<string, string?> _modeloPorDefecto = new();
    [ObservableProperty] private List<(string Name, string Desc)> _commands = new();
    public ObservableCollection<Attachment> Attachments { get; } = new();
    [ObservableProperty] private bool _notificationsEnabled;
    [ObservableProperty] private bool _pcOffDialog;
    /// <summary>«docker» (contenedor) o «propio» (Wichinion directo con Node, sin Docker). Se recuerda entre sesiones.</summary>
    [ObservableProperty] private string _startMode = "docker";
    partial void OnStartModeChanged(string value) { _settings.StartMode = value; _settings.Save(); }
    [ObservableProperty] private string? _olderCursor;
    [ObservableProperty] private bool _loadingOlder;
    public ObservableCollection<ChatItem> Older { get; } = new();

    private bool _offline;
    /// <summary>true cuando se perdió el contacto con el servidor.</summary>
    public bool Offline
    {
        get => _offline;
        set
        {
            if (value && !_offline) PcOffDialog = true;   // aviso una sola vez por corte
            if (!value) PcOffDialog = false;
            SetProperty(ref _offline, value);
            OnPropertyChanged(nameof(ServerOn));
        }
    }

    /// <summary>Estado del interruptor del servidor: true = respondiendo.</summary>
    public bool ServerOn => Api != null && !Offline && !Waking && !Connecting;
    public bool IsCloudServer => IsCloud(ServerUrl);
    public bool HasCowork => Servers.Any(s => s.IsCowork);
    public string DefaultDirectory => _lastDirectory;

    partial void OnApiChanged(Api? value) => OnPropertyChanged(nameof(ServerOn));
    partial void OnWakingChanged(bool value) => OnPropertyChanged(nameof(ServerOn));
    partial void OnConnectingChanged(bool value) => OnPropertyChanged(nameof(ServerOn));
    partial void OnServerUrlChanged(string value) => OnPropertyChanged(nameof(IsCloudServer));
    partial void OnServersChanged(List<Server> value) => OnPropertyChanged(nameof(HasCowork));
    partial void OnNotificationsEnabledChanged(bool value) { _settings.Notifications = value; _settings.Save(); }

    private string _lastDirectory;
    private CancellationTokenSource? _events;
    private ModelInfo? _preferredModel;
    private string? _pendingText;
    private string? _firstMessage;
    private string? _pendingNewDir;
    private bool _restoring;
    private readonly HashSet<string> _alreadyTried = new();
    private readonly HashSet<string> _notified = new();

    private static bool IsCloud(string url) => url.Trim().StartsWith("https://");
    private bool IsEphemeral(string url) => IsCloud(url) || Servers.Any(s => s.Url.TrimEnd('/') == url.Trim().TrimEnd('/') && s.IsCowork);
    private static string NvKey(string url) => "nvidia:" + url.Trim().TrimEnd('/');

    // ───────── Conexión ─────────
    public async Task ConnectAsync()
    {
        var a = new Api(ServerUrl, Password, ServerUser);
        Connecting = true;
        Error = null;
        try
        {
            if (IsCloud(a.Base))
            {
                // Un servidor gratuito en la nube se duerme: la primera petición lo despierta (~1 min).
                Waking = true;
                bool alive = false;
                for (int i = 0; i < 4 && !alive; i++) alive = await a.AwakeAsync();
                Waking = false;
                if (!alive) throw new IOException("El servidor no despertó");
            }
            await a.GetAsync("/api/info");
            Api = a;
            Offline = false;
            ServerUrl = a.Base;
            var nombre = ServerName.Length > 0 ? ServerName : ServerStore.DefaultName(a.Base);
            Servers = Servers.Where(s => s.Url.TrimEnd('/') != a.Base).Append(new Server(nombre, a.Base, Password, ServerKind, ServerUser)).ToList();
            _store.Save(Servers);
            ServerName = nombre;
            _settings.LastUrl = a.Base; _settings.Save();
            Screen = AppScreen.Home;
            StartEvents();
            await EventsReadyAsync();
            _ = EnsurePantallaAsync();
            _ = LoadSessionsAsync();
            _ = CheckKeyNowAsync();
            if (_pendingNewDir is { } d) { _pendingNewDir = null; await NewSessionAsync(d); }
        }
        catch (Exception e)
        {
            _pendingNewDir = null;
            Waking = false;
            Screen = AppScreen.Connect;
            Fail(e);
        }
        finally { Connecting = false; }
    }

    public Task PickServerAsync(Server s)
    {
        ServerKind = s.Kind; ServerName = s.Name; ServerUrl = s.Url; Password = s.Password; ServerUser = s.User;
        return ConnectAsync();
    }

    /// <summary>Guarda lo que el asistente guiado reunió (dirección + contraseña) y conecta.</summary>
    public Task FinishSetupAsync(string kind, string url, string pw, string? name = null, string? user = null)
    {
        var u = url.Trim();
        if (!u.StartsWith("http")) u = "http://" + u;
        if (kind == "local" && !u.Substring(u.IndexOf("://") + 3).Contains(':')) u += ":4097";
        SetupKind = null;
        return PickServerAsync(new Server(name ?? (kind == "cowork" ? "Cowork" : "Mi PC"), u, pw.Trim(), kind, string.IsNullOrWhiteSpace(user) ? "opencode" : user.Trim()));
    }

    /// <summary>Elegir Cowork o Local al crear una sesión: cambia de servidor si hace falta y la crea al conectar.</summary>
    private static int PuertoDe(string url) => Uri.TryCreate(url.Contains("://") ? url : "http://" + url, UriKind.Absolute, out var u) ? u.Port : -1;

    public Task StartSessionAsync(string kind, string directory)
    {
        _lastDirectory = directory; _settings.Dir = directory; _settings.Save();
        // Modo «Sin Docker»: «Local» es SIEMPRE el Wichinion propio (4099), no un «Mi PC» viejo guardado (p. ej. en el 4096) que ya no existe.
        if (kind == "local" && StartMode == "propio") { _pendingNewDir = directory; return StartLocalAsync(); }
        // «Local» en modo Docker es SIEMPRE el Wichinion del contenedor (4097). Un «Mi PC» guardado con otro puerto (p. ej. el motor sin Docker, 4099,
        // de otra vez que se usó ese modo) ya no existe en este modo: antes se intentaba con él, fallaba y la app te devolvía a «Conectar».
        if (kind == "local")
        {
            Servers = Servers.Where(s => s.Kind != "local" || PuertoDe(s.Url) == LocalStack.ServerPort).ToList();
            _store.Save(Servers);
            if (Api != null && ServerKind == "local" && PuertoDe(ServerUrl) == LocalStack.ServerPort) return NewSessionAsync(directory);
            _pendingNewDir = directory;
            return StartLocalAsync();
        }
        var destino = Servers.FirstOrDefault(s => s.Kind == kind);
        if (destino == null)
        {
            _pendingNewDir = directory;
            // «Local» = Wichinion de este PC: nunca se manda a crear un servidor en Render.
            if (kind == "local") return StartLocalAsync();
            SetupKind = kind; Screen = AppScreen.Setup; return Task.CompletedTask;
        }
        if (destino.Url.TrimEnd('/') == ServerUrl.TrimEnd('/') && Api != null) return NewSessionAsync(directory);
        _pendingNewDir = directory;
        return PickServerAsync(destino);
    }

    /// <summary>
    /// Elegiste «Local» sin tener guardado un servidor local: si Wichinion de este PC ya responde, se conecta solo (con la contraseña
    /// del contenedor) y sigue con tu mensaje; si no, te lleva a «Mi PC» para encenderlo (tu mensaje queda esperando).
    /// </summary>
    /// <summary>
    /// Autoconexión del paquete (macOS): si existen WICHI_AUTOSERVER_URL y WICHI_AUTOSERVER_PASSWORD, ese servidor local pasa a ser el activo
    /// (la contraseña va al almacén seguro al conectar, nunca al JSON ni a ningún registro). Devuelve false si no están las variables.
    /// </summary>
    public bool ApplyAutoServer()
    {
        var url = (Environment.GetEnvironmentVariable("WICHI_AUTOSERVER_URL") ?? "").Trim().TrimEnd('/');
        var pw = Environment.GetEnvironmentVariable("WICHI_AUTOSERVER_PASSWORD") ?? "";
        if (url.Length == 0 || pw.Length == 0) return false;
        if (!url.StartsWith("http")) url = "http://" + url;
        var name = (Environment.GetEnvironmentVariable("WICHI_AUTOSERVER_NAME") ?? "").Trim();
        if (name.Length == 0) name = "Wichinion (este Mac)";
        // «agrega o actualiza»: si ya había uno con ese nombre (con otra dirección), se reemplaza
        Servers = Servers.Where(s => s.Name != name || s.Url.TrimEnd('/') == url).ToList();
        ServerKind = "local"; ServerName = name; ServerUrl = url; Password = pw;
        return true;
    }

    /// <summary>true si la app corre en modo paquete con su servidor autoconfigurado.</summary>
    public bool AutoServerMode => LocalStack.PackageDir != null && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WICHI_AUTOSERVER_URL"));

    private async Task StartLocalAsync()
    {
        // Paquete de Mac: sin modelo de IA instalado no hay con qué contestar. En vez de fallar al enviar, se lleva a la tarjeta «Modelo de IA»
        // (Mi Mac), donde se descarga con un clic, y el mensaje queda esperando.
        if (LocalStack.PackageDir != null)
        {
            try
            {
                if (!(await Stack.ModelStatusAsync()).Ready)
                {
                    Notice = "Primero hay que instalar el modelo de IA: pulsa «Descargar el recomendado». Cuando termine, Wichi lo enciende solo y sigue con tu mensaje.";
                    Screen = AppScreen.LocalStack;
                    return;
                }
            }
            catch { /* si no se puede consultar, se sigue como antes */ }
        }
        if (StartMode == "propio")
        {
            if (await EnsureOwnUpAsync()) { await ConnectOwnAsync(); return; }
            Notice = "Tu motor propio (sin Docker) no está encendido. Enciéndelo aquí y pulsa «Conectar a este motor»: seguiré con tu mensaje.";
            Screen = AppScreen.LocalStack;
            return;
        }
        if (AutoServerMode && ApplyAutoServer()) { await ConnectAsync(); return; }
        try
        {
            if (await Stack.IsServerUpAsync() && await Stack.ReadLocalPasswordAsync() is { Length: > 0 } pw)
            {
                await PickServerAsync(new Server("Mi PC", $"http://localhost:{LocalStack.ServerPort}", pw, "local"));
                return;
            }
        }
        catch { }
        Notice = "Tu Wichinion local no está encendido. Enciéndelo aquí (Docker y Wichinion) y pulsa «Conectar a Mi PC»: seguiré con tu mensaje. Si no usas Docker, cambia a «Sin Docker» en esta pantalla.";
        Screen = AppScreen.LocalStack;
    }

    /// <summary>Desde el inicio: crea una sesión en el modo elegido y envía el primer mensaje.</summary>
    public Task StartWithAsync(string kind, string text)
    {
        var t = text.Trim();
        if (t.Length == 0) { if (Attachments.Count == 0) return Task.CompletedTask; t = "Mira el archivo adjunto."; }
        _firstMessage = t;
        return StartSessionAsync(kind, DefaultDirectory);
    }

    public bool HandleLink(string text)
    {
        var s = ServerStore.ParseLink(text);
        if (s == null) return false;
        _ = PickServerAsync(s);
        return true;
    }

    public void ForgetServer(Server s)
    {
        Backup.DeleteAll(s.Url);
        _secrets.Remove(NvKey(s.Url));
        _store.Forget(s);
        Servers = Servers.Where(x => x.Url != s.Url).ToList();
        _store.Save(Servers);
    }

    public void Disconnect()
    {
        _events?.Cancel();
        Api = null;
        Sessions = new();
        Items.Clear();
        Current = null;
        Screen = Servers.Count == 0 ? AppScreen.Setup : AppScreen.Connect;
    }

    /// <summary>Interruptor «Encender»: despierta el servidor Cowork (o el actual si es de la nube) y conecta.</summary>
    public async Task WakeAsync()
    {
        if (Waking || Connecting) return;
        PcOffDialog = false;
        var c = Servers.FirstOrDefault(s => s.IsCowork);
        if (Api == null || (c != null && c.Url.TrimEnd('/') != ServerUrl.TrimEnd('/')))
        {
            if (c != null) { await PickServerAsync(c); return; }
            await ConnectAsync();
            return;
        }
        var a = Api;
        Waking = true;
        for (int i = 0; i < 4; i++) if (await a.AwakeAsync()) break;
        Waking = false;
        await OnForegroundAsync();
    }

    private readonly SemaphoreSlim _ownGate = new(1, 1);
    /// <summary>En modo «Sin Docker»: si el Wichinion propio no responde, lo enciende solo. true = responde.</summary>
    public async Task<bool> EnsureOwnUpAsync()
    {
        await _ownGate.WaitAsync();
        try
        {
            var st = await Own.CheckAsync();
            if (st.ServerUp) return true;
            if (!st.MotorFound || !st.NodeOk) return false;
            Notice = "Encendiendo Wichinion (este PC)…";
            await Own.StartServerAsync();
            var up = (await Own.CheckAsync()).ServerUp;
            if (up) Notice = null;
            return up;
        }
        catch { return false; }
        finally { _ownGate.Release(); }
    }

    public async Task OnForegroundAsync()
    {
        if (Api != null && StartMode == "propio" && Offline && await EnsureOwnUpAsync()) { Offline = false; }
        if (Api == null) return;
        if (NeedsKey == null) _ = CheckKeyNowAsync();
        StartEvents();
        if (Current != null) await RefreshChatAsync(Current.Id); else await LoadSessionsAsync();
    }

    private void Fail(Exception e)
    {
        if (e is not ApiError && (e is IOException or HttpRequestException or TaskCanceledException))
        {
            Offline = true;
            if (Screen == AppScreen.Connect)
                Error = $"No se pudo conectar a {ServerUrl}. ¿El servidor está encendido, la dirección es correcta y estás en la misma red (si es local)?";
            return;
        }
        Error = e.Message;
    }

    /// <summary>
    /// El motor de Docker solo conoce el escritorio virtual (VM) si el contenedor se creó DESPUÉS de que existiera el token de la VM. Si no (contenedor viejo),
    /// Wichi contesta «no puedo usar la VM». Al conectar al motor local de Docker, si la VM tiene token y el motor no la conoce, se la damos de alta (se guarda en el motor).
    /// </summary>
    private async Task EnsurePantallaAsync()
    {
        try
        {
            var a = Api;
            if (OperatingSystem.IsMacOS()) return;   // en el Mac, el motor corre sin Docker y las VM se manejan con stack/vm-pantalla.sh (OrbStack)
            if (a == null || ServerKind != "local" || PuertoDe(a.Base) != LocalStack.ServerPort || LocalStack.PantallaToken() is not { } tk) return;
            var lista = (await a.GetAsync("/api/mcp"))?["data"] as JsonArray;
            if (lista != null && lista.Objects().Any(o => o.Str("name") == "pantalla")) return;
            var cfg = new JsonObject { ["type"] = "remote", ["url"] = $"http://host.docker.internal:{LocalStack.PantallaPort}/mcp", ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + tk }, ["sandbox"] = true, ["alwaysOn"] = true };
            await a.CallAsync("PUT", "/api/experimental/mcp/pantalla", new JsonObject { ["config"] = cfg });
            await a.PostAsync("/api/experimental/mcp/pantalla/connect");
        }
        catch { /* sin VM o servidor sin esa ruta: no pasa nada */ }
    }

    // Se completa cuando el canal de eventos en vivo ya está abierto: si se envía un mensaje antes, la respuesta no aparece (los eventos no se repiten).
    private TaskCompletionSource _eventsReady = new();
    private async Task EventsReadyAsync(int ms = 4000) { var t = _eventsReady.Task; await Task.WhenAny(t, Task.Delay(ms)); }

    private void StartEvents()
    {
        _eventsReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _events?.Cancel();
        var a = Api;
        if (a == null) return;
        var cts = new CancellationTokenSource();
        _events = cts;
        _ = EventLoopAsync(a, cts.Token);
    }

    private async Task EventLoopAsync(Api a, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && ReferenceEquals(Api, a))
        {
            try
            {
                await foreach (var ev in a.EventsAsync(() => _eventsReady.TrySetResult(), ct)) { if (Offline) Offline = false; HandleEvent(ev); }
            }
            catch (OperationCanceledException) { return; }
            catch { }
            if (ct.IsCancellationRequested || !ReferenceEquals(Api, a)) return;
            Offline = true;
            try { await Task.Delay(IsCloud(a.Base) ? 20_000 : 3_000, ct); } catch (OperationCanceledException) { return; }
            // tras un corte, se recupera el estado por si se perdieron eventos
            if (Current != null) await RefreshChatAsync(Current.Id);
        }
    }

    // ───────── Sesiones ─────────
    public async Task LoadSessionsAsync()
    {
        var a = Api;
        if (a == null) return;
        LoadingSessions = true;
        try
        {
            var r = await a.GetAsync("/api/session?limit=200&order=desc");
            var todas = r.Arr("data").Objects().Select(ParseSession).ToList();
            _todas = todas;
            Sessions = todas.Where(s => !s.Archived).ToList();
            Offline = false;
            _ = ScanUsageAsync(todas);
            await LoadAllPendingAsync();
            if (Commands.Count == 0) await LoadCommandsAsync(_lastDirectory.Length > 0 ? _lastDirectory : "/workspace");
            // Servidor gratuito reiniciado: vuelven las conversaciones que la app tenía copiadas.
            if (await RestoreMissingAsync(a, todas.Select(s => s.Id).ToHashSet()) > 0)
            {
                var r2 = await a.GetAsync("/api/session?limit=200&order=desc");
                Sessions = r2.Arr("data").Objects().Select(ParseSession).Where(s => !s.Archived).ToList();
            }
        }
        catch (Exception e) { Fail(e); }
        finally { LoadingSessions = false; }
    }

    private static SessionInfo ParseSession(JsonObject o)
    {
        var m = o.Obj("model");
        return new SessionInfo(
            o.Str("id"),
            o.Str("title").Length > 0 ? o.Str("title") : "Sin título",
            o.Obj("time").Long("updated"),
            o.Obj("location").Str("directory"),
            m != null ? m.Str("providerID") + "/" + m.Str("id") : "",
            o.Bool("archived") || (o.Obj("time")?.ContainsKey("archived") == true),
            o.Obj("fork").Str("sessionID"),
            o.Obj("fork").Obj("boundary").Str("messageID"),
            o.Obj("fork").Obj("boundary").Str("type"),
            o.Obj("revert").Str("messageID"),
            o.Obj("revert").Arr("files").Count,
            o.Obj("time").Long("created"),
            o.Str("agent"),
            o.Str("modo"),
            o.Bool("equipo"),
            o.Str("parentID"),
            o.Str("equipoNombre"));
    }

    // ───────── Ramas: editar un mensaje, revertir, cambiar de rama ─────────
    private List<SessionInfo> _todas = new();

    /// <summary>La conversación original y todas sus ramas (ediciones y reversiones), la original primero. Vacío si no tiene ramas.</summary>
    public IReadOnlyList<SessionInfo> BranchFamily()
    {
        if (Current == null) return Array.Empty<SessionInfo>();
        var byId = _todas.ToDictionary(x => x.Id);
        byId[Current.Id] = Current;
        var root = Current; var guard = 0;
        while (root.ForkOf.Length > 0 && byId.TryGetValue(root.ForkOf, out var up) && guard++ < 50) root = up;
        var res = new List<SessionInfo>(); var seen = new HashSet<string>();
        void Walk(SessionInfo x)
        {
            if (!seen.Add(x.Id)) return;
            res.Add(x);
            foreach (var c in byId.Values.Where(v => v.ForkOf == x.Id).OrderBy(v => v.Created)) Walk(c);
        }
        Walk(root);
        return res.Count > 1 ? res : Array.Empty<SessionInfo>();
    }

    /// <summary>Las ramas que nacieron de este mensaje (por ejemplo, sus ediciones).</summary>
    public IReadOnlyList<SessionInfo> BranchesAt(string messageId) =>
        Current == null || messageId.Length == 0 ? Array.Empty<SessionInfo>()
            : _todas.Where(x => x.ForkOf == Current.Id && x.ForkMsg == messageId && x.ForkType == "before").OrderBy(x => x.Created).ToList();

    public Task SwitchBranchAsync(SessionInfo s) => OpenSessionAsync(s);

    private async Task<SessionInfo> ForkAsync(Api a, string sessionId, string? beforeMessage, string title)
    {
        var body = new JsonObject { ["before"] = beforeMessage };
        var r = await a.PostAsync($"/api/session/{sessionId}/fork", body);
        var ns = ParseSession(r.Obj("data") ?? throw new InvalidOperationException("El servidor no devolvió la rama."));
        try { await a.PatchAsync("/api/session/" + ns.Id, new JsonObject { ["title"] = title }); ns = ns with { Title = title }; } catch { }
        return ns;
    }

    /// <summary>Editar un mensaje tuyo: la conversación se bifurca justo antes de él (la original queda como otra rama) y se envía el texto nuevo en la rama nueva.</summary>
    public async Task EditMessageAsync(UserItem msg, string newText)
    {
        var a = Api; var s = Current;
        var t = newText.Trim();
        if (a == null || s == null || t.Length == 0 || msg.Key.StartsWith("local:")) return;
        try
        {
            var ns = await ForkAsync(a, s.Id, msg.Key, $"{s.Title} · edición");
            await LoadSessionsAsync();
            await OpenSessionAsync(ns);
            await SendAsync(t);
        }
        catch (Exception e) { Items.Add(new NoteItem { Key = "err:" + Environment.TickCount64, Text = "No se pudo editar el mensaje: " + (e is ApiError { Code: 404 } ? "este servidor no sabe crear ramas (actualiza Wichinion)." : e.Message) }); }
    }

    /// <summary>Prepara revertir la conversación hasta ANTES de este mensaje. Devuelve cuántos archivos deshará (0 si no cambió ninguno). No aplica nada todavía.</summary>
    public async Task<int> StageRevertAsync(UserItem msg)
    {
        var a = Api; var s = Current;
        if (a == null || s == null || msg.Key.StartsWith("local:")) throw new InvalidOperationException("Este mensaje aún no está guardado en el servidor.");
        try
        {
            var r = await a.PostAsync($"/api/session/{s.Id}/revert/stage", new JsonObject { ["messageID"] = msg.Key, ["files"] = true });
            await RefreshChatAsync(s.Id);
            return r.Obj("data").Arr("files").Count;
        }
        catch (ApiError e) when (e.Code == 404) { throw new InvalidOperationException("Este servidor no sabe revertir (actualiza Wichinion)."); }
    }

    /// <summary>Aplica la reversión preparada. Con keepBranch, antes se guarda la conversación tal como estaba como otra rama, para poder volver a ella.</summary>
    public async Task CommitRevertAsync(bool keepBranch)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try
        {
            if (keepBranch) await ForkAsync(a, s.Id, null, $"{s.Title} · antes de revertir");
            await a.PostAsync($"/api/session/{s.Id}/revert/commit");
            await LoadSessionsAsync();
            await RefreshChatAsync(s.Id);
        }
        catch (Exception e) { Items.Add(new NoteItem { Key = "err:" + Environment.TickCount64, Text = "No se pudo revertir: " + e.Message }); }
    }

    /// <summary>Descarta la reversión preparada sin cambiar nada.</summary>
    public async Task ClearRevertAsync()
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try { await a.DeleteAsync($"/api/session/{s.Id}/revert"); await RefreshChatAsync(s.Id); }
        catch (Exception e) { Fail(e); }
    }

    public async Task NewSessionAsync(string directory)
    {
        var a = Api;
        if (a == null) return;
        _lastDirectory = directory; _settings.Dir = directory; _settings.Save();
        try
        {
            var body = new JsonObject { ["location"] = new JsonObject { ["directory"] = directory } };
            if (_preferredModel != null && NeedsKey == false)
                body["model"] = new JsonObject { ["id"] = _preferredModel.Id, ["providerID"] = _preferredModel.ProviderId };
            var r = await a.PostAsync("/api/session", body);
            if (r.Obj("data") is not { } d) return;
            var s = ParseSession(d);
            await OpenSessionAsync(s);
            _ = LoadSessionsAsync();
            if (_firstMessage is { } m) { _firstMessage = null; await SendAsync(m); }
        }
        catch (Exception e) { Fail(e); }
    }

    public async Task RenameSessionAsync(string id, string title)
    {
        var a = Api; var nuevo = title.Trim();
        if (a == null || nuevo.Length == 0) return;
        try
        {
            await a.PatchAsync("/api/session/" + id, new JsonObject { ["title"] = nuevo });
            Sessions = Sessions.Select(s => s.Id == id ? s with { Title = nuevo } : s).ToList();
            if (Current?.Id == id) Current = Current with { Title = nuevo };
        }
        catch (Exception e) { Fail(e); }
    }

    public async Task ArchiveSessionAsync(string id)
    {
        var a = Api;
        if (a == null) return;
        try
        {
            await a.PatchAsync("/api/session/" + id, new JsonObject { ["archived"] = true });
            Sessions = Sessions.Where(s => s.Id != id).ToList();
            if (Current?.Id == id) NewChat();
        }
        catch (Exception e) { Fail(e); }
    }

    public async Task DeleteSessionAsync(string id)
    {
        var a = Api;
        if (a == null) return;
        try
        {
            await a.DeleteAsync("/api/session/" + id);
            Sessions = Sessions.Where(s => s.Id != id).ToList();
            Backup.Delete(a.Base, id);
            if (Current?.Id == id) NewChat();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Copia la conversación en este equipo (solo servidores en la nube, que pueden perder sus datos).</summary>
    public async Task BackupSessionAsync(string id)
    {
        var a = Api;
        if (a == null || !IsEphemeral(a.Base) || id.Length == 0) return;
        try
        {
            await Task.Delay(900); // deja que el servidor termine de guardar
            var d = (await a.GetAsync($"/api/experimental/session/{id}/export")).Obj("data");
            if (d == null) return;
            var json = d.ToJsonString();
            await Task.Run(() => Backup.Save(a.Base, id, json));
        }
        catch { }
    }

    /// <summary>Devuelve al servidor las conversaciones que la app tiene copiadas y él ya no conoce.</summary>
    private async Task<int> RestoreMissingAsync(Api a, HashSet<string> onServer)
    {
        if (!IsEphemeral(a.Base) || _restoring) return 0;
        var faltan = Backup.List(a.Base).Where(kv => !onServer.Contains(kv.Key) && !_alreadyTried.Contains(kv.Key)).ToList();
        if (faltan.Count == 0) return 0;
        _restoring = true;
        int n = 0;
        try
        {
            foreach (var (id, file) in faltan)
            {
                _alreadyTried.Add(id);
                try
                {
                    var json = await File.ReadAllTextAsync(file);
                    await a.PostAsync("/api/experimental/session/import", JsonNode.Parse(json));
                    n++;
                }
                catch { }
            }
        }
        finally { _restoring = false; }
        if (n > 0) RestoredChats += n;
        return n;
    }

    // ───────── Chat ─────────
    public async Task OpenSessionAsync(SessionInfo s)
    {
        Current = s;
        Items.Clear(); Older.Clear(); OlderCursor = null;
        Busy = false; TokensLine = "";
        Screen = AppScreen.Chat;
        var a = Api;
        if (a != null && IsEphemeral(a.Base) && !Backup.Exists(a.Base, s.Id)) _ = BackupSessionAsync(s.Id);
        _ = LoadPendingAsync(s.Id);
        _ = LoadCommandsAsync(s.Directory);
        await RefreshChatAsync(s.Id);
    }

    /// <summary>«Nueva conversación»: vuelve al inicio para escribir una nueva.</summary>
    public void NewChat()
    {
        if (Current != null) _ = BackupSessionAsync(Current.Id);
        Current = null;
        Items.Clear();
        Screen = AppScreen.Home;
    }

    public void OpenHistory() => Screen = AppScreen.History;
    public void OpenLocalStack() => Screen = AppScreen.LocalStack;
    public Task RescanUsageAsync() { Usage.ResetScanned(); return ScanUsageAsync(Sessions); }
    // ───────── Cuenta de Wichi (nombre + contraseña = usuario y contraseña de Wichinion) ─────────
    private AccountInfo? _account;
    public AccountInfo? Account => _account;
    public bool HasAccount => _account != null;
    [ObservableProperty] private string? _accountError;

    /// <summary>Crea la cuenta (con repetir contraseña) y pasa a «¿Local o Cloud?».</summary>
    public bool CreateAccount(string name, string password, string repeat)
    {
        var err = AccountStore.Validate(name, password, repeat);
        if (err != null) { AccountError = err; return false; }
        SetAccount(new AccountInfo(name.Trim(), password)); return true;
    }

    /// <summary>Iniciar sesión: solo nombre y contraseña. Si ya hay una cuenta en este equipo, deben coincidir; si no (equipo nuevo), se usan como las credenciales de tu Wichinion.</summary>
    public bool SignIn(string name, string password)
    {
        var err = AccountStore.Validate(name, password);
        if (err != null) { AccountError = err; return false; }
        if (_account != null && (_account.Name != name.Trim() || !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(_account.Password), System.Text.Encoding.UTF8.GetBytes(password))))
        { AccountError = "El nombre o la contraseña no coinciden con la cuenta de este equipo."; return false; }
        SetAccount(new AccountInfo(name.Trim(), password)); return true;
    }

    private void SetAccount(AccountInfo a)
    {
        _accounts.Save(a); _account = a; AccountError = null;
        OnPropertyChanged(nameof(Account)); OnPropertyChanged(nameof(HasAccount));
        Screen = Servers.Count == 0 ? AppScreen.Mode : AppScreen.Home;
        // Modo «Sin Docker»: el nombre y la contraseña de la cuenta son el usuario y la clave del Wichinion propio. Si ya estaba encendido con otras, se reinicia con las nuevas.
        if (StartMode == "propio" && Own.MotorDir != null)
        {
            Api = null;
            var o = Own.AsServer(); ServerName = o.Name; ServerUrl = o.Url; Password = o.Password; ServerKind = o.Kind; ServerUser = o.User;
            _ = Task.Run(async () => { try { await Own.StopServerAsync(); } catch { } await EnsureOwnUpAsync(); });
        }
    }

    /// <summary>Cierra la sesión: olvida la cuenta de este equipo (no borra tus servidores ni tus notas).</summary>
    public void SignOut()
    {
        _accounts.Clear(); _account = null;
        OnPropertyChanged(nameof(Account)); OnPropertyChanged(nameof(HasAccount));
        Disconnect();
        Screen = AppScreen.Account;
    }

    /// <summary>«¿En qué modo comenzarás?»: Local prende Wichinion en este PC (sin Docker); Cloud guía para crear el servidor en la nube.</summary>
    public void ChooseMode(string mode) => Screen = mode == "local" ? AppScreen.LocalChoice : AppScreen.CloudChoice;

    /// <summary>Local → «¿Docker o Sin Docker?»: guarda la elección y lleva a «Mi PC».</summary>
    public void ChooseLocalKind(string kind)
    {
        StartMode = kind == "docker" ? "docker" : "propio";
        Screen = AppScreen.LocalStack;
        Notice = kind == "docker" ? "Modo Docker: enciende Docker y el contenedor, y pulsa «Conectar a Mi PC»." : "Modo Sin Docker: enciende Wichinion y pulsa «Conectar a este motor».";
    }

    /// <summary>Cloud → «Render» (asistente de siempre) o «Configurar VPS propio» (guía paso a paso).</summary>
    public void ChooseCloudHost(string host)
    {
        if (host == "vps") { Screen = AppScreen.Vps; return; }
        SetupKind = "cowork"; Screen = AppScreen.Setup;
    }

    // ───────── Base de conocimiento (bóveda tipo Obsidian) ─────────
    public Vault? CurrentVault { get; private set; }
    public event Action? VaultChanged;
    public IReadOnlyList<string> VaultList => _settings.Vaults;
    public bool VaultAgentAccess => _settings.VaultAgent && CurrentVault != null;

    public void OpenVault() { EnsureVaultLoaded(); Screen = AppScreen.Vault; }

    private void EnsureVaultLoaded()
    {
        if (CurrentVault != null || _settings.ActiveVault.Length == 0) return;
        try { CurrentVault = Vault.Open(_settings.ActiveVault); } catch { _settings.ActiveVault = ""; _settings.VaultAgent = false; _settings.Save(); }
    }

    /// <summary>Activa una bóveda ya existente (carpeta con notas Markdown; con o sin «.obsidian»). No modifica nada de ella.</summary>
    public void UseVault(string path)
    {
        var v = Vault.Open(path);
        if (!_settings.Vaults.Any(x => x.Equals(v.Root, StringComparison.OrdinalIgnoreCase))) _settings.Vaults.Add(v.Root);
        if (!_settings.ActiveVault.Equals(v.Root, StringComparison.OrdinalIgnoreCase)) _settings.VaultAgent = false;   // el acceso del agente es por bóveda y se vuelve a pedir
        _settings.ActiveVault = v.Root; _settings.Save();
        CurrentVault = v; VaultChanged?.Invoke();
    }

    /// <summary>Quita la bóveda de la lista de la app. NO borra ningún archivo.</summary>
    public void ForgetVault(string path)
    {
        _settings.Vaults.RemoveAll(x => x.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (_settings.ActiveVault.Equals(path, StringComparison.OrdinalIgnoreCase)) { _settings.ActiveVault = ""; _settings.VaultAgent = false; CurrentVault = null; }
        _settings.Save(); VaultChanged?.Invoke();
    }

    public void CloseVault() { _settings.ActiveVault = ""; _settings.VaultAgent = false; _settings.Save(); CurrentVault = null; VaultChanged?.Invoke(); }

    /// <summary>Da o quita al agente el acceso a la bóveda activa. Dar acceso escribe AGENTS.md y comandos en la bóveda (solo si el usuario lo confirmó en pantalla).</summary>
    public void SetVaultAgent(bool on)
    {
        if (CurrentVault == null) return;
        if (on) VaultAgent.Install(CurrentVault.Root); else VaultAgent.Remove(CurrentVault.Root);
        _settings.VaultAgent = on; _settings.Save();
        VaultChanged?.Invoke();
    }

    // ───────── Proyectos (la base para retomar el trabajo) ─────────
    public JsonObject? ProyectosInfo { get; private set; }
    public void OpenProyectos() { Screen = AppScreen.Proyectos; _ = LoadProyectosAsync(); }
    public async Task LoadProyectosAsync()
    {
        var a = Api;
        if (a == null) return;
        try { ProyectosInfo = (await a.GetAsync("/api/wichi/proyectos"))?["data"] as JsonObject; } catch { ProyectosInfo = null; }
        OnPropertyChanged(nameof(ProyectosInfo));
    }
    public async Task<JsonObject?> ProyectoDetalleAsync(string nombre)
    {
        var a = Api;
        if (a == null) return null;
        try { return (await a.GetAsync("/api/wichi/proyectos/" + Uri.EscapeDataString(nombre)))?["data"] as JsonObject; } catch { return null; }
    }
    public async Task<string> CrearProyectoAsync(string nombre, string objetivo, string carpeta)
    {
        var a = Api;
        if (a == null) return "Sin conexión con el servidor.";
        try { var r = await a.CallAsync("POST", "/api/wichi/proyectos", new JsonObject { ["nombre"] = nombre, ["objetivo"] = objetivo, ["carpeta"] = carpeta }); return r?["data"]?["mensaje"]?.ToString() ?? "Creado."; }
        catch (Exception e) { return "No se pudo crear: " + e.Message; }
    }
    public async Task<string> DeshacerBaseAsync()
    {
        var a = Api;
        if (a == null) return "Sin conexión con el servidor.";
        try { var r = await a.CallAsync("POST", "/api/wichi/proyectos/deshacer", new JsonObject()); return r?["data"]?["mensaje"]?.ToString() ?? "Deshecho."; }
        catch (Exception e) { return "No se pudo deshacer: " + e.Message; }
    }

    public void OpenUsage() { Screen = AppScreen.Usage; _ = ScanUsageAsync(Sessions); }

    /// <summary>Anota en el libro el consumo de las conversaciones que cambiaron (en segundo plano).</summary>
    public async Task ScanUsageAsync(IEnumerable<SessionInfo> sessions, string? onlyId = null)
    {
        var a = Api; if (a == null) return;
        var name = ServerName.Length > 0 ? ServerName : ServerStore.DefaultName(a.Base);
        try { await Usage.ScanAsync(a, name, sessions, onlyId); } catch { }
    }

    /// <summary>Conecta con Wichinion de este PC en Docker (http://localhost:4097), leyendo su contraseña del contenedor.</summary>
    /// <summary>Conecta con el motor propio (Wichinion sin Docker en 127.0.0.1:4099).</summary>
    public Task ConnectOwnAsync() => PickServerAsync(Own.AsServer());

    public async Task ConnectLocalAsync()
    {
        if (AutoServerMode && ApplyAutoServer()) { await ConnectAsync(); return; }
        if (StartMode == "propio") { await ConnectOwnAsync(); return; }
        var pw = await Stack.ReadLocalPasswordAsync();
        if (string.IsNullOrEmpty(pw)) { Error = "No encuentro la contraseña de Wichinion local. ¿Está creado el contenedor?"; return; }
        await PickServerAsync(new Server("Mi PC", $"http://localhost:{LocalStack.ServerPort}", pw, "local"));
    }
    /// <summary>Sección que debe mostrar la pantalla de Ajustes («cuenta», «agentes», «atajos»…). null = la última o la primera.</summary>
    [ObservableProperty] private string? _settingsSection;
    public void OpenSettings(string? section = null) { KeyMsg = null; SettingsSection = null; SettingsSection = section; Screen = AppScreen.Settings; }

    /// <summary>Tamaño de la interfaz: 0,85 a 1,5 (la ventana principal lo aplica).</summary>
    [ObservableProperty] private double _uiScale = 1.0;
    partial void OnUiScaleChanged(double value) { _settings.UiScale = Math.Clamp(value, 0.8, 1.6); _settings.Save(); }
    public void CloseSettings() => Screen = Current != null ? AppScreen.Chat : AppScreen.Home;

    private void ParseMessages(JsonArray arr, List<ChatItem> output, bool updateTokens)
    {
        foreach (var m in arr.Objects())
        {
            switch (m.Str("type"))
            {
                case "user":
                    output.Add(new UserItem
                    {
                        Key = m.Str("id"),
                        Text = m.Str("text"),
                        // Los archivos de texto viajan dentro del mensaje, marcados «[Archivo adjunto: nombre]»: al recargar se vuelven a mostrar como adjuntos.
                        Files = m.Arr("files").Objects().Select(f => f.Str("name").Length > 0 ? f.Str("name") : "archivo")
                            .Concat(Regex.Matches(m.Str("text"), @"\[Archivo adjunto: ([^\]\n]+)\]").Select(x => x.Groups[1].Value)).ToList(),
                    });
                    break;
                case "assistant":
                    var content = m.Arr("content");
                    for (int i = 0; i < content.Count; i++)
                    {
                        if (content[i] is not JsonObject p) continue;
                        var key = m.Str("id") + ":" + i;
                        var t = p.Str("type");
                        if (t == "text") output.Add(new TextItem { Key = key, Text = p.Str("text") });
                        else if (t == "reasoning") output.Add(new ReasoningItem { Key = key, Text = p.Str("text") });
                        else output.Add(new ToolItem { Key = key, Name = ToolName(p, t), Status = ToolStatus(p), Detail = ToolDetail(p), Summary = Summarize(p.Obj("state").Obj("input")) });
                    }
                    var tk = m.Obj("tokens");
                    if (updateTokens && tk != null) TokensLine = $"tokens: {tk.Long("input")} entrada · {tk.Long("output")} salida";
                    break;
                case "idle":
                    if (m.Str("outcome") == "failed")
                    {
                        var err = m.Obj("error");
                        var msg = err.Str("message");
                        output.Add(new NoteItem { Key = m.Str("id"), Text = msg.Length > 0 ? "La ejecución terminó con error: " + msg : "La ejecución terminó con error." });
                    }
                    break;
            }
        }
    }

    private static JsonArray Reversed(JsonArray a)
    {
        var o = new JsonArray();
        for (int i = a.Count - 1; i >= 0; i--) o.Add(a[i]?.DeepClone());
        return o;
    }

    public async Task RefreshChatAsync(string id)
    {
        var a = Api;
        if (a == null) return;
        try
        {
            // Los más NUEVOS primero (si no, en sesiones largas se verían los más antiguos).
            var r = await a.GetAsync($"/api/session/{id}/message?order=desc&limit=100");
            var list = new List<ChatItem>();
            ParseMessages(Reversed(r.Arr("data")), list, true);
            if (Current?.Id == id)
            {
                Items.Clear();
                foreach (var i in list) Items.Add(i);
                if (_pendingText is { } p) Items.Add(new UserItem { Key = "local:retenido", Text = p });
                Older.Clear();
                OlderCursor = r.Arr("data").Count >= 100 ? r.Obj("cursor").Str("next").NullIfEmpty() : null;
            }
            var sess = (await a.GetAsync("/api/session/" + id)).Obj("data");
            if (sess != null && Current?.Id == id)
            {
                Current = ParseSession(sess);
                var st = sess.Obj("tokens");
                if (st != null && (st.Long("input") + st.Long("output")) > 0)
                    TokensLine = $"Esta conversación: {UsageLedger.Fmt(st.Long("input"))} de entrada · {UsageLedger.Fmt(st.Long("output"))} de salida";
            }
            Offline = false;
        }
        catch (Exception e) { Fail(e); }
    }

    public async Task LoadOlderAsync()
    {
        var a = Api;
        if (a == null || Current == null || OlderCursor == null || LoadingOlder) return;
        var id = Current.Id; var c = OlderCursor;
        LoadingOlder = true;
        try
        {
            // Con cursor no se pasa «order»: el cursor ya lleva la dirección.
            var r = await a.GetAsync($"/api/session/{id}/message?limit=100&cursor=" + Api.Enc(c));
            var list = new List<ChatItem>();
            ParseMessages(Reversed(r.Arr("data")), list, false);
            if (Current?.Id == id)
            {
                for (int i = list.Count - 1; i >= 0; i--) Older.Insert(0, list[i]);
                OlderCursor = r.Arr("data").Count >= 100 ? r.Obj("cursor").Str("next").NullIfEmpty() : null;
            }
        }
        catch (Exception e) { Fail(e); }
        finally { LoadingOlder = false; }
    }

    private static string ToolName(JsonObject p, string fallback)
    {
        foreach (var k in new[] { "name", "tool", "toolName", "title" }) { var v = p.Str(k); if (v.Length > 0) return v; }
        return fallback;
    }

    private static string ToolStatus(JsonObject p)
    {
        foreach (var k in new[] { "status", "state", "outcome" })
        {
            var v = p[k];
            if (v is JsonValue jv && jv.TryGetValue<string>(out var s) && s.Length > 0) return s;
            if (v is JsonObject o) { var st = o.Str("status"); if (st.Length > 0) return st; }
        }
        return "";
    }

    /// <summary>Una línea corta de lo que hace la herramienta (comando, archivo, patrón…).</summary>
    private static string Summarize(JsonObject? input)
    {
        if (input == null) return "";
        foreach (var k in new[] { "command", "filePath", "path", "file", "pattern", "url", "query", "description", "prompt" })
        {
            var v = input.Str(k);
            if (v.Length > 0) return Short(v, 90);
        }
        foreach (var kv in input)
        {
            var v = kv.Value is JsonValue jv && jv.TryGetValue<string>(out var s) ? s : "";
            if (v.Length > 0) return Short(v, 90);
        }
        return "";
    }

    private static string Short(string s, int n) { s = s.Replace("\n", " "); return s.Length <= n ? s : s[..n]; }

    private static string ToolDetail(JsonObject p)
    {
        var st = p.Obj("state");
        var sb = new System.Text.StringBuilder();
        if (st.Obj("input") is { } inp) sb.Append(Cut(inp.Pretty(), 900));
        foreach (var c in st.Arr("content").Objects()) if (c.Str("type") == "text") sb.Append("\n\n").Append(Cut(c.Str("text"), 1200));
        var r = sb.ToString();
        return r.Length > 0 ? r : Cut(p.ToJsonString(), 1500);
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s[..n];

    // ───────── Permisos ─────────
    public async Task LoadAllPendingAsync()
    {
        var a = Api;
        if (a == null) return;
        var dirs = Sessions.Select(s => s.Directory).Concat(new[] { DefaultDirectory, "/workspace" }).Where(d => d.Length > 0).Distinct().Take(6).ToList();
        foreach (var d in dirs)
        {
            try
            {
                var r = await a.GetAsync("/api/permission/request?" + Api.LocationQuery(d));
                foreach (var o in r.Arr("data").Objects()) AddPermission(o);
            }
            catch { }
        }
    }

    public string SessionTitle(string id) =>
        Sessions.FirstOrDefault(s => s.Id == id)?.Title ?? (Current?.Id == id ? Current.Title : id[..Math.Min(14, id.Length)]);

    private async Task LoadPendingAsync(string id)
    {
        var a = Api;
        if (a == null) return;
        try { foreach (var o in (await a.GetAsync($"/api/session/{id}/permission")).Arr("data").Objects()) AddPermission(o); } catch { }
    }

    public async Task ReplyPermissionAsync(PermissionReq p, string decision)
    {
        var a = Api;
        if (a == null) return;
        var old = Permissions.FirstOrDefault(x => x.Id == p.Id);
        if (old != null) Permissions.Remove(old);
        try { await a.PostAsync($"/api/session/{p.SessionId}/permission/{p.Id}/reply", new JsonObject { ["decision"] = decision }); }
        catch (Exception e) { Fail(e); }
    }

    private void AddPermission(JsonObject o)
    {
        var id = o.Str("id");
        if (id.Length == 0 || Permissions.Any(p => p.Id == id)) return;
        var res = o.Arr("resources").Select(r => r?.ToString() ?? "").ToList();
        var req = new PermissionReq(id, o.Str("sessionID"), o.Str("action"), res, o.Str("message"));
        Permissions.Add(req);
        Alert("El agente pide permiso", $"{SessionTitle(req.SessionId)}: {req.Action}", "perm:" + id);
    }

    // ───────── Comandos / modelos ─────────
    private async Task LoadCommandsAsync(string directory)
    {
        var a = Api;
        if (a == null) return;
        try
        {
            var r = await a.GetAsync("/api/command?" + Api.LocationQuery(directory.Length > 0 ? directory : "/workspace"));
            Commands = r.Arr("data").Objects().Select(o => (o.Str("name"), o.Str("description"))).ToList();
        }
        catch { }
    }

    public async Task LoadModelsAsync()
    {
        if (Api == null || Models.Count > 0) return;
        try { await FetchModelsAsync(); } catch (Exception e) { Fail(e); }
    }

    private async Task FetchModelsAsync()
    {
        var a = Api;
        if (a == null) return;
        // Solo proveedores realmente activos. NVIDIA cuenta como activo si el servidor ya tiene su clave,
        // aunque figure como «auto» (el servidor lo deja así).
        var provs = (await a.GetAsync("/api/provider")).Arr("data").Objects()
            .Select(o => (id: o.Str("id"), on: o.Str("activation") == "enabled" || (o.Str("id") == "nvidia" && NeedsKey == false)))
            .Where(x => x.on).Select(x => x.id).ToHashSet();
        var r = await a.GetAsync("/api/model?types=chat");
        Models = r.Arr("data").Objects()
            .Where(o => o.Bool("enabled", true) && (provs.Count == 0 || provs.Contains(o.Str("providerID"))))
            .Select(o => new ModelInfo(o.Str("id"), o.Str("providerID"), o.Str("name")))
            .OrderBy(m => m.ProviderId == "nvidia" ? 0 : 1).ToList();
        var nv = Models.Where(m => m.ProviderId == "nvidia").ToList();
        _preferredModel = nv.FirstOrDefault(m => m.Id.Contains("lightning")) ?? nv.FirstOrDefault(m => m.Id.Contains("nemotron")) ?? nv.FirstOrDefault();
    }

    // ───────── Agentes (de la cuenta) ─────────
    /// <summary>Los agentes disponibles (de fábrica + los de tu perfil) y cuál es el activo por defecto. Los internos (subagentes) no se listan.</summary>
    public async Task<(List<AgentOption> List, string Active)> LoadAgentsAsync()
    {
        var res = new List<AgentOption>(); var active = "wichi";
        var a = Api; if (a == null) return (res, active);
        try
        {
            var d = (await a.GetAsync("/api/wichi/perfil"))?["data"];
            var p = d?["perfil"] as JsonObject;
            active = p?.Str("agenteActivo") is { Length: > 0 } x ? x : "wichi";
            foreach (var o in (d?["agentesBase"] as JsonArray ?? new()).Objects().Concat((p?["agentes"] as JsonArray ?? new()).Objects()))
                if (!o.Bool("oculto")) res.Add(new AgentOption(o.Str("id"), o.Str("nombre").Length > 0 ? o.Str("nombre") : o.Str("id"), o.Str("descripcion")));
        }
        catch { /* servidor sin perfiles: no hay selector */ }
        return (res, active);
    }

    /// <summary>Cambia el agente de la conversación actual (vale desde el siguiente mensaje).</summary>
    public async Task SetAgentAsync(string id)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try { await a.PatchAsync($"/api/session/{s.Id}", new JsonObject { ["agent"] = id }); Current = s with { Agent = id }; }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>
    /// Modo de la conversación actual: «plan» (solo lectura: no escribe, no ejecuta), «build» (el normal: pregunta lo que no le hayas permitido) o
    /// «auto» (ejecuta todo sin preguntar). Vale desde la siguiente llamada del agente, aunque esté trabajando.
    /// </summary>
    /// <summary>Estado del equipo de la conversación abierta (orquestador y miembros), tal como lo manda el servidor.</summary>
    public JsonObject? TeamInfo { get; private set; }

    /// <summary>Enciende o apaga el modo Equipo de esta conversación (apagado por defecto: un equipo gasta bastantes más tokens).</summary>
    public async Task SetTeamAsync(bool on)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try { await a.PatchAsync($"/api/session/{s.Id}", new JsonObject { ["equipo"] = on }); Current = s with { Team = on }; if (!on) TeamInfo = null; else await LoadTeamAsync(); OnPropertyChanged(nameof(TeamInfo)); if (on) CheckEquipoColibriAviso(); }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Si el Modo Equipo de la conversación actual y Colibri (modelo local) quedan los dos activos, y Colibri está
    /// en 1 cupo (de serie: una respuesta a la vez), avisa que el equipo trabajará en serie y cómo cambiarlo. Se llama al
    /// activar Equipo con Colibri ya encendido, y al encender Colibri con Equipo ya activo.</summary>
    public void CheckEquipoColibriAviso()
    {
        if (Current?.Team != true || Own.ColibriDir == null || Own.ColibriEquipoCupos > 1) return;
        AvisoEquipoColibri = "En tu modo actual el equipo trabajaría en serie (un miembro a la vez): si llegan a esperar más de 8 en cola, Colibri dejaría de admitir peticiones nuevas hasta que se libere un cupo. Ve a Ajustes → Colibrí → Equipo para que modelos más pequeños puedan ejecutarse a la vez y cubrir la demanda del equipo, o si lo prefieres, sigue con los agentes en cola (como está ahora).";
    }

    public async Task LoadTeamAsync()
    {
        var a = Api; var s = Current;
        if (a == null || s == null || !s.Team) return;
        try { TeamInfo = (await a.GetAsync($"/api/session/{s.Id}/equipo"))?["data"] as JsonObject; OnPropertyChanged(nameof(TeamInfo)); } catch { /* el servidor puede ser anterior al modo Equipo */ }
    }

    /// <summary>Gasto y permisos de la conversación actual: tokens gastados, límite propio (-1 = sin límite propio, 0 = sin límite) y categorías que se rechazan solas.</summary>
    public sealed record Politicas(long Gasto, long Limite, List<string> Rechazar);

    public async Task<Politicas?> GetPoliticasAsync()
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return null;
        try
        {
            var d = (await a.GetAsync($"/api/session/{s.Id}"))?["data"] as JsonObject;
            if (d == null) return null;
            var t = d.Obj("tokens");
            var rech = d["rechazar"] is JsonArray ja ? ja.Select(x => x?.ToString() ?? "").Where(x => x.Length > 0).ToList() : new List<string>();
            return new Politicas(t.Long("input") + t.Long("output") + t.Long("reasoning"), d.ContainsKey("limiteTokens") ? d.Long("limiteTokens") : -1, rech);
        }
        catch (Exception e) { Fail(e); return null; }
    }

    /// <summary>Cambia el límite de gasto (null = no tocar; -1 = quitar el límite propio; 0 = sin límite) y/o las categorías que se rechazan solas (null = no tocar).</summary>
    public async Task SetPoliticasAsync(long? limite, List<string>? rechazar)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try
        {
            var body = new JsonObject();
            if (limite != null) body["limiteTokens"] = limite < 0 ? null : limite;
            if (rechazar != null) body["rechazar"] = new JsonArray(rechazar.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
            if (body.Count > 0) await a.PatchAsync($"/api/session/{s.Id}", body);
        }
        catch (Exception e) { Fail(e); }
    }

    public async Task SetModeAsync(string mode)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try { await a.PatchAsync($"/api/session/{s.Id}", new JsonObject { ["modo"] = mode }); Current = s with { Mode = mode == "build" ? "" : mode }; }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Aprueba el plan del Planificador: pasa al agente normal y le pide que lo ejecute.</summary>
    public async Task ApprovePlanAsync()
    {
        await SetAgentAsync("wichi");
        if (Current?.Agent == "wichi") await SendAsync("El plan está aprobado. Ejecútalo paso a paso y ve marcando cada paso en la lista (todo).");
    }

    public async Task SwitchModelAsync(ModelInfo m)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try
        {
            await a.PostAsync($"/api/session/{s.Id}/model", new JsonObject { ["model"] = new JsonObject { ["id"] = m.Id, ["providerID"] = m.ProviderId } });
            Current = s with { Model = m.Full };
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>
    /// Si la conversación quedó con un modelo gratuito sin cupo, la pasa al de NVIDIA antes de enviar.
    /// Se pregunta al servidor el modelo REAL de la conversación.
    /// </summary>
    /// <summary>true si el escritorio virtual (VM) está encendido y activo (lo actualizan los interruptores de arriba a la derecha).</summary>
    public bool VmActiva { get; set; }

    private static bool VeImagenes(string id) => !id.Contains("embed", StringComparison.OrdinalIgnoreCase)
        && Regex.IsMatch(id, @"(-vl|vision|omni|llava|pixtral|vila|paligemma|gemma-3|qwen3\.[56])", RegexOptions.IgnoreCase);

    /// <summary>
    /// Con la VM encendida, el agente trabaja mirando capturas de pantalla: un modelo que no ve imágenes recibe solo «metadatos» y contesta que no puede.
    /// Si el modelo de la conversación no ve imágenes, se cambia a uno que sí (de los que ofrece el servidor) y se avisa en el chat.
    /// </summary>
    private async Task EnsureVisionModelAsync(Api a, SessionInfo s)
    {
        try
        {
            if (!VmActiva) return;
            var actual = Current?.Id == s.Id ? Current.Model : s.Model;
            if (VeImagenes(actual)) return;
            if (Models.Count == 0) await FetchModelsAsync();
            var cand = Models.Where(m => VeImagenes(m.Id)).OrderBy(m => m.Id.Contains("super-vl") ? 0 : m.Id.Contains("omni") ? 1 : 2).FirstOrDefault();
            if (cand == null) return;
            await a.PostAsync($"/api/session/{s.Id}/model", new JsonObject { ["model"] = new JsonObject { ["id"] = cand.Id, ["providerID"] = cand.ProviderId } });
            Current = Current is { } c ? c with { Model = cand.Full } : Current;
            Items.Add(new NoteItem { Key = "vis:" + Environment.TickCount64, Text = $"La VM está encendida: cambié a «{cand.Label}», que ve imágenes (el modelo anterior no entiende las capturas de la pantalla). Puedes cambiarlo cuando quieras." });
        }
        catch { }
    }

    private async Task EnsureNvidiaModelAsync(Api a, SessionInfo s)
    {
        try
        {
            if (NeedsKey == null) await CheckKeyNowAsync();
            if (NeedsKey != false) return;
            var real = (await a.GetAsync("/api/session/" + s.Id)).Obj("data").Obj("model").Str("providerID");
            if (real == "nvidia") return;
            if (_preferredModel == null) await FetchModelsAsync();
            if (_preferredModel is not { } m) return;
            await a.PostAsync($"/api/session/{s.Id}/model", new JsonObject { ["model"] = new JsonObject { ["id"] = m.Id, ["providerID"] = m.ProviderId } });
            Current = Current is { } c ? c with { Model = m.Full } : Current;
        }
        catch { }
    }

    // ───────── Clave de NVIDIA ─────────
    /// <summary>Pregunta al servidor si ya tiene una clave de NVIDIA (sin leer la clave).</summary>
    public async Task CheckKeyNowAsync()
    {
        var a = Api;
        if (a == null) return;
        for (int intento = 0; intento < 4; intento++)
        {
            try
            {
                var r = await a.GetAsync("/api/integration/nvidia");
                var con = r.Obj("data").Arr("connections");
                NeedsKey = con.Count == 0;
                if (NeedsKey == true && IsEphemeral(a.Base))
                {
                    // El servidor se reinició y perdió la clave: se vuelve a poner la que la persona ya había dado.
                    var guardada = _secrets.Get(NvKey(a.Base));
                    if (!string.IsNullOrEmpty(guardada)) { RestoringKey = true; await SaveNvidiaKeyAsync(guardada, true); return; }
                }
                if (NeedsKey == false) await FetchModelsAsync();
                return;
            }
            catch { await Task.Delay(2500); }
        }
    }

    /// <summary>Guarda una clave de NVIDIA en el SERVIDOR al que estás conectado (en este equipo va al almacén seguro del sistema).</summary>
    public async Task SaveNvidiaKeyAsync(string key, bool silent = false)
    {
        var a = Api; var k = key.Trim();
        if (a == null || k.Length == 0) return;
        try
        {
            await a.PostAsync("/api/integration/nvidia/connect/key", new JsonObject { ["key"] = k, ["label"] = "Wichi" });
            if (IsEphemeral(a.Base)) _secrets.Set(NvKey(a.Base), k);
            KeyMsg = $"Clave guardada en el servidor «{(ServerName.Length > 0 ? ServerName : ServerUrl)}».";
            Models = new();
            NeedsKey = false;
            if (silent) RestoredKey = true; else KeySavedNote = true;
            try { await FetchModelsAsync(); } catch { }
            if (_preferredModel != null && Current != null) await SwitchModelAsync(_preferredModel);
            if (_pendingText is { } p) { _pendingText = null; await SendAsync(p); }
        }
        catch (Exception e) { KeyMsg = "No se pudo guardar la clave: " + e.Message; }
        finally { RestoringKey = false; }
    }

    // ───────── Adjuntos y envío ─────────
    public void AddAttachment(Attachment a) { if (Attachments.Count < 6) Attachments.Add(a); }

    public async Task SendAsync(string text)
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        var pendientes = Attachments.ToList();
        var t = text.Trim();
        if (t.Length == 0 && pendientes.Count == 0) return;
        // La clave de NVIDIA viaja en el mensaje: se guarda en el servidor y NO se manda al modelo.
        var claveEnMensaje = Regex.Match(t, @"nvapi-[A-Za-z0-9_\-]{20,}");
        if (claveEnMensaje.Success)
        {
            Items.Add(new UserItem { Key = "local:" + Environment.TickCount64, Text = "nvapi-••••••••••••" });
            var resto = t.Replace(claveEnMensaje.Value, "").Trim();
            _pendingText ??= resto.NullIfEmpty();
            await SaveNvidiaKeyAsync(claveEnMensaje.Value);
            return;
        }
        if (NeedsKey == true && !t.StartsWith('/'))
        {
            _pendingText = t;
            Items.Add(new UserItem { Key = "local:" + Environment.TickCount64, Text = t });
            return;
        }
        // los archivos de texto viajan dentro del mensaje, bien marcados
        var inline = pendientes.Where(p => p.InlineText != null).ToList();
        var full = t;
        if (inline.Count > 0) full += string.Concat(inline.Select(p => $"\n\n[Archivo adjunto: {p.Name}]\n```\n{p.InlineText}\n```"));
        var archivos = new JsonArray();
        foreach (var p in pendientes.Where(p => p.DataUri != null)) archivos.Add(new JsonObject { ["uri"] = p.DataUri, ["name"] = p.Name });
        var nombres = pendientes.Select(p => p.Name).ToList();
        Attachments.Clear();
        if (full.Length == 0) full = "Mira el archivo adjunto.";
        Busy = true;
        try
        {
            if (full.StartsWith('/'))
            {
                var name = full[1..].Split(' ')[0];
                var rest = full.Contains(' ') ? full[(full.IndexOf(' ') + 1)..].Trim() : "";
                Items.Add(new UserItem { Key = "local:" + Environment.TickCount64, Text = full });
                await a.PostAsync($"/api/session/{s.Id}/command", new JsonObject { ["name"] = name, ["text"] = rest });
            }
            else
            {
                Items.Add(new UserItem { Key = "local:" + Environment.TickCount64, Text = t.Length > 0 ? t : full, Files = nombres });
                await EnsureNvidiaModelAsync(a, s);
                await EnsureVisionModelAsync(a, s);
                var body = new JsonObject { ["text"] = full };
                if (archivos.Count > 0) body["files"] = archivos;
                await a.PostAsync($"/api/session/{s.Id}/prompt", body);
            }
        }
        catch (Exception e)
        {
            Busy = false;
            Items.Add(new NoteItem { Key = "err:" + Environment.TickCount64, Text = "No se pudo enviar: " + e.Message });
        }
    }

    public async Task InterruptAsync()
    {
        var a = Api; var s = Current;
        if (a == null || s == null) return;
        try { await a.PostAsync($"/api/session/{s.Id}/interrupt"); } catch (Exception e) { Fail(e); }
    }

    // ───────── Eventos en directo ─────────
    private void Upsert<T>(string key, Func<T?, T> make) where T : ChatItem
    {
        int i = -1;
        for (int k = Items.Count - 1; k >= 0; k--) if (Items[k].Key == key) { i = k; break; }
        if (i >= 0)
        {
            var cur = Items[i] as T;
            var nuevo = make(cur);
            if (!ReferenceEquals(nuevo, cur)) Items[i] = nuevo;
        }
        else Items.Add(make(null));
    }

    private void Alert(string title, string text, string dedupe)
    {
        if (!NotificationsEnabled || !_notified.Add(dedupe)) return;
        if (IsWindowActive()) return;
        Notifier?.Notify(title, text);
    }

    public void HandleEvent(JsonObject ev)
    {
        var type = ev.Str("type");
        var data = ev.Obj("data") ?? new JsonObject();
        var sid = data.Str("sessionID");

        if (sid.Length > 0 && (type is "session.execution.succeeded" or "session.execution.failed" or "session.execution.interrupted"))
        {
            _ = BackupSessionAsync(sid);
            _ = Task.Delay(1500).ContinueWith(_ => ScanUsageAsync(Sessions.Where(x => x.Id == sid).DefaultIfEmpty(new SessionInfo(sid, "", 0, "", "")), sid));
            if (type != "session.execution.interrupted")
                Alert(type.EndsWith("failed") ? "El agente terminó con error" : "El agente terminó", SessionTitle(sid), "done:" + sid + ":" + ev.Str("id", Environment.TickCount64.ToString()));
        }

        if (type.StartsWith("permission."))
        {
            var req = data.Obj("request") ?? data;
            if (type == "permission.asked") AddPermission(req);
            else if (type == "permission.replied")
            {
                var id = data.Str("requestID").Length > 0 ? data.Str("requestID") : data.Str("id");
                var old = Permissions.FirstOrDefault(p => p.Id == id);
                if (old != null) Permissions.Remove(old);
            }
            return;
        }

        if (type.StartsWith("session.execution.") && sid != Current?.Id)
        {
            if (Screen is AppScreen.History or AppScreen.Home) _ = LoadSessionsAsync();
            return;
        }
        if (sid.Length == 0 || sid != Current?.Id) return;

        var mid = data.Str("assistantMessageID");
        var ord = (int)data.Long("ordinal");
        string kt = $"live:text:{mid}:{ord}", kr = $"live:think:{mid}:{ord}";
        switch (type)
        {
            case "session.team.changed": { var on = data.Bool("activo"); Current = Current is { } ct ? ct with { Team = on } : Current; if (!on) { TeamInfo = null; OnPropertyChanged(nameof(TeamInfo)); } break; }
            case "session.team.updated":
            {
                var antes = TeamInfo.Arr("miembros").Count;
                TeamInfo = data.Obj("equipo"); OnPropertyChanged(nameof(TeamInfo));
                if (TeamInfo.Arr("miembros").Count != antes) _ = LoadSessionsAsync();   // aparecieron miembros nuevos: se listan anidados bajo este chat
                break;
            }
            case "session.mode.changed": { var m = data.Str("modo"); Current = Current is { } cm ? cm with { Mode = m == "build" ? "" : m } : Current; break; }
            case "session.execution.started": Busy = true; break;
            case "session.execution.succeeded":
            case "session.execution.failed":
            case "session.execution.interrupted":
                Busy = false;
                _ = RefreshAfterAsync(sid);
                break;
            case "session.text.started": Upsert<TextItem>(kt, _ => new TextItem { Key = kt }); break;
            case "session.text.delta":
                Upsert<TextItem>(kt, old => { var t = old ?? new TextItem { Key = kt }; t.Text += data.Str("delta"); return t; });
                break;
            case "session.reasoning.started": Upsert<ReasoningItem>(kr, _ => new ReasoningItem { Key = kr }); break;
            case "session.reasoning.delta":
                Upsert<ReasoningItem>(kr, old => { var t = old ?? new ReasoningItem { Key = kr }; t.Text += data.Str("delta"); return t; });
                break;
            case "session.tool.input.started":
                {
                    var k = "live:tool:" + ToolKey(data);
                    Upsert<ToolItem>(k, old => old ?? new ToolItem { Key = k, Name = data.Str("name").NullIfEmpty() ?? "herramienta", Status = "preparando" });
                    break;
                }
            case "session.tool.called":
                {
                    var k = "live:tool:" + ToolKey(data);
                    var inp = data.Obj("input") ?? data.Obj("state").Obj("input");
                    Upsert<ToolItem>(k, old =>
                    {
                        var t = old ?? new ToolItem { Key = k };
                        if (t.Name == "herramienta") t.Name = ToolName(data, "herramienta");
                        t.Status = "ejecutando";
                        if (inp != null) { t.Detail = Cut(inp.Pretty(), 900); t.Summary = Summarize(inp); }
                        return t;
                    });
                    break;
                }
            case "session.tool.success":
            case "session.tool.failed":
                {
                    var k = "live:tool:" + ToolKey(data);
                    var ok = type.EndsWith("success");
                    Upsert<ToolItem>(k, old =>
                    {
                        var t = old ?? new ToolItem { Key = k, Name = ToolName(data, "herramienta") };
                        var sb = new System.Text.StringBuilder(t.Detail);
                        foreach (var c in data.Arr("content").Objects()) if (c.Str("type") == "text") sb.Append("\n\n").Append(Cut(c.Str("text"), 1200));
                        t.Status = ok ? "listo" : "falló";
                        t.Detail = sb.Length > 0 ? sb.ToString() : Cut(data.ToJsonString(), 1500);
                        return t;
                    });
                    break;
                }
        }
    }

    private async Task RefreshAfterAsync(string sid)
    {
        await Task.Delay(300);
        await RefreshChatAsync(sid);
    }

    // ───────── Proveedores de modelos (GUI de escritorio: Windows, macOS, Linux — NO en APK) ─────────
    /// <summary>Carga los proveedores de modelos desde el servidor.</summary>
    public async Task LoadProveedoresAsync()
    {
        var a = Api; if (a == null) return;
        try
        {
            var r = await a.GetAsync("/api/wichi/proveedores");
            var arr = r?["data"]?["proveedores"] as JsonArray ?? new();
            Proveedores = arr.Objects().Select(o => new ProveedorInfo(
                o.Str("id"), o.Str("nombre"), o.Str("baseURL"), o.Str("descripcion"),
                o.Bool("activado"), o.Str("confianza"), o.Str("modeloPorDefecto"), o.Bool("tieneKey")
            )).ToList();
            ModeloPorDefecto = Proveedores.ToDictionary(p => p.Id, p => p.ModeloPorDefecto);
        }
        catch { /* servidor sin proveedores: lista vacía */ }
    }

    /// <summary>Actualiza un proveedor (nombre, baseURL, descripcion, key, modelos, activado, confianza).</summary>
    public async Task ActualizarProveedorAsync(string id, string nombre, string baseURL, string? descripcion, string? key, bool activado, string confianza)
    {
        var a = Api; if (a == null) return;
        try
        {
            var body = new JsonObject
            {
                ["nombre"] = nombre,
                ["baseURL"] = baseURL,
                ["descripcion"] = descripcion ?? "",
                ["activado"] = activado,
                ["confianza"] = confianza,
            };
            if (key != null && key.Length > 0) body["key"] = key;
            await a.CallAsync("PUT", $"/api/wichi/proveedor/{id}", body);
            await LoadProveedoresAsync();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Elimina un proveedor.</summary>
    public async Task EliminarProveedorAsync(string id)
    {
        var a = Api; if (a == null) return;
        try
        {
            await a.DeleteAsync($"/api/wichi/proveedor/{id}");
            await LoadProveedoresAsync();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Activa o desactiva un proveedor.</summary>
    public async Task ActivarProveedorAsync(string id, bool activado)
    {
        var a = Api; if (a == null) return;
        try
        {
            await a.CallAsync("PUT", $"/api/wichi/proveedor/{id}/activar", new JsonObject { ["activado"] = activado });
            await LoadProveedoresAsync();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Establece el modelo por defecto de un proveedor (qué modelo responde de esa API).</summary>
    public async Task EstablecerModeloPorDefectoAsync(string proveedorId, string? modeloId)
    {
        var a = Api; if (a == null) return;
        try
        {
            await a.CallAsync("PUT", $"/api/wichi/proveedor/{proveedorId}/modelo-por-defecto", new JsonObject { ["modeloId"] = modeloId });
            var p = Proveedores.FirstOrDefault(x => x.Id == proveedorId);
            if (p != null) p.ModeloPorDefecto = modeloId;
            ModeloPorDefecto[proveedorId] = modeloId;
        }
        catch (Exception e) { Fail(e); }
    }

    private static string ToolKey(JsonObject d)
    {
        foreach (var k in new[] { "callID", "toolCallID", "id", "toolID" }) { var v = d.Str(k); if (v.Length > 0) return v; }
        return d.Str("assistantMessageID") + ":" + d.Long("ordinal");
    }
}

/// <summary>Información de un proveedor de modelos para la GUI de escritorio.</summary>
public sealed class ProveedorInfo
{
    public string Id { get; }
    public string Nombre { get; }
    public string BaseUrl { get; }
    public string Descripcion { get; }
    public bool Activado { get; }
    public string Confianza { get; }
    public string? ModeloPorDefecto { get; set; }
    public bool TieneKey { get; }
    /// <summary>Modelos disponibles (id, nombre, descripción). Se llena desde el servidor.</summary>
    public List<(string Id, string Nombre, string Descripcion)> Modelos { get; set; } = new();

    public ProveedorInfo(string id, string nombre, string baseURL, string descripcion, bool activado, string confianza, string? modeloPorDefecto, bool tieneKey)
    {
        Id = id; Nombre = nombre; BaseUrl = baseURL; Descripcion = descripcion;
        Activado = activado; Confianza = confianza; ModeloPorDefecto = modeloPorDefecto; TieneKey = tieneKey;
    }
}

internal static class StringExt
{
    public static string? NullIfEmpty(this string? s) => string.IsNullOrEmpty(s) ? null : s;
}
