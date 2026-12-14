using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Net.Code.ADONet.Site;

/// <summary>
/// Colors code blocks at build time, so pages need no highlighting script. Covers the languages the documentation
/// uses (C#, SQL, shell, PowerShell, JSON and XML) with a few token classes: keyword, type, string, comment, number.
/// </summary>
internal static partial class Highlighter
{
    private static readonly Dictionary<string, Regex> Languages = new(StringComparer.OrdinalIgnoreCase)
    {
        ["csharp"] = CSharp(),
        ["cs"] = CSharp(),
        ["c#"] = CSharp(),
        ["bash"] = Shell(),
        ["sh"] = Shell(),
        ["shell"] = Shell(),
        ["console"] = Shell(),
        ["powershell"] = PowerShell(),
        ["pwsh"] = PowerShell(),
        ["ps1"] = PowerShell(),
        ["json"] = Json(),
        ["xml"] = Xml(),
        ["html"] = Xml(),
        ["sql"] = Sql(),
    };

    /// <summary>Whether the highlighter knows the language.</summary>
    public static bool Knows(string language) => Languages.ContainsKey(language);

    /// <summary>Returns the code as HTML, with <c>&lt;span class="tok-…"&gt;</c> around each recognised token.</summary>
    public static string ToHtml(string code, string? language)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (language is null || !Languages.TryGetValue(language, out var pattern))
        {
            return WebUtility.HtmlEncode(code);
        }

        var html = new StringBuilder(code.Length * 2);
        var position = 0;
        foreach (Match match in pattern.Matches(code))
        {
            html.Append(WebUtility.HtmlEncode(code[position..match.Index]));
            var kind = match.Groups.Keys.FirstOrDefault(name => !char.IsDigit(name[0]) && match.Groups[name].Success);
            var text = WebUtility.HtmlEncode(match.Value);
            html.Append(kind is null ? text : $"<span class=\"tok-{kind}\">{text}</span>");
            position = match.Index + match.Length;
        }

        html.Append(WebUtility.HtmlEncode(code[position..]));
        return html.ToString();
    }

    [GeneratedRegex("""
        (?<c>//[^\n]*|/\*[\s\S]*?\*/)
        |(?<s>\$?@?"(?:""|\\.|[^"\\\n])*"|'(?:\\.|[^'\\])')
        |(?<k>\b(?:abstract|as|async|await|base|bool|break|byte|case|catch|char|class|const|continue|decimal|default|do|double|else|enum|false|finally|float|for|foreach|get|if|in|init|int|interface|internal|is|long|namespace|new|null|object|out|override|params|private|protected|public|readonly|record|ref|required|return|sealed|static|string|struct|switch|this|throw|true|try|typeof|uint|ulong|using|var|void|when|where|while|with|yield)\b)
        |(?<t>\b[A-Z][A-Za-z0-9]*\b)
        |(?<n>\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?[mMdDfFL]?\b)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex CSharp();

    [GeneratedRegex("""
        (?<c>(?<![^\s])\#[^\n]*)
        |(?<s>"(?:\\.|[^"\\])*"|'[^']*')
        |(?<k>(?<=^|[\n|;&]\s*)(?:dotnet|curl|bash|git|cd|export|sudo|paket|nuget)\b)
        |(?<t>(?<=\s)--?[A-Za-z][\w-]*)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Shell();

    [GeneratedRegex("""
        (?<c>\#[^\n]*)
        |(?<s>"(?:`.|[^"`])*"|'[^']*')
        |(?<n>\$[A-Za-z_][\w:]*)
        |(?<k>\b(?:if|else|elseif|foreach|function|param|return|throw|try|catch|finally|while|dotnet)\b)
        |(?<t>(?<=\s)-[A-Za-z][\w-]*)
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.IgnoreCase)]
    private static partial Regex PowerShell();

    [GeneratedRegex("""
        (?<t>"(?:\\.|[^"\\])*"(?=\s*:))
        |(?<s>"(?:\\.|[^"\\])*")
        |(?<k>\b(?:true|false|null)\b)
        |(?<n>-?\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Json();

    [GeneratedRegex("""
        (?<c><!--[\s\S]*?-->)
        |(?<s>"[^"]*"|'[^']*')
        |(?<k></?[A-Za-z][\w:.-]*|/?>)
        |(?<t>\b[A-Za-z][\w:.-]*(?==))
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Xml();

    [GeneratedRegex("""
        (?<c>--[^\n]*|/\*[\s\S]*?\*/)
        |(?<s>'(?:''|[^'])*')
        |(?<t>[@:][A-Za-z_]\w*)
        |(?<k>\b(?:select|from|where|and|or|not|null|is|in|like|as|on|join|left|right|inner|outer|insert|into|values|update|set|delete|create|drop|alter|table|type|procedure|primary|key|exec|execute|begin|end|declare|order|by|group|having|count|distinct|top|limit|returns|return|identity|autoincrement|default|integer|int|text|nvarchar|varchar|decimal|date|datetime|bit|real)\b)
        |(?<n>\b\d+(?:\.\d+)?\b)
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.IgnoreCase)]
    private static partial Regex Sql();
}
