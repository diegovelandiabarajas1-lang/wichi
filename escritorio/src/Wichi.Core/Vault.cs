using System.Text;
using System.Text.RegularExpressions;

namespace Wichi.Core;

// ───────── Análisis de notas (formato de Obsidian) ─────────

/// <summary>Un enlace dentro de una nota. Kind: «wiki» ([[Nota#Título|alias]], ![[embed]]) o «md» ([texto](ruta.md#frag)).</summary>
public sealed record NoteLink(string Kind, string Raw, string Target, string? Heading, string? Block, string? Alias, bool Embed, int Index, int Length, int Line);

public sealed class ParsedNote
{
    public Dictionary<string, string> Frontmatter { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Tags { get; } = new();
    public List<string> Aliases { get; } = new();
    public List<NoteLink> Links { get; } = new();
    public List<(int Level, string Text, int Line)> Headings { get; } = new();
    public List<(string Id, int Line)> Blocks { get; } = new();
    public int FrontmatterEnd { get; set; }
}

public static class NoteParser
{
    private static readonly Regex Wiki = new(@"(!?)\[\[([^\[\]\r\n|#^]*)(?:#(\^?)([^\[\]\r\n|]*))?(?:\|([^\[\]\r\n]*))?\]\]", RegexOptions.Compiled);
    private static readonly Regex MdLink = new(@"(?<!\!)\[([^\]\r\n]*)\]\(\s*<?([^)\s>]+)>?(?:\s+""[^""]*"")?\s*\)", RegexOptions.Compiled);
    private static readonly Regex Tag = new(@"(?<![\p{L}\p{N}_/&])#([\p{L}\p{N}_/-]*[\p{L}][\p{L}\p{N}_/-]*)", RegexOptions.Compiled);
    private static readonly Regex Head = new(@"^(#{1,6})[ \t]+(.+?)[ \t]*#*[ \t]*$", RegexOptions.Compiled);
    private static readonly Regex BlockId = new(@"[ \t]\^([A-Za-z0-9-]+)[ \t]*$", RegexOptions.Compiled);

    /// <summary>Rangos (inicio, fin) de código en bloque (```) y en línea (`x`): los enlaces y etiquetas de ahí no cuentan.</summary>
    public static List<(int Start, int End)> CodeRanges(string text)
    {
        var res = new List<(int, int)>();
        int i = 0; bool inFence = false; int fenceStart = 0; string fence = "";
        while (i <= text.Length)
        {
            int nl = text.IndexOf('\n', i); int end = nl < 0 ? text.Length : nl;
            var line = text.AsSpan(i, end - i).TrimStart();
            if (!inFence && (line.StartsWith("```") || line.StartsWith("~~~"))) { inFence = true; fenceStart = i; fence = line.Slice(0, 3).ToString(); }
            else if (inFence && line.StartsWith(fence)) { inFence = false; res.Add((fenceStart, Math.Min(text.Length, end))); }
            else if (!inFence)
            {
                // código en línea dentro de esta línea
                int p = i;
                while (p < end)
                {
                    int a = text.IndexOf('`', p, end - p); if (a < 0) break;
                    int ticks = 1; while (a + ticks < end && text[a + ticks] == '`') ticks++;
                    var closer = new string('`', ticks);
                    int b = text.IndexOf(closer, a + ticks, end - (a + ticks), StringComparison.Ordinal);
                    if (b < 0) { p = a + ticks; continue; }
                    res.Add((a, b + ticks)); p = b + ticks;
                }
            }
            if (nl < 0) break;
            i = nl + 1;
        }
        if (inFence) res.Add((fenceStart, text.Length));
        return res;
    }

    private static bool InCode(List<(int Start, int End)> r, int index) { foreach (var (s, e) in r) if (index >= s && index < e) return true; return false; }

    private static int LineOf(string text, int index) { int n = 1; for (int i = 0; i < index && i < text.Length; i++) if (text[i] == '\n') n++; return n; }

    private static bool IsExternal(string url) =>
        url.StartsWith('#') || Regex.IsMatch(url, @"^[a-zA-Z][a-zA-Z0-9+.-]*:") || url.StartsWith("//");

