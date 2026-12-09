using System.Text;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Quality;

/// <summary>
/// Counts physical non-comment code lines across C-style, shell, PowerShell, and Python sources.
/// Split from SourceSizeChecker to keep each class single-purpose and under 400 lines.
/// </summary>
internal static partial class SourceLineCounter
{
    private static readonly HashSet<string> CStyleExtensions = new(
        [".cs", ".js", ".jsx", ".ts", ".tsx", ".mjs", ".cjs", ".css", ".scss", ".sql"],
        StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\b(?:return|throw|case|yield)$", RegexOptions.CultureInvariant)]
    private static partial Regex RegexKeywordTail();

    [GeneratedRegex(@"<<(?!<)(-?)\s*(['""]?)([A-Za-z_][\w-]*)\2", RegexOptions.CultureInvariant)]
    private static partial Regex ShellHereDocRegex();

    [GeneratedRegex(@"\$[A-Za-z_0-9]*\$", RegexOptions.CultureInvariant)]
    private static partial Regex SqlDollarTagRegex();

    internal static int CountLines(string relPath, byte[] data)
    {
        var text = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
        var ext = Path.GetExtension(relPath).ToLowerInvariant();
        if (ext == ".py") return CountPythonLines(text);
        if (CStyleExtensions.Contains(ext)) return CountCLines(text, ext);
        return CountShellLines(text, powershell: ext == ".ps1");
    }

    private static int CountCLines(string text, string suffix)
    {
        var lineMarker = suffix == ".sql" ? "--" : suffix == ".css" ? null : "//";
        var block = 0;
        string? delimiter = null;
        var verbatim = false;
        var count = 0;

        foreach (var line in SplitLines(text))
        {
            var i = 0;
            var code = delimiter is not null && !string.IsNullOrWhiteSpace(line);
            while (i < line.Length)
            {
                if (block > 0)
                {
                    if (suffix is ".sql" or ".scss" && line.AsSpan(i).StartsWith("/*")) { block++; i += 2; }
                    else if (line.AsSpan(i).StartsWith("*/")) { block--; i += 2; }
                    else i++;
                    continue;
                }
                if (delimiter is not null)
                {
                    if (line.AsSpan(i).StartsWith(delimiter))
                    {
                        i += delimiter.Length;
                        if (verbatim && line.AsSpan(i).StartsWith(delimiter)) i += delimiter.Length;
                        else { delimiter = null; verbatim = false; }
                    }
                    else if (line[i] == '\\' && !verbatim && delimiter.Length == 1) i += 2;
                    else i++;
                    continue;
                }
                if (line.AsSpan(i).StartsWith("/*")) { block = 1; i += 2; }
                else if (lineMarker is not null && line.AsSpan(i).StartsWith(lineMarker)) break;
                else if (char.IsWhiteSpace(line[i])) i++;
                else
                {
                    code = true;
                    if (suffix == ".cs" && line.AsSpan(i).StartsWith("\"\"\""))
                    {
                        var endQuote = i;
                        while (endQuote < line.Length && line[endQuote] == '"') endQuote++;
                        delimiter = line[i..endQuote];
                        i = endQuote;
                    }
                    else if (suffix == ".sql" && SqlDollarTagRegex().Match(line, i) is { Success: true } m && m.Index == i)
                    {
                        delimiter = m.Value;
                        i += delimiter.Length;
                    }
                    else if (suffix is ".js" or ".jsx" or ".mjs" or ".cjs" or ".ts" or ".tsx" && line[i] == '/' && TryRegexEnd(line, i, out var rEnd))
                    {
                        i = rEnd;
                    }
                    else if (line[i] is '"' or '\'' or '`')
                    {
                        delimiter = line[i].ToString();
                        verbatim = suffix == ".cs" && line[i] == '"' && ((i > 0 && line[i - 1] == '@') || (i > 1 && line[(i - 2)..i] == "@$"));
                        i++;
                    }
                    else i++;
                }
            }
            if (code) count++;
            if (delimiter is "'" or "\"" && !verbatim && suffix != ".sql" && !line.EndsWith('\\')) delimiter = null;
        }
        return count;
    }

    private static bool TryRegexEnd(string line, int start, out int end)
    {
        end = 0;
        var prev = line[..start].TrimEnd();
        if (prev.Length > 0 && !"=(:,[!&|?{;".Contains(prev[^1]) && !RegexKeywordTail().IsMatch(prev)) return false;
        var inGroup = false;
        for (var i = start + 1; i < line.Length; i++)
        {
            if (line[i] == '\\') { i++; continue; }
            if (line[i] == '[') inGroup = true;
            else if (line[i] == ']') inGroup = false;
            else if (line[i] == '/' && !inGroup) { end = i + 1; return true; }
        }
        return false;
    }

    private static int CountShellLines(string text, bool powershell)
    {
        var terminators = new List<string>();
        var block = 0;
        var count = 0;
        foreach (var line in SplitLines(text))
        {
            var stripped = line.Trim();
            if (terminators.Count > 0)
            {
                if (stripped.Length > 0) count++;
                if (line.TrimStart('\t') == terminators[0]) terminators.RemoveAt(0);
                continue;
            }
            if (powershell && (block > 0 || stripped.StartsWith("<#", StringComparison.Ordinal)))
            {
                if (block == 0) { block = 1; stripped = stripped[2..]; }
                var end = stripped.IndexOf("#>", StringComparison.Ordinal);
                if (end < 0) continue;
                block = 0;
                stripped = stripped[(end + 2)..].Trim();
            }
            if (stripped.Length == 0 || stripped.StartsWith('#')) continue;
            count++;
            if (powershell)
            {
                if (stripped.EndsWith("@'", StringComparison.Ordinal)) terminators.Add("'@");
                else if (stripped.EndsWith("@\"", StringComparison.Ordinal)) terminators.Add("\"@");
            }
            else
            {
                foreach (Match m in ShellHereDocRegex().Matches(line)) terminators.Add(m.Groups[3].Value);
            }
        }
        return count;
    }

    private static int CountPythonLines(string text)
    {
        var count = 0;
        string? triple = null;
        foreach (var raw in SplitLines(text))
        {
            var trimmed = raw.Trim();
            if (triple is not null) { if (trimmed.Contains(triple, StringComparison.Ordinal)) triple = null; continue; }
            if (trimmed.Length == 0 || trimmed.StartsWith('#')) continue;
            if (trimmed.StartsWith("\"\"\"", StringComparison.Ordinal) || trimmed.StartsWith("'''", StringComparison.Ordinal))
            {
                var marker = trimmed[..3];
                if (trimmed.Length == 3 || !trimmed[3..].Contains(marker, StringComparison.Ordinal)) triple = marker;
                continue;
            }
            count++;
        }
        return count;
    }

    private static string[] SplitLines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
}
