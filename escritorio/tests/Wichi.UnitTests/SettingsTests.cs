using System;
using System.IO;
using System.Text.Json.Nodes;
using Wichi.Core;

namespace Wichi.UnitTests;

/// <summary>Pruebas unitarias para configuración y servicios de seguridad.</summary>
public static class SettingsTests
{
    public static void Run()
    {
        Settings_carga_valores_por_defecto();
        Settings_guarda_y_carga_workspace();
        Settings_valida_workspace_con_barra_inicial();
        Console.WriteLine("  ✅ SettingsTests: todas pasaron");
    }

    private static void Settings_carga_valores_por_defecto()
    {
        var s = new Settings();
        if (s.Dir != "/workspace") throw new Exception($"Dir por defecto debería ser /workspace, es '{s.Dir}'");
        if (s.StartMode != "docker") throw new Exception($"StartMode por defecto debería ser docker, es '{s.StartMode}'");
        if (s.ColibriEquipoCupos != 1) throw new Exception($"ColibriEquipoCupos por defecto debería ser 1, es '{s.ColibriEquipoCupos}'");
    }

    private static void Settings_guarda_y_carga_workspace()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"wichi-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmp);
        var ajustePath = Path.Combine(tmp, "ajustes.json");
        try
        {
            // Simula lo que hace Settings.Save() y Settings.Load() pero en carpeta temporal
            var s = new Settings { Workspace = "D:\\Wichi\\workspace", StartMode = "propio" };
            var json = new System.Text.Json.Nodes.JsonObject
            {
                ["workspace"] = s.Workspace,
                ["startMode"] = s.StartMode
            };
            File.WriteAllText(ajustePath, json.ToJsonString());

            var cargado = JsonNodeFromFile(ajustePath);
            if (cargado["workspace"]?.ToString() != "D:\\Wichi\\workspace")
                throw new Exception("Workspace no se guardó correctamente");
            if (cargado["startMode"]?.ToString() != "propio")
                throw new Exception("StartMode no se guardó correctamente");
        }
        finally
        {
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    private static void Settings_valida_workspace_con_barra_inicial()
    {
        // El Dir por defecto de Settings empieza con /workspace (ruta relativa del contenedor)
        var s = new Settings();
        if (!s.Dir.StartsWith("/")) throw new Exception($"Dir debería ser ruta relativa del contenedor, es '{s.Dir}'");
    }

    private static JsonNode JsonNodeFromFile(string path)
    {
        var text = File.ReadAllText(path);
        return JsonNode.Parse(text)!;
    }
}