    public static ParsedNote Parse(string text)
    {
        var note = new ParsedNote();
        text = text.Replace("\r\n", "\n");
        int bodyStart = 0;
        if (text.StartsWith("---\n"))
        {
            int close = text.IndexOf("\n---", 4, StringComparison.Ordinal);
            if (close > 0)
            {
                var block = text.Substring(4, close - 4);
                ParseFrontmatter(block, note);
                int after = text.IndexOf('\n', close + 1); bodyStart = after < 0 ? text.Length : after + 1;
            }
        }
        note.FrontmatterEnd = bodyStart;
        var code = CodeRanges(text);

        foreach (Match m in Wiki.Matches(text))
        {
            if (InCode(code, m.Index)) continue;
            var target = m.Groups[2].Value.Trim();
            var isBlock = m.Groups[3].Value == "^";
            var frag = m.Groups[4].Success ? m.Groups[4].Value.Trim() : null;
            var alias = m.Groups[5].Success ? m.Groups[5].Value.Trim() : null;
            note.Links.Add(new NoteLink("wiki", m.Value, target, isBlock ? null : frag, isBlock ? frag : null, alias, m.Groups[1].Value == "!", m.Index, m.Length, LineOf(text, m.Index)));
        }
        foreach (Match m in MdLink.Matches(text))
        {
            if (InCode(code, m.Index)) continue;
            var url = m.Groups[2].Value;
            if (IsExternal(url)) continue;
            string path = url, frag = "";
            int h = url.IndexOf('#'); if (h >= 0) { path = url[..h]; frag = url[(h + 1)..]; }
            try { path = Uri.UnescapeDataString(path); } catch { }
            if (!path.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) continue;
            note.Links.Add(new NoteLink("md", m.Value, path, frag.Length > 0 ? Uri.UnescapeDataString(frag) : null, null, m.Groups[1].Value, false, m.Index, m.Length, LineOf(text, m.Index)));
        }
        note.Links.Sort((a, b) => a.Index.CompareTo(b.Index));

        var linkRanges = note.Links.Select(l => (l.Index, l.Index + l.Length)).ToList();
        foreach (Match am in MdLink.Matches(text)) linkRanges.Add((am.Index, am.Index + am.Length));   // también los enlaces externos y las anclas
        var lines = text.Split('\n'); int offset = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            var ln = lines[i];
            if (offset >= bodyStart && !InCode(code, offset))
            {
                var hm = Head.Match(ln);
                if (hm.Success) note.Headings.Add((hm.Groups[1].Length, hm.Groups[2].Value.Trim(), i + 1));
                var bm = BlockId.Match(ln);
                if (bm.Success) note.Blocks.Add((bm.Groups[1].Value, i + 1));
                foreach (Match tm in Tag.Matches(ln))
                {
                    if (InCode(code, offset + tm.Index)) continue;
                    if (linkRanges.Any(r => offset + tm.Index >= r.Item1 && offset + tm.Index < r.Item2)) continue;   // «#Título» dentro de un enlace no es una etiqueta
                    if (hm.Success && tm.Index == 0) continue;
                    if (!note.Tags.Contains(tm.Groups[1].Value, StringComparer.OrdinalIgnoreCase)) note.Tags.Add(tm.Groups[1].Value);
                }
            }
            offset += ln.Length + 1;
        }
        return note;
    }

