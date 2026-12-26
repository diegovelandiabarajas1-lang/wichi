using Wichi.Core;

namespace Wichi.UnitTests;

/// <summary>Diagnóstico del contenedor de Wichinion (no usa Docker).</summary>
public static class ReparacionTests
{
    public static void Run()
    {
        Dictionary<string, string> E(params (string k, string v)[] p) => p.ToDictionary(x => x.k, x => x.v);
        void Si(bool ok, string que) { if (!ok) throw new Exception(que); }
        const string Buena = "http://host.docker.internal:8780/v1", Nube = "https://integrate.api.nvidia.com/v1";

        Si(LocalStack.Diagnosticar(E(("MOTOR_WORKDIR", @"C:\Wichi\motor\workspace"), ("MOTOR_NIM_BASE", Buena)), true) != null, "no detecta rutas de Windows");
        Si(LocalStack.Diagnosticar(E(("MOTOR_NIM_BASE", "http://127.0.0.1:8000/v1")), false) != null, "no detecta el modelo en 127.0.0.1");
        Si(LocalStack.Diagnosticar(E(("MOTOR_BACKEND", "colibri")), false) != null, "no detecta colibri sin dirección");
        Si(LocalStack.Diagnosticar(E(("MOTOR_NIM_BASE", Nube)), true) != null, "con pasarela, la nube es antigua");
        Si(LocalStack.Diagnosticar(E(("MOTOR_NIM_BASE", Nube)), false) == null, "sin pasarela, la nube debe respetarse");
        Si(LocalStack.Diagnosticar(E(("MOTOR_WORKDIR", "/workspace"), ("MOTOR_NIM_BASE", Buena)), true) == null, "falso positivo en una configuración buena");

        Si(LocalStack.Diagnosticar(E(("MOTOR_NIM_BASE", Buena)), true, false) != null, "Linux sin Desktop: la pasarela no se alcanza");
        Si(LocalStack.Diagnosticar(E(("MOTOR_NIM_BASE", Nube)), true, false) == null, "Linux sin Desktop: la nube es correcta");

        Si(LocalStack.ElegirImagen(new[] { "node:22", "wichi-motor:0.2\r" }) == "wichi-motor:0.2", "no usa la etiqueta 0.2");
        Si(LocalStack.ElegirImagen(new[] { "wichi-motor:0.2", "wichi-motor:latest" }) == "wichi-motor:latest", "no prefiere latest");
        Si(LocalStack.ElegirImagen(new[] { "wichi-motor:0.9", "wichi-motor:0.10" }) == "wichi-motor:0.10", "no toma la versión más alta");
        Si(LocalStack.ElegirImagen(new[] { "node:22" }) == null, "inventa una imagen");

        var m = LocalStack.MontajesAConservar(new[] { @"C:\a\vm:/workspace/vm", "vol:/data", "/run/x:/workspace:rw", @"C:\b:/otro" });
        Si(m.Count == 3 && !m.Any(x => x.EndsWith("/otro")), "conserva mal los montajes");

        Si(LocalStack.ErrorSencillo("Bind for 127.0.0.1:4097 failed: port is already allocated").Contains("Otro programa"), "no traduce el puerto ocupado");
        Console.WriteLine("  ✅ ReparacionTests: todas pasaron");
    }
}
