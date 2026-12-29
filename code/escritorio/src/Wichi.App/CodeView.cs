using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Wichi.App;

/// <summary>Qué clase de archivo es y, por tanto, cómo se muestra en la base de conocimiento.</summary>
public enum FileKind { Markdown, Html, Image, Code, Text, Binary }

public static class FileKinds
{
    private static readonly HashSet<string> CodeExt = new(StringComparer.OrdinalIgnoreCase)
    {
        ".js", ".mjs", ".cjs", ".jsx", ".ts", ".tsx", ".json", ".jsonc", ".css", ".scss", ".py", ".cs", ".java", ".kt", ".kts", ".c", ".h", ".cpp", ".hpp", ".go", ".rs", ".php", ".rb",
        ".sh", ".bash", ".ps1", ".bat", ".cmd", ".sql", ".yml", ".yaml", ".toml", ".ini", ".xml", ".csproj", ".gradle", ".lua", ".swift", ".dart", ".n", ".ñ", ".dockerfile",
    };
    private static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".log", ".csv", ".tsv", ".env", ".gitignore", ".cfg", ".conf", ".properties", ".rst" };
    private static readonly HashSet<string> ImgExt = new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico" };

    public static FileKind Of(string path)
    {
        var ext = Path.GetExtension(path);
        if (ext.Equals(".md", StringComparison.OrdinalIgnoreCase) || ext.Equals(".markdown", StringComparison.OrdinalIgnoreCase)) return FileKind.Markdown;
        if (ext.Equals(".html", StringComparison.OrdinalIgnoreCase) || ext.Equals(".htm", StringComparison.OrdinalIgnoreCase)) return FileKind.Html;
        if (ImgExt.Contains(ext)) return FileKind.Image;
        var name = Path.GetFileName(path);
        if (CodeExt.Contains(ext) || name.Equals("Dockerfile", StringComparison.OrdinalIgnoreCase)) return FileKind.Code;
        if (TextExt.Contains(ext)) return FileKind.Text;
        return IsBinary(path) ? FileKind.Binary : FileKind.Text;
    }

    /// <summary>Un archivo es binario si en sus primeros 4 KB hay bytes NUL.</summary>
    public static bool IsBinary(string path)
    {
        try
        {
            using var f = File.OpenRead(path); var buf = new byte[4096]; int n = f.Read(buf, 0, buf.Length);
            for (int i = 0; i < n; i++) if (buf[i] == 0) return true;
            return false;
        }
        catch { return true; }
    }

    public static string Label(string path)
    {
        var ext = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        return ext.Length == 0 ? "TXT" : ext;
    }

    public static string Icon(FileKind k, string path) => k switch
    {
        FileKind.Markdown => "MD", FileKind.Html => "HTML", FileKind.Image => "IMG", FileKind.Code => "⌘", FileKind.Text => "TXT", _ => "ARCH",
    };

    /// <summary>Solo los archivos «con formato» (Markdown y HTML) tienen vista con formato y vista de código.</summary>
    public static bool HasFormatted(FileKind k) => k is FileKind.Markdown or FileKind.Html;
}

/// <summary>Resaltado de sintaxis sencillo por expresiones regulares (sin dependencias): comentarios, cadenas, números, palabras clave, etiquetas.</summary>
public static class Highlighter
{
    private static readonly IBrush Comment = new SolidColorBrush(Color.Parse("#6A9955"));
    private static readonly IBrush Str = new SolidColorBrush(Color.Parse("#CE9178"));
    private static readonly IBrush Num = new SolidColorBrush(Color.Parse("#B5CEA8"));
    private static readonly IBrush Kw = new SolidColorBrush(Color.Parse("#569CD6"));
    private static readonly IBrush Tag = new SolidColorBrush(Color.Parse("#4EC9B0"));
    private static readonly IBrush Attr = new SolidColorBrush(Color.Parse("#9CDCFE"));
    private static readonly IBrush Fn = new SolidColorBrush(Color.Parse("#DCDCAA"));

    private const string CKw = "abstract|as|async|await|base|bool|break|case|catch|char|class|const|constructor|continue|default|delete|do|double|else|enum|export|extends|false|final|finally|float|for|foreach|from|fun|func|function|get|if|implements|import|in|int|interface|internal|is|let|long|namespace|new|null|nullptr|object|of|out|override|package|private|protected|public|readonly|record|ref|return|sealed|set|static|string|struct|super|switch|this|throw|true|try|type|typeof|undefined|using|val|var|virtual|void|while|with|yield|def|elif|except|lambda|None|True|False|pass|print|raise|self|and|or|not|fn|impl|mut|pub|use|mod|match|where|trait|echo|fi|then|done|esac|select|insert|update|from|where|create|table|into|values|join|on|order|by|group|limit";