    private static void ParseFrontmatter(string block, ParsedNote note)
    {
        string? listKey = null;
        foreach (var raw in block.Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) continue;
            if (listKey != null && Regex.Match(line, @"^\s*-\s+(.*)$") is { Success: true } li) { AddList(note, listKey, li.Groups[1].Value); continue; }
            var m = Regex.Match(line, @"^([A-Za-z0-9_-]+)\s*:\s*(.*)$");
            if (!m.Success) { listKey = null; continue; }
            var key = m.Groups[1].Value; var val = m.Groups[2].Value.Trim();
            note.Frontmatter[key] = val;
            listKey = val.Length == 0 ? key : null;
            if (val.StartsWith('[') && val.EndsWith(']')) foreach (var x in val[1..^1].Split(',')) AddList(note, key, x);
            else if (val.Length > 0 && (key.Equals("tags", StringComparison.OrdinalIgnoreCase) || key.Equals("aliases", StringComparison.OrdinalIgnoreCase) || key.Equals("alias", StringComparison.OrdinalIgnoreCase)))
                foreach (var x in val.Split(key.StartsWith("tag", StringComparison.OrdinalIgnoreCase) ? new[] { ',', ' ' } : new[] { ',' })) AddList(note, key, x);
        }
    }

    private static void AddList(ParsedNote n, string key, string value)
    {
        var v = value.Trim().Trim('"', '\'').Trim();
        if (v.Length == 0) return;
        if (key.Equals("tags", StringComparison.OrdinalIgnoreCase) || key.Equals("tag", StringComparison.OrdinalIgnoreCase)) { v = v.TrimStart('#'); if (v.Length > 0 && !n.Tags.Contains(v, StringComparer.OrdinalIgnoreCase)) n.Tags.Add(v); }
        else if (key.Equals("aliases", StringComparison.OrdinalIgnoreCase) || key.Equals("alias", StringComparison.OrdinalIgnoreCase)) n.Aliases.Add(v);
    }

    /// <summary>Convierte los enlaces de Obsidian en enlaces Markdown comunes para la vista previa (wichi-nota: / wichi-roto:).</summary>
    public static string ToPreviewMarkdown(string text, Func<string, bool> exists)
    {
        text = text.Replace("\r\n", "\n");
        var p = Parse(text);
        var sb = new StringBuilder(); int pos = 0;
        foreach (var l in p.Links.Where(x => x.Kind == "wiki"))
        {
            sb.Append(text, pos, l.Index - pos);
            var label = l.Alias ?? (l.Target.Length > 0 ? l.Target : l.Heading ?? "") + (l.Heading != null && l.Target.Length > 0 ? " › " + l.Heading : "");
            if (l.Embed) label = "↳ " + (l.Alias ?? l.Target);
            var ok = l.Target.Length == 0 || exists(l.Target);
            sb.Append('[').Append(label.Replace("[", "(").Replace("]", ")")).Append("](").Append(ok ? "wichi-nota:" : "wichi-roto:").Append(Uri.EscapeDataString(l.Target)).Append(')');
            pos = l.Index + l.Length;
        }
        sb.Append(text, pos, text.Length - pos);
        return sb.ToString();
    }
}

// ───────── La bóveda ─────────

public sealed record NoteInfo(string Rel, string Name, string Folder, DateTime Modified);
public sealed record Backlink(string From, NoteLink Link, string Context);
public sealed record BrokenLink(string From, NoteLink Link);
public sealed record SearchHit(string Rel, int Line, string Snippet);
public sealed class VaultException : Exception { public VaultException(string m) : base(m) { } }

/// <summary>
/// Una carpeta de notas en Markdown compatible con Obsidian (con o sin carpeta «.obsidian»). Lee, enlaza, busca, renombra con
/// actualización de enlaces y manda a la papelera de la propia bóveda (.trash, como hace Obsidian). Nada sale del equipo.
/// </summary>
public sealed class Vault
{
    public string Root { get; }
    public IReadOnlyList<NoteInfo> Notes => _notes;
    private List<NoteInfo> _notes = new();
    private readonly Dictionary<string, ParsedNote> _parsed = new(StringComparer.OrdinalIgnoreCase);
    private static readonly string[] Skip = { ".obsidian", ".trash", ".git", "node_modules", ".wichi" };

    private Vault(string root) { Root = Path.GetFullPath(root); }

    public static Vault Open(string root)
    {
        if (!Directory.Exists(root)) throw new VaultException("La carpeta no existe: " + root);
        var v = new Vault(root); v.Rescan(); return v;
    }

    public bool IsObsidianVault => Directory.Exists(Path.Combine(Root, ".obsidian"));

    private static string Norm(string rel) => rel.Replace('\\', '/').Trim('/');

