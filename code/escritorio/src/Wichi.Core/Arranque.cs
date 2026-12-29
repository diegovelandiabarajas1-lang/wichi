namespace Wichi.Core;

/// <summary>Estados de Wichi en la pantalla «Mi Wichi».</summary>
public enum EstadoWichi { Idle, CheckingEnv, Installing, RebuildingDocker, Starting, Ready, Error, Paired }

public enum PiezaDocker { Falta, Apagado, Listo }

public enum PiezaContenedor { NoExiste, Danado, Apagado, Encendido }

/// <summary>Un fallo explicado: la causa en palabras normales y qué hacer.</summary>
public sealed record FalloArranque(string Causa, IReadOnlyList<string> Pasos);

/// <summary>Lo que el arranque necesita hacer en el equipo. Separado para poder probar el orden sin Docker.</summary>
public interface IPasosArranque
{
    Task<PiezaDocker> DockerAsync();
    Task<string?> InstalarDockerAsync();
    Task<string?> EncenderDockerAsync();
    Task<PiezaContenedor> ContenedorAsync();
    Task<string?> CrearAsync();
    /// <summary>Repara si está dañado y enciende. No reconstruye un contenedor sano.</summary>
    Task<string?> EncenderAsync();
    Task<bool> SaludableAsync();
    /// <summary>true si el motor que corre es de una versión anterior a esta app (y hay código nuevo con el que rehacerlo).</summary>
    Task<bool> DesactualizadoAsync();
    Task<string?> ActualizarAsync();
    /// <summary>Piezas opcionales: sus fallos no impiden usar Wichi.</summary>
    Task ExtrasAsync(Action<string> avisar);
    Task<string?> ApagarAsync();
}

/// <summary>Enciende y apaga todo Wichi con una sola orden, por etapas: detectar → instalar → validar contenedor → levantar y comprobar.</summary>
public sealed class Arrancador
{
    private readonly IPasosArranque _p;
    private readonly List<string> _etapas = new();

    public Arrancador(IPasosArranque pasos) { _p = pasos; }

    public EstadoWichi Estado { get; private set; } = EstadoWichi.Idle;
    public string Detalle { get; private set; } = "";
    public FalloArranque? Fallo { get; private set; }
    public IReadOnlyList<string> Etapas => _etapas;
    public bool Ocupado => Estado is EstadoWichi.CheckingEnv or EstadoWichi.Installing or EstadoWichi.RebuildingDocker or EstadoWichi.Starting || _apagando;
    public bool Encendido => Estado is EstadoWichi.Ready or EstadoWichi.Paired;
    private bool _apagando;

    /// <summary>Se dispara con cada cambio (puede llegar fuera del hilo de la interfaz).</summary>
    public event Action? Cambio;

    private void Ir(EstadoWichi e, string detalle)
    {
        Estado = e; Detalle = detalle;
        if (detalle.Length > 0 && (_etapas.Count == 0 || _etapas[^1] != detalle)) _etapas.Add(detalle);
        Cambio?.Invoke();
    }

    private bool Fallar(string causa)
    {
        Fallo = new FalloArranque(causa, PasosPara(causa));
        Ir(EstadoWichi.Error, "");
        return false;
    }

    public void MarcarVinculado(string dispositivo)
    {
        if (Estado != EstadoWichi.Ready) return;
        Ir(EstadoWichi.Paired, "Celular vinculado" + (dispositivo.Length > 0 ? ": " + dispositivo : "") + ".");
    }

    /// <summary>Refleja que Wichi ya estaba encendido al abrir la pantalla.</summary>
    public async Task ReconocerAsync()
    {
        if (Estado != EstadoWichi.Idle) return;
        try { if (await _p.SaludableAsync() && Estado == EstadoWichi.Idle) Ir(EstadoWichi.Ready, ""); } catch { }
    }

