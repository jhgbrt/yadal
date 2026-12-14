using System.Net;
using Markdig.Extensions.Yaml;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace Net.Code.ADONet.Site;

/// <summary>
/// Renders fenced code blocks with build-time highlighting, a language label and a copy button. A block with
/// <c>tab="Name"</c> joins the blocks around it in a tab strip (the page script groups them).
/// </summary>
internal sealed class SiteCodeBlockRenderer : HtmlObjectRenderer<CodeBlock>
{
    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["csharp"] = "C#",
        ["cs"] = "C#",
        ["bash"] = "Shell",
        ["sh"] = "Shell",
        ["shell"] = "Shell",
        ["console"] = "Shell",
        ["powershell"] = "PowerShell",
        ["pwsh"] = "PowerShell",
        ["sql"] = "SQL",
        ["json"] = "JSON",
        ["xml"] = "XML",
        ["md"] = "Markdown",
        ["html"] = "HTML",
    };

    protected override void Write(HtmlRenderer renderer, CodeBlock block)
    {
        if (block is YamlFrontMatterBlock)
        {
            return;
        }

        var fenced = block as FencedCodeBlock;
        var language = fenced?.Info is { Length: > 0 } info ? info : null;
        var code = block.Lines.ToString().ReplaceLineEndings("\n");
        var tab = Argument(fenced?.Arguments, "tab");
        renderer.Write("<div class=\"code-block\"");
        if (tab is not null)
        {
            renderer.Write($" data-tab=\"{WebUtility.HtmlEncode(tab)}\"");
        }

        renderer.Write('>');
        WriteHead(renderer, language);
        WritePre(renderer, code, language);
        renderer.WriteLine("</div>");
    }

    private static void WriteHead(HtmlRenderer renderer, string? language)
    {
        var label = language is not null && Labels.TryGetValue(language, out var known) ? known : language?.ToUpperInvariant();
        renderer.Write("<div class=\"code-head\">");
        if (label is not null)
        {
            renderer.Write($"<span class=\"lang\">{WebUtility.HtmlEncode(label)}</span>");
        }

        renderer.Write("<button type=\"button\" class=\"copy\" aria-label=\"Copy code\">Copy</button></div>");
    }

    private static void WritePre(HtmlRenderer renderer, string code, string? language)
    {
        var css = language is null ? string.Empty : $" class=\"language-{WebUtility.HtmlEncode(language.ToLowerInvariant())}\"";
        renderer.Write($"<pre><code{css}>");
        renderer.Write(Highlighter.ToHtml(code.TrimEnd('\n'), language));
        renderer.Write("</code></pre>");
    }

    private static string? Argument(string? arguments, string name)
    {
        if (arguments is null)
        {
            return null;
        }

        var marker = name + "=";
        var start = arguments.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        var value = arguments[(start + marker.Length)..];
        if (value.StartsWith('"'))
        {
            var end = value.IndexOf('"', 1);
            return end < 0 ? value[1..] : value[1..end];
        }

        var space = value.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? value : value[..space];
    }
}