    /// <summary>Ruta absoluta de una nota; rechaza cualquier cosa que salga de la bóveda (.., rutas absolutas, enlaces simbólicos hacia fuera).</summary>
    public string Full(string rel)
    {
        rel = Norm(rel);
        if (rel.Length == 0 || Path.IsPathRooted(rel) || rel.Contains('\0') || rel.Split('/').Any(s => s == ".." || s.Contains(':')))
            throw new VaultException("Ruta no válida (debe quedar dentro de la bóveda): " + rel);
        var full = Path.GetFullPath(Path.Combine(Root, rel));
        var root = Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new VaultException("Ruta fuera de la bóveda: " + rel);
        return full;
    }

    public void Rescan()
    {
        var list = new List<NoteInfo>();
        void Walk(string dir)
        {
            foreach (var d in Directory.EnumerateDirectories(dir))
            {
                var n = Path.GetFileName(d);
                if (Skip.Contains(n, StringComparer.OrdinalIgnoreCase)) continue;
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;   // no seguimos enlaces simbólicos
                Walk(d);
            }
            foreach (var f in Directory.EnumerateFiles(dir, "*.md"))
            {
                var rel = Norm(Path.GetRelativePath(Root, f));
                list.Add(new NoteInfo(rel, Path.GetFileNameWithoutExtension(f), Norm(Path.GetDirectoryName(rel) ?? ""), File.GetLastWriteTime(f)));
            }
        }
        Walk(Root);
        _notes = list.OrderBy(n => n.Rel, StringComparer.OrdinalIgnoreCase).ToList();
        _parsed.Clear();
        foreach (var n in _notes) _parsed[n.Rel] = NoteParser.Parse(ReadSafe(n.Rel));
    }

    private string ReadSafe(string rel) { try { return File.ReadAllText(Full(rel)); } catch { return ""; } }
    public string Read(string rel) => File.ReadAllText(Full(rel));
    public ParsedNote? Parsed(string rel) => _parsed.TryGetValue(Norm(rel), out var p) ? p : null;
    public bool Exists(string rel) => _notes.Any(n => n.Rel.Equals(Norm(rel), StringComparison.OrdinalIgnoreCase));

    // ── Resolución de enlaces ──
    /// <summary>Nota a la que apunta un enlace. Como en Obsidian: por nombre (sin .md), por ruta o por alias; si hay varias, la de la misma carpeta y luego la de ruta más corta.</summary>
    public NoteInfo? Resolve(string target, string fromRel)
    {
        var t = Norm(target.Replace("%20", " "));
        if (t.Length == 0) return _notes.FirstOrDefault(n => n.Rel.Equals(Norm(fromRel), StringComparison.OrdinalIgnoreCase));
        if (t.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) t = t[..^3];
        var fromFolder = Norm(Path.GetDirectoryName(Norm(fromRel)) ?? "");
        IEnumerable<NoteInfo> cands;
        if (t.Contains('/'))
        {
            // ruta relativa a la bóveda o a la carpeta de la nota que enlaza
            var rel = new[] { t, Norm(Path.GetRelativePath(Root, Path.GetFullPath(Path.Combine(Root, fromFolder, t)))) };
            cands = _notes.Where(n => rel.Any(r => NoNoExt(n.Rel).Equals(r, StringComparison.OrdinalIgnoreCase)) || NoNoExt(n.Rel).EndsWith("/" + t, StringComparison.OrdinalIgnoreCase));
        }
        else cands = _notes.Where(n => n.Name.Equals(t, StringComparison.OrdinalIgnoreCase));
        var list = cands.ToList();
        if (list.Count == 0) list = _notes.Where(n => _parsed.TryGetValue(n.Rel, out var p) && p.Aliases.Contains(t, StringComparer.OrdinalIgnoreCase)).ToList();
        if (list.Count == 0) return null;
        return list.OrderByDescending(n => n.Folder.Equals(fromFolder, StringComparison.OrdinalIgnoreCase)).ThenBy(n => n.Rel.Length).ThenBy(n => n.Rel, StringComparer.OrdinalIgnoreCase).First();
    }

    private static string NoNoExt(string rel) => rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? rel[..^3] : rel;

