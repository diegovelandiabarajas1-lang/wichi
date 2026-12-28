using Wichi.Core;

namespace Wichi.UnitTests;

/// <summary>
/// Pruebas enlazadas del motor en los paquetes: cada una comprueba una pieza y usa lo que la anterior dejó
/// (armar el paquete → encontrar el motor → validar lo que Docker copiará → encender Wichi). Sin Docker ni red.
/// </summary>
public static class PaquetesTests
{
    private static void Ok(bool si, string que) { if (!si) throw new Exception("Paquetes: " + que); }

    public static async Task RunAsync()
    {
        var raiz = Path.Combine(Path.GetTempPath(), "wichi-paq-" + Guid.NewGuid().ToString("N"));
        try
        {
            var real = MotorDelCodigo();
            var app = Path.Combine(raiz, "paquete", "app") + Path.DirectorySeparatorChar;
            var motor = Path.Combine(raiz, "paquete", "motor");
            Directory.CreateDirectory(app);
            var nadie = Path.Combine(raiz, "nadie");

            // Solo las rutas del paquete: en un equipo de desarrollo hay más candidatos (D:\Wichi\motor).
            IEnumerable<string?> EnPaquete(string? variable = null) => LocalStack.CandidatosMotor(app, variable, nadie).Take(3);

            // 1. Sin motor al lado no se encuentra nada.
            Ok(LocalStack.BuscarMotor(EnPaquete()) == null, "encuentra un motor que no existe");

            // 2. Un motor incompleto no vale: faltando cualquiera de las tres piezas, Docker no podría construir.
            var piezas = new[] { Path.Combine("src", "server.js"), "Dockerfile", "package.json" };
            foreach (var falta in piezas)
            {
                if (Directory.Exists(motor)) Directory.Delete(motor, true);
                foreach (var p in piezas.Where(p => p != falta)) Crear(Path.Combine(motor, p));
                Ok(LocalStack.BuscarMotor(EnPaquete()) == null, "acepta un motor sin " + falta);
            }

            // 3. Con el contenido real del repositorio, la app del paquete lo encuentra junto a ella.
            Directory.Delete(motor, true);
            Copiar(real, motor);
            Ok(SinBarra(LocalStack.BuscarMotor(EnPaquete())) == SinBarra(motor), "no encuentra el motor del paquete");

            // 4. La variable WICHI_MOTOR_DIR manda sobre el motor del paquete.
            var otro = Path.Combine(raiz, "otro");
            Copiar(real, otro);
            Ok(LocalStack.BuscarMotor(EnPaquete(otro)) == otro, "ignora WICHI_MOTOR_DIR");

            // 5. Todo lo que el Dockerfile copia viene en el paquete y .dockerignore no lo descarta.
            var copiados = File.ReadAllLines(Path.Combine(motor, "Dockerfile"))
                .Where(l => l.StartsWith("COPY ")).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1]).ToList();
            Ok(copiados.Count >= 2, "el Dockerfile ya no copia lo esperado");
            var ignorados = File.ReadAllLines(Path.Combine(motor, ".dockerignore")).Select(l => l.Trim()).ToHashSet();
            foreach (var c in copiados)
                Ok((File.Exists(Path.Combine(motor, c)) || Directory.Exists(Path.Combine(motor, c))) && !ignorados.Contains(c), "falta en el paquete o se ignora: " + c);

            // 6. Encender sin el motor explica el problema con pasos que sirven; con él, termina encendido.
            var pasos = new Falso(() => LocalStack.BuscarMotor(EnPaquete()));
            var arr = new Arrancador(pasos);
            var guardado = motor + "-guardado";
            Directory.Move(motor, guardado);
            Ok(!await arr.EncenderAsync(() => Task.FromResult(true)) && arr.Estado == EstadoWichi.Error, "enciende sin motor");
            Ok(arr.Fallo!.Pasos.Any(p => p.Contains("descargar Wichi")), "los pasos no dicen que se vuelva a descargar: " + string.Join(" / ", arr.Fallo.Pasos));
            Directory.Move(guardado, motor);
            Ok(await arr.EncenderAsync(() => Task.FromResult(true)) && arr.Estado == EstadoWichi.Ready && arr.Fallo == null, "no se recupera al añadir el motor");
        }
        finally
        {
            if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
        }
        Console.WriteLine("  ✅ PaquetesTests: todas pasaron");
    }

    /// <summary>Crear el contenedor como lo hace la app: necesita la carpeta del motor.</summary>
    private sealed class Falso : IPasosArranque
    {
        private readonly Func<string?> _motor;
        public Falso(Func<string?> motor) { _motor = motor; }
        public Task<PiezaDocker> DockerAsync() => Task.FromResult(PiezaDocker.Listo);
        public Task<string?> InstalarDockerAsync() => Task.FromResult<string?>(null);
        public Task<string?> EncenderDockerAsync() => Task.FromResult<string?>(null);
        public Task<PiezaContenedor> ContenedorAsync() => Task.FromResult(PiezaContenedor.NoExiste);
        public Task<string?> CrearAsync() => Task.FromResult(_motor() == null ? LocalStack.SinMotor : null);
        public Task<string?> EncenderAsync() => Task.FromResult<string?>(null);
        public Task<bool> SaludableAsync() => Task.FromResult(true);
        public Task<bool> DesactualizadoAsync() => Task.FromResult(false);
        public Task<string?> ActualizarAsync() => Task.FromResult<string?>(null);
        public Task ExtrasAsync(Action<string> avisar) => Task.CompletedTask;
        public Task<string?> ApagarAsync() => Task.FromResult<string?>(null);
    }

    private static string? SinBarra(string? p) => p == null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));

    private static void Crear(string archivo)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(archivo)!);
        File.WriteAllText(archivo, "x");
    }

    /// <summary>Lo mismo que copian los empaquetadores.</summary>
    private static void Copiar(string origen, string destino)
    {
        foreach (var f in Directory.GetFiles(Path.Combine(origen, "src"), "*", SearchOption.AllDirectories)
                     .Concat(new[] { "Dockerfile", "package.json", ".dockerignore" }.Select(n => Path.Combine(origen, n))))
        {
            var d = Path.Combine(destino, Path.GetRelativePath(origen, f));
            Directory.CreateDirectory(Path.GetDirectoryName(d)!);
            File.Copy(f, d);
        }
    }

    private static string MotorDelCodigo()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var m = Path.Combine(d.FullName, "motor");
            if (File.Exists(Path.Combine(m, "src", "server.js"))) return m;
        }
        throw new Exception("Paquetes: no encuentro la carpeta motor del código");
    }
}
