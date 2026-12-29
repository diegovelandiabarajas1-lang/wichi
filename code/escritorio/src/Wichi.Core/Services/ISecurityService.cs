namespace Wichi.Core.Services;

/// <summary>Contrato para manejar secretos de la pantalla virtual (VM) y VNC en el almacén seguro del sistema.</summary>
public interface ISecurityService
{
    /// <summary>Obtiene el token de pantalla si existe y tiene al menos 16 caracteres.</summary>
    string? GetPantallaToken();

    /// <summary>Guarda el token de pantalla en el almacén seguro del sistema.</summary>
    void SetPantallaToken(string token);

    /// <summary>Obtiene la contraseña de VNC directa (para «Entrar tú mismo»).</summary>
    string? GetPantallaVncPassword();

    /// <summary>Guarda la contraseña de VNC directa en el almacén seguro del sistema.</summary>
    void SetPantallaVncPassword(string password);
}
