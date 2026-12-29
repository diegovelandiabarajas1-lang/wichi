using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Wichi.Core;

/// <summary>Un mensaje del agente con su consumo. La clave del libro es «servidor|id del mensaje», así no se cuenta dos veces.</summary>
public sealed class UsageRec
{
    public long T { get; set; }      // cuándo (ms)
    public long I { get; set; }      // entrada
    public long O { get; set; }      // salida
    public long R { get; set; }      // razonamiento
    public long Cr { get; set; }     // caché leída
    public long Cw { get; set; }     // caché escrita
    public double C { get; set; }    // costo en dólares (si el servidor lo informa)
    public string M { get; set; } = "";   // modelo
    public string S { get; set; } = "";   // nombre del servidor
}

public sealed class UsageTotals
{
    public long I, O, R, Cr, Cw, N;
    public double C;
    public long Total => I + O + R;
    public void Add(UsageRec r) { I += r.I; O += r.O; R += r.R; Cr += r.Cr; Cw += r.Cw; C += r.C; N++; }
}

public sealed record UsagePeriod(string Label, long From, long To, UsageTotals T);

public sealed class UsageData
{
    public Dictionary<string, UsageRec> Recs { get; set; } = new();
    public Dictionary<string, long> Scanned { get; set; } = new();
}

/// <summary>
/// Libro de consumo: guarda en este PC (%APPDATA%\Wichi\consumo.json) el gasto de cada mensaje del agente.
/// Como un servidor gratuito (Cowork) pierde sus datos al reiniciar, el libro conserva el historial semanal, mensual y anual.
/// </summary>
public sealed class UsageLedger
{
    private UsageData _d = new();
    private readonly object _lock = new();
    private readonly string _file;
    private int _scanning;
    public event Action? Changed;

    public UsageLedger(string? file = null)
    {
        _file = file ?? Path.Combine(AppPaths.Root, "consumo.json");
        try
        {
            if (File.Exists(_file)) _d = JsonSerializer.Deserialize<UsageData>(File.ReadAllText(_file)) ?? new();
        }
        catch { _d = new(); }
    }

