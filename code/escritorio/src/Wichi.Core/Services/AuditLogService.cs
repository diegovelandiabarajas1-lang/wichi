using System.Text.Json;

namespace Wichi.Core.Services;

/// <summary>Implementación de <see cref="IAuditLogService"/> que persiste el historial
/// de auditoría en archivos JSON dentro de la carpeta de datos de Wichi.</summary>
public sealed class AuditLogService : IAuditLogService
{
    private readonly string _logsFile;

    public AuditLogService()
    {
        var dir = Path.Combine(AppPaths.Root, "logs");
        try { Directory.CreateDirectory(dir); } catch { }
        _logsFile = Path.Combine(dir, "audit.jsonl");
    }

    public async Task LogAsync(string sessionId, string action, string details, string? actor = null)
    {
        try
        {
            var entry = new AuditLogEntry(
                Guid.NewGuid().ToString("N")[..8],
                DateTimeOffset.Now,
                sessionId,
                action,
                details,
                actor
            );
            var line = JsonSerializer.Serialize(entry);
            await File.AppendAllTextAsync(_logsFile, line + Environment.NewLine);
        }
        catch { /* no bloquear por logging */ }
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetLogsAsync(string? sessionId = null, string? action = null, int limit = 100)
    {
        try
        {
            if (!File.Exists(_logsFile)) return new List<AuditLogEntry>();
            var lines = await File.ReadAllLinesAsync(_logsFile);
            var entries = new List<AuditLogEntry>();
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var entry = JsonSerializer.Deserialize<AuditLogEntry>(line);
                if (entry == null) continue;
                if (sessionId != null && entry.SessionId != sessionId) continue;
                if (action != null && entry.Action != action) continue;
                entries.Add(entry);
            }
            entries = entries.OrderByDescending(e => e.Timestamp).Take(limit).ToList();
            return entries;
        }
        catch
        {
            return new List<AuditLogEntry>();
        }
    }

    public Task<IReadOnlyList<AuditLogEntry>> GetLogsForSessionAsync(string sessionId)
    {
        return GetLogsAsync(sessionId: sessionId);
    }

    public Task<string> ExportToJsonAsync(string? sessionId = null)
    {
        var entries = GetLogsAsync(sessionId).Result;
        var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
        return Task.FromResult(json);
    }
}
