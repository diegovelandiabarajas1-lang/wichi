namespace Wichi.Core.Services;

/// <summary>Contrato para gestión de temas visuales de la interfaz.</summary>
public interface IThemeService
{
    /// <summary>Tema actual: "dark", "light" o "system".</summary>
    string CurrentTheme { get; set; }

    /// <summary>Lista de temas disponibles.</summary>
    IReadOnlyList<string> AvailableThemes { get; }

    /// <summary>Cambia el tema de la interfaz.</summary>
    Task<bool> SetThemeAsync(string theme);

    /// <summary>Detecta el tema del sistema operativo.</summary>
    string DetectSystemTheme();
}
