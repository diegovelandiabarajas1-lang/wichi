using System.Net;
using Wichi.Core;

namespace Wichi.UnitTests;

/// <summary>Orden y estados del arranque general, proveedores de clave y enlace del QR (sin Docker ni red).</summary>
public static class ArranqueTests
{
    private sealed class Falso : IPasosArranque
    {
        public PiezaDocker Docker = PiezaDocker.Listo;
        public PiezaContenedor Contenedor = PiezaContenedor.Apagado;
        public bool Viejo, Sano = true;
        public string? FalloAlEncender;
        public readonly List<string> Hecho = new();
        private Task<string?> Paso(string n, string? r = null) { Hecho.Add(n); return Task.FromResult(r); }
        public Task<PiezaDocker> DockerAsync() => Task.FromResult(Docker);
        public Task<string?> InstalarDockerAsync() { Docker = PiezaDocker.Apagado; return Paso("instalar"); }
        public Task<string?> EncenderDockerAsync() { Docker = PiezaDocker.Listo; return Paso("docker"); }
        public Task<PiezaContenedor> ContenedorAsync() => Task.FromResult(Contenedor);
        public Task<string?> CrearAsync() => Paso("crear");
        public Task<string?> EncenderAsync() => Paso("encender", FalloAlEncender);
        public Task<bool> SaludableAsync() => Task.FromResult(Sano);
        public Task<bool> DesactualizadoAsync() => Task.FromResult(Viejo);
        public Task<string?> ActualizarAsync() => Paso("actualizar");
        public Task ExtrasAsync(Action<string> avisar) => Task.CompletedTask;
        public Task<string?> ApagarAsync() => Paso("apagar");
    }

    private static void Ok(bool si, string que) { if (!si) throw new Exception("Arranque: " + que); }

    public static async Task RunAsync()
    {
        Task<bool> Si() => Task.FromResult(true);

        var nuevo = new Falso { Docker = PiezaDocker.Falta, Contenedor = PiezaContenedor.NoExiste };
        var a = new Arrancador(nuevo);
        var estados = new List<EstadoWichi>(); a.Cambio += () => estados.Add(a.Estado);
        Ok(await a.EncenderAsync(Si) && a.Estado == EstadoWichi.Ready, "equipo sin nada termina encendido");
        Ok(string.Join(",", nuevo.Hecho) == "instalar,docker,crear,encender", "orden: instalar, Docker, crear, encender");
        Ok(estados.IndexOf(EstadoWichi.CheckingEnv) < estados.IndexOf(EstadoWichi.Installing) && estados.IndexOf(EstadoWichi.Installing) < estados.IndexOf(EstadoWichi.RebuildingDocker) && estados.IndexOf(EstadoWichi.RebuildingDocker) < estados.LastIndexOf(EstadoWichi.Starting), "orden de estados");
        a.MarcarVinculado("Pixel");
        Ok(a.Estado == EstadoWichi.Paired && a.Encendido, "vinculado");
        Ok(await a.ApagarAsync() && a.Estado == EstadoWichi.Idle, "apagado");

        var sano = new Falso { Contenedor = PiezaContenedor.Encendido };
        a = new Arrancador(sano);
        Ok(await a.EncenderAsync(Si) && sano.Hecho.Count == 0, "si todo está bien no se toca nada ni se reconstruye");

        var viejo = new Falso { Viejo = true };
        a = new Arrancador(viejo);
        Ok(await a.EncenderAsync(Si) && viejo.Hecho.SequenceEqual(new[] { "encender", "actualizar" }), "motor anterior: se actualiza una vez");

        var sinPermiso = new Falso { Docker = PiezaDocker.Falta };
        a = new Arrancador(sinPermiso);
        Ok(!await a.EncenderAsync(() => Task.FromResult(false)) && a.Estado == EstadoWichi.Error && sinPermiso.Hecho.Count == 0 && a.Fallo!.Pasos.Count > 0, "sin permiso no instala y dice qué hacer");

        a = new Arrancador(new Falso { FalloAlEncender = "No queda espacio en el disco." });
        Ok(!await a.EncenderAsync(Si) && a.Fallo!.Pasos[0].Contains("Libera"), "error con pasos concretos");

        var p = CatalogoProveedores.Todos;
        Ok(p[0].Id == "nvidia" && p[0].Recomendado && p.Count >= 3 && p.All(x => x.Url.StartsWith("https://") && x.Pasos.Count > 0), "catálogo de proveedores");
        Ok(CatalogoProveedores.Por("anthropic").Validar("sk-ant-0123456789") == null && p[0].Validar("sk-0123456789012") != null && p[0].Validar("nvapi-") != null, "validación de claves");
        var s = new MemorySecretStore();
        Ok(CatalogoProveedores.Guardado(s) == null, "sin clave al principio");
        CatalogoProveedores.Guardar(s, p[1], " sk-0123456789012 ");
        Ok(CatalogoProveedores.Guardado(s) is { } g && g.Proveedor.Id == "openai" && g.Clave == "sk-0123456789012", "guarda y recupera");

        var enlace = Emparejamiento.Enlace(new CodigoVinculo("abc", DateTimeOffset.FromUnixTimeSeconds(1000)), "Mi Wichi", new[] { "https://x.ts.net", "http://192.168.1.5:4097" });
        Ok(enlace == "opencodemovil://emparejar?c=abc&e=1000&n=Mi%20Wichi&u=https%3A%2F%2Fx.ts.net&u=http%3A%2F%2F192.168.1.5%3A4097", "enlace del QR sin contraseña");
        Ok(Emparejamiento.EsPrivada(IPAddress.Parse("192.168.1.5")) && Emparejamiento.EsPrivada(IPAddress.Parse("172.16.0.1")) && !Emparejamiento.EsPrivada(IPAddress.Parse("8.8.8.8")), "solo direcciones de casa");
        Console.WriteLine("  ✅ ArranqueTests: todas pasaron");
    }
}