    private static Regex Make(string lang)
    {
        lang = lang.ToLowerInvariant();
        switch (lang)
        {
            case ".html": case ".htm": case ".xml": case ".csproj":
                return new Regex(@"(?<c><!--.*?-->)|(?<t></?[A-Za-z][\w:-]*)|(?<a>\b[\w:-]+(?==))|(?<s>""[^""]*""|'[^']*')", RegexOptions.Singleline | RegexOptions.Compiled);
            case ".css": case ".scss":
                return new Regex(@"(?<c>/\*.*?\*/)|(?<s>""[^""]*""|'[^']*')|(?<n>#[0-9a-fA-F]{3,8}\b|\b\d+(\.\d+)?(px|em|rem|%|vh|vw|s|ms)?\b)|(?<a>[\w-]+(?=\s*:))|(?<k>@[\w-]+)", RegexOptions.Singleline | RegexOptions.Compiled);
            case ".json": case ".jsonc":
                return new Regex(@"(?<c>//[^\n]*)|(?<a>""(\\.|[^""\\])*""(?=\s*:))|(?<s>""(\\.|[^""\\])*"")|(?<n>-?\b\d+(\.\d+)?([eE][+-]?\d+)?\b)|(?<k>\b(true|false|null)\b)", RegexOptions.Compiled);
            case ".py": case ".sh": case ".bash": case ".ps1": case ".yml": case ".yaml": case ".toml": case ".ini": case ".rb":
                return new Regex(@"(?<c>#[^\n]*)|(?<s>""""""[\s\S]*?""""""|""(\\.|[^""\\\n])*""|'(\\.|[^'\\\n])*')|(?<n>\b\d+(\.\d+)?\b)|(?<k>\b(" + CKw + @")\b)|(?<f>\b[A-Za-z_]\w*(?=\())", RegexOptions.Compiled);
            case ".sql":
                return new Regex(@"(?<c>--[^\n]*|/\*.*?\*/)|(?<s>'(''|[^'])*')|(?<n>\b\d+(\.\d+)?\b)|(?<k>\b(" + CKw + @")\b)", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);
            default:   // familia C: js, ts, cs, java, kt, c, cpp, go, rs, php, swift, dart…
                return new Regex(@"(?<c>//[^\n]*|/\*.*?\*/)|(?<s>""(\\.|[^""\\\n])*""|'(\\.|[^'\\\n])*'|`(\\.|[^`\\])*`)|(?<n>\b0x[0-9a-fA-F]+\b|\b\d+(\.\d+)?\b)|(?<k>\b(" + CKw + @")\b)|(?<f>\b[A-Za-z_]\w*(?=\())", RegexOptions.Singleline | RegexOptions.Compiled);
        }
    }

    private static readonly Dictionary<string, Regex> Cache = new();
    public const int MaxLines = 2500;

    /// <summary>Texto con colores listo para mostrar (seleccionable). Si el archivo es enorme se muestra solo el principio.</summary>
    public static SelectableTextBlock Build(string code, string ext)
    {
        var tb = new SelectableTextBlock { FontFamily = Ui.Mono, FontSize = 13, Foreground = Ui.Text, TextWrapping = TextWrapping.NoWrap, LineHeight = 20 };
        code = code.Replace("\r\n", "\n").Replace("\t", "    ");
        int cut = 0, lines = 0; for (; cut < code.Length && lines < MaxLines; cut++) if (code[cut] == '\n') lines++;
        bool trimmed = cut < code.Length; if (trimmed) code = code[..cut];
        if (!Cache.TryGetValue(ext.ToLowerInvariant(), out var re)) Cache[ext.ToLowerInvariant()] = re = Make(ext);
        int pos = 0;
        foreach (Match m in re.Matches(code))
        {
            if (m.Length == 0) continue;
            if (m.Index > pos) tb.Inlines!.Add(new Run(code[pos..m.Index]));
            IBrush? col = null;
            foreach (var g in new[] { "c", "s", "n", "k", "t", "a", "f" }) if (m.Groups[g].Success) { col = g switch { "c" => Comment, "s" => Str, "n" => Num, "k" => Kw, "t" => Tag, "a" => Attr, _ => Fn }; break; }
            var r = new Run(m.Value) { Foreground = col ?? Ui.Text }; if (col == Comment) r.FontStyle = FontStyle.Italic;
            tb.Inlines!.Add(r); pos = m.Index + m.Length;
        }
        if (pos < code.Length) tb.Inlines!.Add(new Run(code[pos..]));
        if (trimmed) tb.Inlines!.Add(new Run($"\n\n… (se muestran las primeras {MaxLines} líneas; el archivo sigue completo en el disco)") { Foreground = Ui.Muted, FontStyle = FontStyle.Italic });
        return tb;
    }
}