    public List<Backlink> Backlinks(string rel)
    {
        rel = Norm(rel);
        var res = new List<Backlink>();
        foreach (var n in _notes)
        {
            if (n.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase)) continue;
            var lines = (string[]?)null;
            foreach (var l in _parsed[n.Rel].Links)
                if (Resolve(l.Target, n.Rel)?.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase) == true)
                {
                    lines ??= ReadSafe(n.Rel).Replace("\r\n", "\n").Split('\n');
                    res.Add(new Backlink(n.Rel, l, l.Line - 1 < lines.Length ? lines[l.Line - 1].Trim() : ""));
                }
        }
        return res;
    }

    public List<BrokenLink> Broken()
    {
        var res = new List<BrokenLink>();
        foreach (var n in _notes)
            foreach (var l in _parsed[n.Rel].Links)
                if (l.Target.Length > 0 && Resolve(l.Target, n.Rel) == null) res.Add(new BrokenLink(n.Rel, l));
        return res;
    }

    public List<SearchHit> Search(string query, int max = 100)
    {
        var res = new List<SearchHit>();
        query = query.Trim(); if (query.Length == 0) return res;
        foreach (var n in _notes)
        {
            if (n.Rel.Contains(query, StringComparison.OrdinalIgnoreCase)) res.Add(new SearchHit(n.Rel, 0, n.Rel));
            var lines = ReadSafe(n.Rel).Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length && res.Count < max; i++)
                if (lines[i].Contains(query, StringComparison.OrdinalIgnoreCase)) res.Add(new SearchHit(n.Rel, i + 1, lines[i].Trim().Length > 140 ? lines[i].Trim()[..140] + "…" : lines[i].Trim()));
            if (res.Count >= max) break;
        }
        return res;
    }

    public IEnumerable<string> AllTags() => _parsed.Values.SelectMany(p => p.Tags).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.OrdinalIgnoreCase);

    // ── Escritura ──
    /// <summary>Guarda una nota (de forma atómica). Crea las carpetas que falten.</summary>
    public void Write(string rel, string text)
    {
        rel = Norm(rel); if (!rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) rel += ".md";
        var full = Full(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var tmp = full + ".wichi-tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        File.Move(tmp, full, true);
        _parsed[rel] = NoteParser.Parse(text);
        if (!Exists(rel)) { _notes.Add(new NoteInfo(rel, Path.GetFileNameWithoutExtension(rel), Norm(Path.GetDirectoryName(rel) ?? ""), DateTime.Now)); _notes = _notes.OrderBy(n => n.Rel, StringComparer.OrdinalIgnoreCase).ToList(); }
    }

    private static string SafeFileName(string name)
    {
        var bad = Path.GetInvalidFileNameChars().Concat(new[] { '#', '^', '[', ']', '|' }).ToArray();
        var s = new string(name.Where(c => !bad.Contains(c)).ToArray()).Trim().TrimEnd('.');
        return s;
    }

    /// <summary>Crea una nota nueva. Falla si ya existe (nunca pisa nada).</summary>
    public NoteInfo Create(string folder, string title, string? content = null)
    {
        var name = SafeFileName(title); if (name.Length == 0) throw new VaultException("El nombre de la nota no es válido.");
        var rel = Norm((Norm(folder).Length > 0 ? Norm(folder) + "/" : "") + name + ".md");
        if (File.Exists(Full(rel))) throw new VaultException("Ya existe una nota con ese nombre: " + rel);
        Write(rel, content ?? "# " + name + "\n\n");
        return _notes.First(n => n.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Manda la nota a la papelera de la bóveda (carpeta .trash, como Obsidian). No borra nada de forma definitiva.</summary>
    public string Trash(string rel)
    {
        rel = Norm(rel); var src = Full(rel);
        if (!File.Exists(src)) throw new VaultException("No existe: " + rel);
        var dest = Path.Combine(Root, ".trash", rel.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        if (File.Exists(dest)) dest = Path.Combine(Path.GetDirectoryName(dest)!, Path.GetFileNameWithoutExtension(dest) + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".md");
        File.Move(src, dest);
        _notes.RemoveAll(n => n.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase)); _parsed.Remove(rel);
        return Norm(Path.GetRelativePath(Root, dest));
    }

    /// <summary>Renombra o mueve una nota y, si se pide, reescribe los enlaces de las demás notas que la apuntan. Devuelve cuántas notas se actualizaron.</summary>
    public int Rename(string oldRel, string newRel, bool updateLinks = true)
    {
        oldRel = Norm(oldRel); newRel = Norm(newRel);
        if (!newRel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) newRel += ".md";
        var src = Full(oldRel); var dst = Full(newRel);
        if (!File.Exists(src)) throw new VaultException("No existe: " + oldRel);
        if (File.Exists(dst) && !oldRel.Equals(newRel, StringComparison.OrdinalIgnoreCase)) throw new VaultException("Ya existe: " + newRel);
        var old = _notes.First(n => n.Rel.Equals(oldRel, StringComparison.OrdinalIgnoreCase));
        var pending = new List<(string Rel, string Text)>();
        if (updateLinks)
        {
            string newBase = Path.GetFileNameWithoutExtension(newRel);
            foreach (var n in _notes)
            {
                var text = ReadSafe(n.Rel).Replace("\r\n", "\n");
                var parsed = _parsed[n.Rel];
                var sb = new StringBuilder(); int pos = 0; bool changed = false;
                foreach (var l in parsed.Links)
                {
                    var hit = Resolve(l.Target, n.Rel);
                    if (hit == null || !hit.Rel.Equals(old.Rel, StringComparison.OrdinalIgnoreCase)) continue;
                    // un enlace por ALIAS ([[Ocurrencias]]) sigue valiendo tras renombrar: no se toca
                    if (l.Kind == "wiki" && l.Target.Length > 0 && !NoNoExt(Norm(l.Target)).Equals(old.Name, StringComparison.OrdinalIgnoreCase) && !NoNoExt(old.Rel).EndsWith(NoNoExt(Norm(l.Target)), StringComparison.OrdinalIgnoreCase)) continue;
                    var from = n.Rel.Equals(old.Rel, StringComparison.OrdinalIgnoreCase) ? newRel : n.Rel;
                    string repl;
                    if (l.Kind == "wiki")
                    {
                        var usedPath = l.Target.Contains('/');
                        var othersWithName = _notes.Count(x => !x.Rel.Equals(old.Rel, StringComparison.OrdinalIgnoreCase) && x.Name.Equals(newBase, StringComparison.OrdinalIgnoreCase));
                        var tgt = (usedPath || othersWithName > 0) ? NoNoExt(newRel) : newBase;
                        repl = (l.Embed ? "!" : "") + "[[" + tgt + (l.Heading != null ? "#" + l.Heading : l.Block != null ? "#^" + l.Block : "") + (l.Alias != null ? "|" + l.Alias : "") + "]]";
                    }
                    else
                    {
                        var relPath = Path.GetRelativePath(Path.GetDirectoryName(Full(from))!, dst).Replace('\\', '/');
                        repl = "[" + (l.Alias ?? "") + "](" + Uri.EscapeUriString(relPath) + (l.Heading != null ? "#" + Uri.EscapeDataString(l.Heading) : "") + ")";
                    }
                    sb.Append(text, pos, l.Index - pos).Append(repl); pos = l.Index + l.Length; changed = true;
                }
                if (changed) { sb.Append(text, pos, text.Length - pos); pending.Add((n.Rel, sb.ToString())); }
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        File.Move(src, dst);
        int updated = 0;
        foreach (var (rel, text) in pending)
        {
            var target = rel.Equals(oldRel, StringComparison.OrdinalIgnoreCase) ? newRel : rel;
            File.WriteAllText(Full(target), text, new UTF8Encoding(false)); updated++;
        }
        Rescan();
        return updated;
    }

    // ── Crear una bóveda nueva ──
    public static Vault CreateNew(string parentDir, string name)
    {
        var folder = SafeFileName(name); if (folder.Length == 0) throw new VaultException("El nombre no es válido.");
        var root = Path.Combine(parentDir, folder);
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any()) throw new VaultException("Esa carpeta ya existe y no está vacía: " + root);
        Directory.CreateDirectory(Path.Combine(root, ".obsidian"));
        File.WriteAllText(Path.Combine(root, ".obsidian", "app.json"), "{}\n");
        File.WriteAllText(Path.Combine(root, ".obsidian", "appearance.json"), "{}\n");
        var v = Open(root);
        v.Write("Bienvenida.md",
            "# Bienvenida\n\nEsta es tu base de conocimiento. Cada nota es un archivo Markdown dentro de esta carpeta, y es compatible con Obsidian.\n\n" +
            "- Enlaza notas con dobles corchetes: [[Mi primera nota]] (aún no existe: haz clic para crearla).\n" +
            "- Apunta a un título o a un párrafo: [[Mi primera nota#Ideas]] · [[Mi primera nota#^parrafo]]\n" +
            "- Usa etiquetas como #inicio y un alias con [[Mi primera nota|esta nota]].\n" +
            "- El panel «Enlaces entrantes» te muestra quién enlaza a la nota que tienes abierta.\n\n" +
            "Puedes pedirle al agente que lea o escriba notas aquí si le das acceso desde «Base de conocimiento».\n");
        return v;
    }

    /// <summary>Si la carpeta tiene .obsidian es una bóveda de Obsidian; si no, es solo una carpeta con notas.</summary>
    public static bool LooksLikeVault(string dir) => Directory.Exists(dir) && (Directory.Exists(Path.Combine(dir, ".obsidian")) || Directory.EnumerateFiles(dir, "*.md", SearchOption.AllDirectories).Take(1).Any());

    /// <summary>Bóvedas que Obsidian ya conoce (lee su obsidian.json) y carpetas habituales. Solo rutas: no abre ni muestra nada de dentro.</summary>
    /// <summary>Solo para pruebas: evita leer el obsidian.json real (y las carpetas habituales) para que las capturas no muestren bóvedas reales.</summary>
    public static string? TestObsidianJson { get; set; }
    public static string[]? TestRoots { get; set; }

    public static List<string> Candidates(string? obsidianJson = null, IEnumerable<string>? extraRoots = null)
    {
        obsidianJson ??= TestObsidianJson; extraRoots ??= TestRoots;
        var res = new List<string>();
        try
        {
            // En macOS Obsidian guarda su configuración en «Library/Application Support»; .NET daría «~/.config», donde no está.
            var datos = OperatingSystem.IsMacOS()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support")
                : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            obsidianJson ??= Path.Combine(datos, "obsidian", "obsidian.json");
            if (File.Exists(obsidianJson) && System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(obsidianJson)) is { } n && n["vaults"] is System.Text.Json.Nodes.JsonObject vs)
                foreach (var kv in vs) if (kv.Value?["path"]?.GetValue<string>() is { Length: > 0 } p && Directory.Exists(p)) res.Add(Path.GetFullPath(p));
        }
        catch { }
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        foreach (var root in (extraRoots ?? new[] { docs, Path.Combine(docs, "Obsidian"), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) }))
        {
            try
            {
                if (!Directory.Exists(root)) continue;
                if (Directory.Exists(Path.Combine(root, ".obsidian"))) res.Add(Path.GetFullPath(root));
                foreach (var d in Directory.EnumerateDirectories(root)) if (Directory.Exists(Path.Combine(d, ".obsidian"))) res.Add(Path.GetFullPath(d));
            }
            catch { }
        }
        return res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Entre los archivos de una carpeta recién extraída, la raíz de la bóveda: la carpeta más cercana a la raíz que tiene «.obsidian»; si no hay, la propia carpeta.</summary>
    public static string FindRoot(string extractedDir)
    {
        var q = new Queue<(string Dir, int Depth)>(); q.Enqueue((extractedDir, 0));
        while (q.Count > 0)
        {
            var (d, depth) = q.Dequeue();
            if (Directory.Exists(Path.Combine(d, ".obsidian"))) return d;
            if (depth >= 4) continue;
            try { foreach (var s in Directory.EnumerateDirectories(d)) q.Enqueue((s, depth + 1)); } catch { }
        }
        // sin .obsidian: si hay una sola carpeta hija y nada más, se baja a ella
        var entries = Directory.EnumerateFileSystemEntries(extractedDir).ToList();
        return entries.Count == 1 && Directory.Exists(entries[0]) ? entries[0] : extractedDir;
    }
}