    public int Count { get { lock (_lock) return _d.Recs.Count; } }
    public bool Scanning => Volatile.Read(ref _scanning) != 0;

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            var tmp = _file + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_d));
            File.Move(tmp, _file, true);
        }
        catch { /* el libro sigue en memoria */ }
    }

    // ───────── Escaneo ─────────
    /// <summary>Lee los mensajes de las conversaciones que cambiaron desde la última vez y anota su consumo.</summary>
    public async Task ScanAsync(Api api, string serverName, IEnumerable<SessionInfo> sessions, string? onlyId = null, CancellationToken ct = default)
    {
        if (onlyId == null && Interlocked.Exchange(ref _scanning, 1) == 1) return;
        if (onlyId == null) Changed?.Invoke();
        bool changed = false;
        try
        {
            foreach (var s in sessions)
            {
                if (ct.IsCancellationRequested) break;
                if (onlyId != null && s.Id != onlyId) continue;
                var k = serverName + "|" + s.Id;
                lock (_lock) { if (onlyId == null && _d.Scanned.TryGetValue(k, out var u) && u == s.Updated) continue; }
                try
                {
                    await ScanSessionAsync(api, serverName, s.Id, ct).ConfigureAwait(false);
                    lock (_lock) _d.Scanned[k] = s.Updated;
                    changed = true;
                }
                catch { /* se reintenta en el próximo escaneo */ }
            }
        }
        finally
        {
            if (onlyId == null) Interlocked.Exchange(ref _scanning, 0);
        }
        if (changed) { lock (_lock) Save(); }
        Changed?.Invoke();
    }

    private async Task ScanSessionAsync(Api api, string serverName, string id, CancellationToken ct)
    {
        string cursor = "";
        for (int page = 0; page < 30; page++)
        {
            var q = cursor.Length > 0 ? $"limit=100&cursor={Uri.EscapeDataString(cursor)}" : "order=desc&limit=100";
            var r = await api.GetAsync($"/api/session/{id}/message?{q}", ct).ConfigureAwait(false);
            var data = r.Arr("data");
            foreach (var m in data.Objects()) Record(serverName, m);
            var next = data.Count >= 100 ? r.Obj("cursor").Str("next") : "";
            if (next.Length == 0) break;
            cursor = next;
        }
    }

    private void Record(string serverName, JsonObject m)
    {
        if (m.Str("type") != "assistant") return;
        var tk = m.Obj("tokens");
        double cost = 0;
        try { cost = m["cost"] is JsonValue cv && cv.TryGetValue<double>(out var dv) ? dv : 0; } catch { }
        if (tk == null && cost == 0) return;
        var tm = m.Obj("time");
        long t = tm.Long("completed"); if (t == 0) t = tm.Long("created");
        var cache = tk.Obj("cache");
        var rec = new UsageRec
        {
            T = t, I = tk.Long("input"), O = tk.Long("output"), R = tk.Long("reasoning"),
            Cr = cache.Long("read"), Cw = cache.Long("write"), C = cost,
            M = m.Obj("model").Str("id"), S = serverName,
        };
        if (rec.T == 0 || rec.I + rec.O + rec.R + rec.Cr + rec.Cw == 0) return;
        lock (_lock) _d.Recs[serverName + "|" + m.Str("id")] = rec;
    }

    /// <summary>Fuerza a leer de nuevo todas las conversaciones en el próximo escaneo (los mensajes ya anotados no se duplican).</summary>
    public void ResetScanned() { lock (_lock) _d.Scanned.Clear(); }

    public void Clear()
    {
        lock (_lock) { _d = new(); Save(); }
        Changed?.Invoke();
    }

    // ───────── Resúmenes ─────────
    private List<UsageRec> All() { lock (_lock) return _d.Recs.Values.ToList(); }

    public UsageTotals Between(long from, long to)
    {
        var t = new UsageTotals();
        foreach (var r in All()) if (r.T >= from && r.T < to) t.Add(r);
        return t;
    }

    private static DateTime Day(DateTime d) => d.Date;
    /// <summary>Lunes de la semana de d (semana de lunes a domingo).</summary>
    public static DateTime Monday(DateTime d) => Day(d).AddDays(-(((int)d.DayOfWeek + 6) % 7));
    private static long Ms(DateTime d) => new DateTimeOffset(d).ToUnixTimeMilliseconds();

    public enum Kind { Semana, Mes, Anio }

    public List<UsagePeriod> Series(Kind kind, int count, DateTime? today = null)
    {
        var hoy = today ?? DateTime.Now;
        var es = new CultureInfo("es-CO");
        var all = All();
        var outp = new List<UsagePeriod>();
        for (int k = count - 1; k >= 0; k--)
        {
            DateTime a, b; string label;
            if (kind == Kind.Semana) { a = Monday(hoy).AddDays(-7 * k); b = a.AddDays(7); label = $"{a.Day}/{a.Month}"; }
            else if (kind == Kind.Mes)
            {
                a = new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-k); b = a.AddMonths(1);
                label = es.DateTimeFormat.GetAbbreviatedMonthName(a.Month).TrimEnd('.') + (a.Month == 1 || k == count - 1 ? " " + (a.Year % 100).ToString("00") : "");
            }
            else { a = new DateTime(hoy.Year - k, 1, 1); b = a.AddYears(1); label = a.Year.ToString(); }
            long f = Ms(a), to = Ms(b);
            var t = new UsageTotals();
            foreach (var r in all) if (r.T >= f && r.T < to) t.Add(r);
            outp.Add(new UsagePeriod(label, f, to, t));
        }
        return outp;
    }

    public (long From, long To) Range(Kind kind, DateTime? today = null)
    {
        var hoy = today ?? DateTime.Now;
        return kind switch
        {
            Kind.Semana => (Ms(Monday(hoy)), Ms(Monday(hoy).AddDays(7))),
            Kind.Mes => (Ms(new DateTime(hoy.Year, hoy.Month, 1)), Ms(new DateTime(hoy.Year, hoy.Month, 1).AddMonths(1))),
            _ => (Ms(new DateTime(hoy.Year, 1, 1)), Ms(new DateTime(hoy.Year + 1, 1, 1))),
        };
    }

    public List<(string Name, UsageTotals T)> GroupBy(long from, long to, Func<UsageRec, string> key)
    {
        var m = new Dictionary<string, UsageTotals>();
        foreach (var r in All())
        {
            if (r.T < from || r.T >= to) continue;
            var k = key(r);
            if (!m.TryGetValue(k, out var t)) m[k] = t = new UsageTotals();
            t.Add(r);
        }
        return m.Select(x => (x.Key, x.Value)).OrderByDescending(x => x.Value.Total).ToList();
    }

    public List<(string Name, UsageTotals T)> ByModel(long from, long to) => GroupBy(from, to, r => r.M.Length > 0 ? r.M : "desconocido");
    public List<(string Name, UsageTotals T)> ByServer(long from, long to) => GroupBy(from, to, r => r.S);

    /// <summary>Números abreviados: 1,2 k / 3,4 M / 1,50 G.</summary>
    public static string Fmt(long n)
    {
        var es = new CultureInfo("es-CO");
        if (n >= 1_000_000_000) return (n / 1e9).ToString("0.00", es) + " G";
        if (n >= 1_000_000) return (n / 1e6).ToString("0.0", es) + " M";
        if (n >= 1_000) return (n / 1e3).ToString("0.0", es) + " k";
        return n.ToString(es);
    }
}