    /// <param name="permitirInstalar">Pregunta antes de instalar programas en el equipo.</param>
    public async Task<bool> EncenderAsync(Func<Task<bool>> permitirInstalar)
    {
        if (Ocupado) return false;
        Fallo = null; _etapas.Clear();
        try
        {
            Ir(EstadoWichi.CheckingEnv, "Revisando lo que ya tienes instalado…");
            var docker = await _p.DockerAsync();
            if (docker == PiezaDocker.Falta)
            {
                if (!await permitirInstalar()) return Fallar("Falta instalar Docker y no diste permiso para instalarlo.");
                Ir(EstadoWichi.Installing, "Instalando Docker (puede tardar varios minutos)…");
                if (await _p.InstalarDockerAsync() is { } ei) return Fallar(ei);
                docker = await _p.DockerAsync();
                if (docker == PiezaDocker.Falta) return Fallar("Docker se instaló, pero el sistema todavía no lo ve.");
            }
            if (docker == PiezaDocker.Apagado)
            {
                Ir(EstadoWichi.Starting, "Encendiendo Docker (hasta 90 segundos)…");
                if (await _p.EncenderDockerAsync() is { } ed) return Fallar(ed);
            }

            Ir(EstadoWichi.CheckingEnv, "Comprobando Wichi…");
            var c = await _p.ContenedorAsync();
            if (c == PiezaContenedor.NoExiste)
            {
                Ir(EstadoWichi.RebuildingDocker, "Preparando Wichi por primera vez (puede tardar varios minutos)…");
                if (await _p.CrearAsync() is { } ec) return Fallar(ec);
            }
            else if (c == PiezaContenedor.Danado) Ir(EstadoWichi.RebuildingDocker, "Reparando Wichi (tus archivos no se borran)…");

            if (c != PiezaContenedor.Encendido)
            {
                if (c != PiezaContenedor.Danado) Ir(EstadoWichi.Starting, "Encendiendo Wichi…");
                if (await _p.EncenderAsync() is { } ee) return Fallar(ee);
            }

            Ir(EstadoWichi.Starting, "Comprobando que responde…");
            if (!await _p.SaludableAsync()) return Fallar("Wichi se encendió, pero no responde.");

            if (await _p.DesactualizadoAsync())
            {
                Ir(EstadoWichi.RebuildingDocker, "Actualizando Wichi (tus archivos no se borran)…");
                if (await _p.ActualizarAsync() is { } ea) return Fallar(ea);
                if (!await _p.SaludableAsync()) return Fallar("Wichi se actualizó, pero no responde.");
            }

            await _p.ExtrasAsync(t => Ir(EstadoWichi.Starting, t));
            Ir(EstadoWichi.Ready, "Wichi está encendido.");
            return true;
        }
        catch (Exception e) { return Fallar("Ocurrió un error inesperado. Detalle: " + e.Message); }
    }

    public async Task<bool> ApagarAsync()
    {
        if (Ocupado) return false;
        _apagando = true; Fallo = null; _etapas.Clear();
        try
        {
            Ir(Estado, "Apagando Wichi…");
            var e = await _p.ApagarAsync();
            _apagando = false;
            if (e != null) return Fallar(e);
            _etapas.Clear();
            Ir(EstadoWichi.Idle, "");
            return true;
        }
        catch (Exception e) { _apagando = false; return Fallar("No pude apagarlo. Detalle: " + e.Message); }
    }

    /// <summary>Qué hacer según la causa. Público para probarlo.</summary>
    public static IReadOnlyList<string> PasosPara(string causa)
    {
        bool Dice(string t) => causa.Contains(t, StringComparison.OrdinalIgnoreCase);
        if (Dice("carpeta de Wichinion")) return new[] { "Vuelve a descargar Wichi completo desde su página de descargas.", "Ábrelo desde la carpeta que descargaste." };
        if (Dice("espacio en el disco")) return new[] { "Libera al menos 5 GB en el disco.", "Vuelve a pulsar «Prender Wichi»." };
        if (Dice("puerto")) return new[] { "Cierra otras copias de Wichi.", "Si sigue igual, reinicia el equipo.", "Vuelve a pulsar «Prender Wichi»." };
        if (Dice("permiso para instalarlo")) return new[] { "Pulsa «Prender Wichi» otra vez y acepta la instalación.", "O instala Docker Desktop tú mismo desde docker.com." };
        if (Dice("Cierra tu sesión")) return new[] { "Cierra la sesión de tu equipo y vuelve a entrar.", "Abre Wichi y pulsa «Prender Wichi»." };
        if (Dice("Docker")) return new[] { "Reinicia el equipo (es necesario tras instalar Docker).", "Abre Docker una vez y acepta sus condiciones.", "Vuelve a pulsar «Prender Wichi»." };
        return new[] { "Vuelve a pulsar «Prender Wichi».", "Si se repite, reinicia el equipo.", "Si continúa, copia el detalle del error y envíalo a soporte." };
    }
}
