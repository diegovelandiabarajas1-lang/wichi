namespace Wichi.Core.Logging;

/// <summary>Contrato de registro de eventos. Permite sustituir la implementación en pruebas o en otros entornos.</summary>
public interface IWichiLogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message);
    void Error(string message, Exception exception);
}
