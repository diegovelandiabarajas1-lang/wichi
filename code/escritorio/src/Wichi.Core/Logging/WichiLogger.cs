using System;
using System.IO;
using System.Text;

namespace Wichi.Core.Logging;

/// <summary>Implementación de <see cref="IWichiLogger"/> que persiste en archivo de texto.</summary>
public sealed class WichiLogger : IWichiLogger
{
    private static readonly object _lock = new();
    private static string? _logFile;

    private static string LogFile
    {
        get
        {
            if (_logFile != null) return _logFile;
            var dir = Path.Combine(AppPaths.Root, "logs");
            try { Directory.CreateDirectory(dir); } catch { /* si no se puede crear, no hay log */ }
            _logFile = Path.Combine(dir, "wichi.log");
            return _logFile;
        }
    }

    private static void WriteLine(string level, string message)
    {
        try
        {
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{Environment.NewLine}";
            lock (_lock)
            {
                File.AppendAllText(LogFile, line, Encoding.UTF8);
            }
        }
        catch { /* nunca lanzar por escribir un log */ }
    }

    public void Info(string message) => WriteLine("INFO", message);

    public void Warn(string message) => WriteLine("WARN", message);

    public void Error(string message) => WriteLine("ERROR", message);

    public void Error(string message, Exception exception) => WriteLine("ERROR", message + " | Excepción: " + exception);
}
