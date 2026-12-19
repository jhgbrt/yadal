using System.Text;
using System.Text.RegularExpressions;

namespace Net.Code.ADONet.Playground;

/// <summary>A sample: one runnable C# example of a documentation page.</summary>
/// <param name="Name">Stable name for share links: the page and the heading above the example, e.g. <c>quickstart/run-some-sql</c>.</param>
/// <param name="Title">The page's title and that heading, for the sample list.</param>
/// <param name="Page">The page's file name, e.g. <c>QUICKSTART.md</c>.</param>
/// <param name="Line">The line of the example's opening fence in the page (1-based).</param>
internal sealed record Sample(string Name, string Title, string Page, int Line, string Code);

/// <summary>
/// The samples: the C# examples of the documentation pages (embedded from docs/, see the project file) that
/// DocumentationSnippetTests runs, which are the blocks that are not marked <c>fragment</c> and state what they print.
/// They run against SQLite, as the tests run them.
/// </summary>
internal static partial class Samples
{
    /// <summary>The order of the pages in the sample list: the reading order of the guide. Other pages follow by name.</summary>
    private static readonly string[] PageOrder =
    [
        "QUICKSTART.md", "index.md", "COMMANDS.md", "READING.md", "MAPPING.md", "SOURCE_GENERATOR.md", "ANALYZERS.md",
        "CRUD.md", "TRANSACTIONS.md", "CONNECTIONS.md", "PROVIDERS.md", "LOGGING.md", "TESTING.md",
    ];

    private static readonly Lazy<IReadOnlyList<Sample>> Loaded = new(Load);

    public static IReadOnlyList<Sample> All => Loaded.Value;

    /// <summary>The sample shown when the address names none.</summary>
    public static Sample Default => All[0];

    public static Sample? Find(string? name) => All.FirstOrDefault(sample => sample.Name == name);

    /// <summary>The sample whose code is exactly this text, if any.</summary>
    public static Sample? Matching(string code) => All.FirstOrDefault(sample => sample.Code == code);

    private static List<Sample> Load()
    {
        const string prefix = "docs/";
        var assembly = typeof(Samples).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Select(name => name[prefix.Length..])
            .OrderBy(page => Array.IndexOf(PageOrder, page) is var i and >= 0 ? i : PageOrder.Length)
            .ThenBy(page => page, StringComparer.Ordinal)
            .SelectMany(page => FromPage(page, ReadText(prefix + page)))];
    }

    /// <summary>The runnable examples of one Markdown page, in order.</summary>
    internal static IEnumerable<Sample> FromPage(string page, string markdown)
    {
        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        var pageTitle = Path.GetFileNameWithoutExtension(page);
        var heading = string.Empty;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < lines.Length; i++)
        {
            if (Heading().Match(lines[i]) is { Success: true } title)
            {
                if (title.Groups["level"].Length == 1)
                {
                    pageTitle = title.Groups["text"].Value.Trim();
                }
                else
                {
                    heading = title.Groups["text"].Value.Trim();
                }

                continue;
            }

            if (Fence().Match(lines[i]) is not { Success: true } fence)
            {
                continue;
            }

            var indent = fence.Groups["indent"].Length;
            var start = i;
            var code = new List<string>();
            for (i++; i < lines.Length && !ClosingFence().IsMatch(lines[i]); i++)
            {
                code.Add(lines[i].Length >= indent && string.IsNullOrWhiteSpace(lines[i][..indent]) ? lines[i][indent..] : lines[i].TrimStart());
            }

            var language = fence.Groups["info"].Value;
            if (language is not ("csharp" or "cs") || fence.Groups["arguments"].Value.Contains("fragment", StringComparison.Ordinal))
            {
                continue;
            }

            var text = string.Join('\n', code).TrimEnd('\n');
            if (!StatesOutput(text))
            {
                continue;
            }

            var name = Slug(Path.GetFileNameWithoutExtension(page)) + (heading.Length > 0 ? "/" + Slug(heading) : string.Empty);
            var unique = name;
            for (var n = 2; !names.Add(unique); n++)
            {
                unique = $"{name}-{n}";
            }

            yield return new Sample(unique, heading.Length > 0 ? $"{pageTitle}: {heading}" : pageTitle, page, start + 1, text + "\n");
        }
    }

    /// <summary>
    /// Whether an example states what it prints, by the rules of DocumentationSnippetTests: a comment at the end of a
    /// line that prints, or comment lines right after a line that prints or a closing brace.
    /// </summary>
    internal static bool StatesOutput(string code)
    {
        var lines = code.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (PrintsComment().IsMatch(lines[i]))
            {
                return true;
            }

            var line = lines[i].Trim();
            if ((line == "}" || PrintsStatement().IsMatch(line)) && i + 1 < lines.Length && OutputLine().IsMatch(lines[i + 1]))
            {
                return true;
            }
        }

        return false;
    }

    private static string Slug(string text) =>
        NotSlug().Replace(text.ToLowerInvariant(), "-").Trim('-');

    // Line endings as the editor gives them, so an unchanged sample compares equal on every checkout.
    private static string ReadText(string resource)
    {
        using var stream = typeof(Samples).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The playground has no embedded resource '{resource}'.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }

    [GeneratedRegex(@"^(?<level>#{1,6})\s+(?<text>.+?)\s*#*\s*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(?<indent>\s*)```(?<info>[^\s`]*)(?<arguments>[^`]*)$")]
    private static partial Regex Fence();

    [GeneratedRegex(@"^\s*```\s*$")]
    private static partial Regex ClosingFence();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotSlug();

    [GeneratedRegex(@"^\s*Console\.Write(Line)?\(.*\);\s*//\s*(?<output>.+)$")]
    private static partial Regex PrintsComment();

    [GeneratedRegex(@"^Console\.Write(Line)?\(.*\);$")]
    private static partial Regex PrintsStatement();

    [GeneratedRegex(@"^\s*//\s?(?<output>.*)$")]
    private static partial Regex OutputLine();
}
