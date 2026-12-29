using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wichi.Core.Logging;
using Wichi.Core.Services;

namespace Wichi.App;

/// <summary>ViewModel para la gestión de temas de interfaz (claro/oscuro/sistema).</summary>
public partial class ThemeViewModel : ObservableObject
{
    private readonly IThemeService _themeService;
    private readonly IWichiLogger _logger;

    [ObservableProperty]
    private string _currentTheme = "system";

    [ObservableProperty]
    private bool _isDark;

    [ObservableProperty]
    private bool _isLight;

    [ObservableProperty]
    private bool _isSystem;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _status = "Listo";

    public ThemeViewModel(IThemeService themeService, IWichiLogger logger)
    {
        _themeService = themeService;
        _logger = logger;
        RefreshThemeState();
    }

    [RelayCommand]
    private async Task SetThemeAsync(string theme)
    {
        IsBusy = true;
        try
        {
            await _themeService.SetThemeAsync(theme);
            CurrentTheme = theme;
            RefreshThemeState();
            Status = $"Tema cambiado a: {theme}";
        }
        catch (Exception ex)
        {
            _logger.Error("Error cambiando tema", ex);
            Status = "Error al cambiar tema";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DetectSystemThemeAsync()
    {
        IsBusy = true;
        try
        {
            var detected = _themeService.DetectSystemTheme();
            CurrentTheme = detected;
            RefreshThemeState();
            Status = $"Tema del sistema detectado: {detected}";
        }
        catch (Exception ex)
        {
            _logger.Error("Error detectando tema del sistema", ex);
            Status = "Error al detectar tema";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RefreshThemeState()
    {
        CurrentTheme = _themeService.CurrentTheme;
        IsDark = CurrentTheme == "dark";
        IsLight = CurrentTheme == "light";
        IsSystem = CurrentTheme == "system";
    }
}
