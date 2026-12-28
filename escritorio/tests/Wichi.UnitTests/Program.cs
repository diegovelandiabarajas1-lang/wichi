using Wichi.UnitTests;

Console.WriteLine("🧪 Ejecutando pruebas unitarias de Wichi (Grupo 1 - Calidad y Estabilidad)");
Console.WriteLine("========================================================================");

try
{
    UpdaterTests.Run();
    SettingsTests.Run();
    ReparacionTests.Run();
    await ArranqueTests.RunAsync();
    await PaquetesTests.RunAsync();
    Console.WriteLine("========================================================================");
    Console.WriteLine("✅ Todas las pruebas del Grupo 1 pasaron correctamente.");
}
catch (Exception ex)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine($"❌ PRUEBA FALLÓ: {ex.Message}");
    Console.ResetColor();
    Environment.ExitCode = 1;
}
