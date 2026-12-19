using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Net.Code.ADONet.Site;

/// <summary>
/// The files for agents and other tools that read Markdown: <c>llms.txt</c> (an index of the pages, following the
/// llms.txt convention), <c>llms-full.txt</c> (every listed page in navigation order) and the Markdown copy of each
/// page, published next to its HTML. Links in <c>llms.txt</c> and <c>llms-full.txt</c> are absolute, because these
/// files are read away from the site; links in the copies stay relative.
/// </summary>
internal static partial class LlmsFiles
{
    /// <summary>The agent guide; when the navigation lists it, it comes first, in a section of its own.</summary>
    public const string AgentGuide = "FOR_AGENTS.md";

    /// <summary>The heading of the agent guide's section in <c>llms.txt</c>.</summary>
    public const string AgentGuideSection = "Agent guide";

    /// <summary>The longest description in <c>llms.txt</c>, in characters, before it is cut.</summary>
    private const int DescriptionLength = 200;

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseYamlFrontMatter()
        .UsePipeTables()
        .Build();

    /// <summary>Writes <c>llms.txt</c>, <c>llms-full.txt</c> and the Markdown copies of the pages.</summary>
    public static void Write(
        string output,
        SiteConfig config,
        SiteNavigation navigation,
        IReadOnlyDictionary<string, SitePage> pages,
        string docs,
        string repository)
    {
        foreach (var page in pages.Values)
        {
            Save(Path.Combine(output, page.Source), Rewrite(page, pages, config, docs, repository, absolute: false));
        }

        var sections = Sections(navigation);
        Save(Path.Combine(output, "llms.txt"), Index(config, sections));
        Save(Path.Combine(output, "llms-full.txt"), Full(config, sections, pages, docs, repository));
    }

    /// <summary>The listed pages by section, in navigation order, with the agent guide first in a section of its own.</summary>
    private static List<(string Title, List<NavigationEntry> Entries)> Sections(SiteNavigation navigation)
    {
        var sections = new List<(string Title, List<NavigationEntry> Entries)>();
        var guide = navigation.PageOrder.FirstOrDefault(entry => entry.Page!.Source == AgentGuide);
        if (guide is not null)
        {
            sections.Add((AgentGuideSection, [guide]));
        }

        foreach (var (section, entries) in navigation.Sections)
        {
            var listed = entries.Where(entry => entry.Page is not null && entry != guide).ToList();
            if (listed.Count > 0)
            {
                sections.Add((section.Title, listed));
            }
        }

        return sections;
    }

    private static string Index(SiteConfig config, List<(string Title, List<NavigationEntry> Entries)> sections)
    {
        var text = new StringBuilder();
        text.Append("# ").Append(config.Title).Append("\n\n");
        text.Append("> ").Append(config.Description).Append("\n\n");
        text.Append("The links below lead to the Markdown source of each page of the documentation site.\n");
        foreach (var (title, entries) in sections)
        {
            text.Append("\n## ").Append(title).Append("\n\n");
            foreach (var entry in entries)
            {
                text.Append("- [").Append(entry.Title).Append("](").Append(Absolute(config, entry.Page!.Source)).Append(')');
                if (Description(entry.Page) is { Length: > 0 } description)
                {
                    text.Append(": ").Append(description);
                }

                text.Append('\n');
            }
        }

        text.Append("\n## Optional\n\n- [llms-full.txt](").Append(Absolute(config, "llms-full.txt"))
            .Append("): every page above in one file.\n");
        return text.ToString();
    }

