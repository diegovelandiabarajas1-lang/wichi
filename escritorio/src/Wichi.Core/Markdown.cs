using System.Text.RegularExpressions;

namespace Wichi.Core;

public enum InlineKind { Text, Bold, Italic, Strike, Code, Link }
public record InlineSpan(InlineKind Kind, string Text, string? Url = null);

public abstract record MdBlock;
public record MdParagraph(List<InlineSpan> Spans) : MdBlock;
public record MdHeading(int Level, List<InlineSpan> Spans) : MdBlock;
public record MdBullet(int Indent, List<InlineSpan> Spans) : MdBlock;
public record MdOrdered(int Indent, string Number, List<InlineSpan> Spans) : MdBlock;
public record MdQuote(List<InlineSpan> Spans) : MdBlock;
public record MdCode(string Language, string Code) : MdBlock;
public record MdTable(List<List<List<InlineSpan>>> Rows) : MdBlock;
public record MdRule : MdBlock;

/// <summary>Markdown: código, títulos, listas (números y sangría), citas, tablas, **negrita**, *cursiva*, `código`, ~~tachado~~ y enlaces.</summary>
public static class MarkdownParser
{
    private static readonly Regex Heading = new(@"^(#{1,6})\s+(.*)$");
    private static readonly Regex Bullet = new(@"^(\s*)[-*+]\s+(.*)$");
    private static readonly Regex Ordered = new(@"^(\s*)(\d+)[.)]\s+(.*)$");
    private static readonly Regex Quote = new(@"^>\s?(.*)$");
    private static readonly Regex TableSep = new(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$");
    private static readonly Regex Rule = new(@"^\s*([-*_])\s*\1\s*\1[\s\-*_]*$");
    private static readonly Regex LinkRe = new(@"^\[([^\]]+)\]\(([^)]+)\)");

    private static bool IsTableRow(string l) => l.Contains('|') && l.Trim().Length > 1;

    private static List<string> SplitRow(string l)
    {
        var t = l.Trim();
        if (t.StartsWith('|')) t = t[1..];
        if (t.EndsWith('|')) t = t[..^1];
        return t.Split('|').Select(x => x.Trim()).ToList();
    }

    public static List<MdBlock> Parse(string text)
    {
        var blocks = new List<MdBlock>();
        var parts = text.Split("```");
        for (int p = 0; p < parts.Length; p++)
        {
            var part = parts[p];
            if (p % 2 == 1)
            {
                var nl = part.IndexOf('\n');
                var first = nl >= 0 ? part[..nl].Trim() : "";
                var lang = first.Length is > 0 and < 20 && !first.Contains(' ') ? first : "";
                var code = nl >= 0 ? part[(nl + 1)..] : part;
                blocks.Add(new MdCode(lang, code.TrimEnd()));
            }
            else if (!string.IsNullOrWhiteSpace(part))
            {
                ParseLines(part.Trim('\n').Split('\n'), blocks);
            }
        }
        return blocks;
    }

    private static void ParseLines(string[] lines, List<MdBlock> blocks)
    {
        int i = 0;
        var para = new List<string>();
        void Flush()
        {
            if (para.Count > 0) { blocks.Add(new MdParagraph(Inline(string.Join("\n", para)))); para.Clear(); }
        }
        while (i < lines.Length)
        {
            var line = lines[i].TrimEnd('\r');
            if (IsTableRow(line) && i + 1 < lines.Length && TableSep.IsMatch(lines[i + 1]) && lines[i + 1].Contains('-'))
            {
                Flush();
                var rows = new List<List<List<InlineSpan>>> { SplitRow(line).Select(Inline).ToList() };
                int j = i + 2;
                while (j < lines.Length && IsTableRow(lines[j])) { rows.Add(SplitRow(lines[j]).Select(Inline).ToList()); j++; }
                blocks.Add(new MdTable(rows));
                i = j;
                continue;
            }
            Match m;
            if (string.IsNullOrWhiteSpace(line)) { Flush(); }
            else if (Rule.IsMatch(line)) { Flush(); blocks.Add(new MdRule()); }
            else if ((m = Heading.Match(line)).Success) { Flush(); blocks.Add(new MdHeading(m.Groups[1].Length, Inline(m.Groups[2].Value))); }
            else if ((m = Bullet.Match(line)).Success) { Flush(); blocks.Add(new MdBullet(m.Groups[1].Length, Inline(m.Groups[2].Value))); }
            else if ((m = Ordered.Match(line)).Success) { Flush(); blocks.Add(new MdOrdered(m.Groups[1].Length, m.Groups[2].Value, Inline(m.Groups[3].Value))); }
            else if ((m = Quote.Match(line)).Success) { Flush(); blocks.Add(new MdQuote(Inline(m.Groups[1].Value))); }
            else para.Add(line);
            i++;
        }
        Flush();
    }

    public static List<InlineSpan> Inline(string s)
    {
        var o = new List<InlineSpan>();
        var buf = new System.Text.StringBuilder();
        void Out() { if (buf.Length > 0) { o.Add(new InlineSpan(InlineKind.Text, buf.ToString())); buf.Clear(); } }
        int i = 0;
        while (i < s.Length)
        {
            if (s.AsSpan(i).StartsWith("**") || s.AsSpan(i).StartsWith("__"))
            {
                var tag = s.Substring(i, 2);
                var j = s.IndexOf(tag, i + 2, StringComparison.Ordinal);
                if (j > 0) { Out(); o.Add(new InlineSpan(InlineKind.Bold, s[(i + 2)..j])); i = j + 2; continue; }
            }
            if (s.AsSpan(i).StartsWith("~~"))
            {
                var j = s.IndexOf("~~", i + 2, StringComparison.Ordinal);
                if (j > 0) { Out(); o.Add(new InlineSpan(InlineKind.Strike, s[(i + 2)..j])); i = j + 2; continue; }
            }
            if (s[i] == '*' && i + 1 < s.Length && s[i + 1] != ' ')
            {
                var j = s.IndexOf('*', i + 1);
                if (j > i + 1 && s[j - 1] != ' ') { Out(); o.Add(new InlineSpan(InlineKind.Italic, s[(i + 1)..j])); i = j + 1; continue; }
            }
            if (s[i] == '`')
            {
                var j = s.IndexOf('`', i + 1);
                if (j > 0) { Out(); o.Add(new InlineSpan(InlineKind.Code, s[(i + 1)..j])); i = j + 1; continue; }
            }
            if (s[i] == '[')
            {
                var m = LinkRe.Match(s[i..]);
                if (m.Success) { Out(); o.Add(new InlineSpan(InlineKind.Link, m.Groups[1].Value, m.Groups[2].Value)); i += m.Length; continue; }
            }
            buf.Append(s[i]);
            i++;
        }
        Out();
        return o;
    }
}
