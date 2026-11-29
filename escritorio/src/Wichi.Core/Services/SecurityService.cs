namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="ISecurityService"/> que delega en <see cref="LocalStack"/>
/// para leer y guardar el token de pantalla y la contraseña VNC en el almacén seguro del sistema.</summary>
public sealed class SecurityService : ISecurityService
{
    public string? GetPantallaToken() => LocalStack.PantallaToken();

    public void SetPantallaToken(string token) => LocalStack.PantallaTokenSet(token);

    public string? GetPantallaVncPassword() => LocalStack.PantallaVncPasswordGet();

    public void SetPantallaVncPassword(string password) => LocalStack.PantallaVncPasswordSet(password);
}