    private static string Full(
        SiteConfig config,
        List<(string Title, List<NavigationEntry> Entries)> sections,
        IReadOnlyDictionary<string, SitePage> pages,
        string docs,
        string repository)
    {
        var text = new StringBuilder();
        text.Append("# ").Append(config.Title).Append("\n\n");
        text.Append("> ").Append(config.Description).Append('\n');
        foreach (var entry in sections.SelectMany(section => section.Entries))
        {
            var page = entry.Page!;
            text.Append("\n---\n\n");
            text.Append("Page: ").Append(entry.Title).Append('\n');
            text.Append("Source: ").Append(Absolute(config, page.Source)).Append("\n\n");
            var markdown = WithoutFrontMatter(Rewrite(page, pages, config, docs, repository, absolute: true));
            if (page.Layout == "home")
            {
                markdown = HomePage(page, markdown);
            }

            text.Append(markdown.Trim('\n')).Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// A page with the home layout is written in HTML for the browser. In <c>llms-full.txt</c> it becomes its title,
    /// its description and the Markdown between the HTML blocks, such as the code examples.
    /// </summary>
    private static string HomePage(SitePage page, string markdown)
    {
        var html = Markdown.Parse(markdown, Pipeline).Descendants<HtmlBlock>().ToList();
        var text = new StringBuilder(markdown);
        foreach (var block in html.OrderByDescending(block => block.Span.Start))
        {
            text.Remove(block.Span.Start, Math.Min(block.Span.Length, text.Length - block.Span.Start));
        }

        var description = page.FrontMatter.TryGetValue("description", out var value) ? value + "\n\n" : string.Empty;
        return "# " + page.Title + "\n\n" + description + BlankLines().Replace(text.ToString().Trim('\n'), "\n\n");
    }

    /// <summary>
    /// A one-line description of a page: the front matter <c>description</c>, else the first paragraph, cut after the
    /// last whole sentence that fits, or at a word when even the first sentence is too long. Empty when the page has
    /// neither.
    /// </summary>
    private static string Description(SitePage page)
    {
        var text = page.FrontMatter.TryGetValue("description", out var description)
            ? description
            : page.Document.Descendants<ParagraphBlock>().FirstOrDefault() is { } paragraph ? InlineMarkdown(paragraph.Inline) : string.Empty;
        text = Whitespace().Replace(text, " ").Trim();
        if (text.Length > DescriptionLength)
        {
            var sentence = text.LastIndexOf(". ", DescriptionLength, StringComparison.Ordinal);
            var word = text.LastIndexOf(' ', DescriptionLength);
            text = sentence > 0 ? text[..(sentence + 1)]
                : text[..(word > 0 ? word : DescriptionLength)].TrimEnd(',', ';', ':') + "…";
        }

        return text.EndsWith(':') ? text[..^1] + "." : text;
    }

    /// <summary>The text of inline content, keeping code spans in backticks and dropping other markup.</summary>
    private static string InlineMarkdown(ContainerInline? inline)
    {
        var text = new StringBuilder();
        foreach (var child in inline?.Descendants<Inline>() ?? [])
        {
            switch (child)
            {
                case LiteralInline literal:
                    text.Append(literal.Content);
                    break;
                case CodeInline code:
                    text.Append('`').Append(code.Content).Append('`');
                    break;
                case LineBreakInline:
                    text.Append(' ');
                    break;
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// The Markdown of a page with its links rewritten: links to other pages point to their Markdown copy, and links to
    /// files outside the docs folder point to the repository. With <paramref name="absolute"/>, every link into the site
    /// becomes an absolute address on the site.
    /// </summary>
    public static string Rewrite(
        SitePage page,
        IReadOnlyDictionary<string, SitePage> pages,
        SiteConfig config,
        string docs,
        string repository,
        bool absolute)
    {
        var markdown = page.Markdown;
        var replacements = new List<(int Start, int Length, string Url)>();
        foreach (var link in Markdown.Parse(markdown, Pipeline).Descendants<LinkInline>())
        {
            var url = link.Url;
            var span = link.UrlSpan;
            if (string.IsNullOrEmpty(url) || link.IsAutoLink || span.IsEmpty || span.End >= markdown.Length ||
                markdown.Substring(span.Start, span.Length) != url ||
                url.Contains(':', StringComparison.Ordinal) || url.StartsWith('/'))
            {
                continue;
            }

            if (url.StartsWith('#') && !absolute)
            {
                continue;
            }

            var target = Target(url, page.Source, pages, config, docs, repository);
            if (target is null)
            {
                continue;
            }

            var rewritten = target.Contains(':', StringComparison.Ordinal) ? target
                : absolute ? Absolute(config, target)
                : SitePaths.Relative(page.Source, target);
            if (rewritten != url)
            {
                replacements.Add((span.Start, span.Length, rewritten));
            }
        }

        var text = new StringBuilder(markdown);
        foreach (var (start, length, url) in replacements.OrderByDescending(replacement => replacement.Start))
        {
            text.Remove(start, length).Insert(start, url);
        }

        return text.ToString();
    }

    /// <summary>
    /// Where a relative link of the page <paramref name="source"/> leads: a site-relative path (a page's Markdown source or another file, with the
    /// anchor or query), or an address in the repository. <see langword="null"/> when the target does not exist, which
    /// the HTML build already reports.
    /// </summary>
    private static string? Target(
        string url,
        string source,
        IReadOnlyDictionary<string, SitePage> pages,
        SiteConfig config,
        string docs,
        string repository)
    {
        var index = url.IndexOfAny(['?', '#']);
        var (path, suffix) = index < 0 ? (url, string.Empty) : (url[..index], url[index..]);
        if (path.Length == 0)
        {
            return source + suffix;
        }

        var folder = SitePaths.FolderOf(source);
        var resolved = SitePaths.Combine(folder, Uri.UnescapeDataString(path));
        if (resolved is null)
        {
            var inRepository = SitePaths.Combine("docs/" + folder, Uri.UnescapeDataString(path));
            var full = inRepository is null ? null : Path.Combine(repository, inRepository);
            if (full is null || (!File.Exists(full) && !Directory.Exists(full)))
            {
                return null;
            }

            var kind = Directory.Exists(full) ? "tree" : "blob";
            return $"{config.Repository}/{kind}/{config.Branch}/{inRepository!.TrimEnd('/')}{suffix}";
        }

        if (pages.TryGetValue(resolved, out var target) ||
            pages.TryGetValue(resolved.TrimEnd('/') + "/README.md", out target) ||
            pages.TryGetValue(resolved.TrimEnd('/') + "/index.md", out target))
        {
            return target.Source + suffix;
        }

        var file = Path.Combine(docs, resolved);
        if (Directory.Exists(file))
        {
            return $"{config.Repository}/tree/{config.Branch}/docs/{resolved.TrimEnd('/')}";
        }

        return File.Exists(file) ? resolved + suffix : null;
    }

    public static string WithoutFrontMatter(string markdown) =>
        Markdown.Parse(markdown, Pipeline).Descendants<YamlFrontMatterBlock>().FirstOrDefault() is { } block
            ? markdown[Math.Min(block.Span.End + 1, markdown.Length)..]
            : markdown;

    private static string Absolute(SiteConfig config, string path) => config.SiteUrl.TrimEnd('/') + "/" + path;

    private static void Save(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\n(\s*\n)+")]
    private static partial Regex BlankLines();
}
