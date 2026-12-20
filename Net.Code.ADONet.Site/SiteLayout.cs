using System.Net;
using System.Text;

namespace Net.Code.ADONet.Site;

/// <summary>
/// Fills the page template (<c>Theme/layout.html</c>) for a page: header tabs, sidebar, table of contents, previous
/// and next links and the "Edit this page" link. The header (<c>Theme/header.html</c>) is also rendered on its own, for
/// the pages the site does not generate, such as the playground. Every address in the result is relative, so the site
/// works under any base path and from a local folder served over HTTP.
/// </summary>
internal sealed class SiteLayout(SiteConfig config, SiteNavigation navigation, string template, string header, string? version = null)
{
    private readonly string pageTemplate = template.Replace("{{header}}", header, StringComparison.Ordinal);

    private static string E(string text) => WebUtility.HtmlEncode(text);

    /// <summary>Renders a page around its body HTML.</summary>
    public string Render(SitePage page, string body)
    {
        var section = navigation.SectionOf(page);
        var home = page.Layout == "home";
        var root = SitePaths.Root(page.Output);
        var description = page.FrontMatter.TryGetValue("description", out var d) ? d
            : Summary(page.Text.StartsWith(page.Title, StringComparison.Ordinal) ? page.Text[page.Title.Length..].TrimStart() : page.Text);
        var title = home ? $"{config.Title}: {config.Description}" : $"{page.Title} · {config.Title}";
        return Fill(new Dictionary<string, string>
        {
            ["title"] = E(title),
            ["description"] = E(description),
            ["root"] = root,
            ["site_title"] = E(config.Title),
            ["version"] = VersionLink(root),
            ["body_class"] = home ? "layout-home" : "layout-page",
            ["tabs"] = Tabs(page.Output, section),
            ["sidebar"] = Sidebar(page),
            ["breadcrumb"] = home || section is null ? string.Empty : $"<p class=\"breadcrumb\">{E(section.Title)}</p>",
            ["content"] = body,
            ["toc"] = home ? string.Empty : Toc(page),
            ["pager"] = home ? string.Empty : Pager(page),
            ["edit"] = $"<a href=\"{E($"{config.Repository}/edit/{config.Branch}/docs/{page.Source}")}\">Edit this page on GitHub</a>",
            ["repository"] = E(config.Repository),
        });
    }

    /// <summary>Renders the page shown for addresses that do not exist. It sits at the site root but can be served at any depth, so it links absolutely.</summary>
    public string RenderNotFound()
    {
        var root = new Uri(config.SiteUrl).AbsolutePath;
        var body = $"""
            <h1>Page not found</h1>
            <p>There is no page at this address. It may have moved when the documentation was reorganised.</p>
            <p><a class="button primary" href="{root}">Go to the home page</a> <a class="button" href="{root}README.html">See every page</a></p>
            """;
        return Fill(new Dictionary<string, string>
        {
            ["title"] = E($"Page not found · {config.Title}"),
            ["description"] = E(config.Description),
            ["root"] = root,
            ["site_title"] = E(config.Title),
            ["version"] = VersionLink(root),
            ["body_class"] = "layout-page layout-bare",
            ["tabs"] = Tabs(null, null).Replace("href=\"", $"href=\"{root}", StringComparison.Ordinal).Replace($"href=\"{root}https:", "href=\"https:", StringComparison.Ordinal),
            ["sidebar"] = string.Empty,
            ["breadcrumb"] = string.Empty,
            ["content"] = body,
            ["toc"] = string.Empty,
            ["pager"] = string.Empty,
            ["edit"] = string.Empty,
            ["repository"] = E(config.Repository),
        });
    }

    /// <summary>
    /// Renders the site header and search dialog for a page the site does not generate, such as the playground, so that
    /// page shows the same menu as the documentation.
    /// </summary>
    /// <param name="output">The page's path in the site, such as <c>playground/index.html</c>.</param>
    /// <param name="url">The page's address in <c>site.json</c>, such as <c>playground/</c>: its tab is marked current.</param>
    public string RenderHeader(string output, string url) => Fill(header, new Dictionary<string, string>
    {
        ["root"] = SitePaths.Root(output),
        ["site_title"] = E(config.Title),
        ["version"] = VersionLink(SitePaths.Root(output)),
        ["tabs"] = Tabs(output, null, url),
        ["repository"] = E(config.Repository),
    });

    /// <summary>The published version next to the site title, linked to the release notes; empty when the build was given no version.</summary>
    private string VersionLink(string root) => version is null
        ? string.Empty
        : $"<a class=\"version\" href=\"{E(root)}RELEASE_NOTES.html\" title=\"The latest version on nuget.org: what it changes\">{E(version)}</a>";

    private string Fill(Dictionary<string, string> values) => Fill(pageTemplate, values);

    private static string Fill(string template, Dictionary<string, string> values)
    {
        var html = new StringBuilder(template);
        foreach (var (key, value) in values)
        {
            html.Replace("{{" + key + "}}", value);
        }

        return html.ToString();
    }

    private string Tabs(string? from, SiteSection? section, string? url = null)
    {
        var html = new StringBuilder();
        foreach (var tab in config.Tabs)
        {
            string href;
            var current = false;
            if (tab.Section is not null)
            {
                var first = navigation.FirstPageOf(tab.Section);
                href = first is null ? "#" : from is null ? first.Url : SitePaths.Relative(from, first.Url);
                current = section?.Id == tab.Section;
            }
            else
            {
                var target = tab.Url ?? string.Empty;
                href = target.Contains(':', StringComparison.Ordinal) || from is null ? target : SitePaths.Relative(from, target);
                current = url is not null && target == url;
            }

            html.Append(CultureInvariant($"<a href=\"{E(href)}\"{(current ? " aria-current=\"true\"" : string.Empty)}>{E(tab.Title)}</a>"));
        }

        return html.ToString();
    }

    private string Sidebar(SitePage page)
    {
        var current = navigation.SectionOf(page);
        var html = new StringBuilder("<nav class=\"sidebar\" aria-label=\"Documentation\">");
        foreach (var (section, entries) in navigation.Sections)
        {
            var open = section == current || (current is null && section == navigation.Sections[0].Section);
            html.Append(CultureInvariant($"<details{(open ? " open" : string.Empty)}><summary>{E(section.Title)}</summary><ul>"));
            foreach (var entry in entries)
            {
                var href = entry.Page is { } target ? SitePaths.Relative(page.Output, target.Url) : entry.Url!.Contains(':', StringComparison.Ordinal) ? entry.Url : SitePaths.Relative(page.Output, entry.Url);
                var isCurrent = entry.Page == page;
                html.Append(CultureInvariant($"<li><a href=\"{E(href)}\"{(isCurrent ? " aria-current=\"page\"" : string.Empty)}>{E(entry.Title)}</a></li>"));
            }

            html.Append("</ul></details>");
        }

        return html.Append("</nav>").ToString();
    }

    private static string Toc(SitePage page)
    {
        var headings = page.Headings.Where(heading => heading.Level is 2 or 3 && heading.Id.Length > 0).ToList();
        if (headings.Count < 2)
        {
            return string.Empty;
        }

        var html = new StringBuilder("<nav class=\"toc\" aria-label=\"On this page\"><p>On this page</p><ul>");
        foreach (var heading in headings)
        {
            html.Append(CultureInvariant($"<li class=\"toc-{heading.Level}\"><a href=\"#{E(heading.Id)}\">{E(heading.Text)}</a></li>"));
        }

        return html.Append("</ul></nav>").ToString();
    }

    private string Pager(SitePage page)
    {
        var (previous, next) = navigation.Neighbors(page);
        if (previous is null && next is null)
        {
            return string.Empty;
        }

        var html = new StringBuilder("<nav class=\"pager\" aria-label=\"Previous and next\">");
        if (previous?.Page is { } p)
        {
            html.Append(CultureInvariant($"<a class=\"previous\" href=\"{E(SitePaths.Relative(page.Output, p.Url))}\"><span>Previous</span>{E(previous.Title)}</a>"));
        }

        if (next?.Page is { } n)
        {
            html.Append(CultureInvariant($"<a class=\"next\" href=\"{E(SitePaths.Relative(page.Output, n.Url))}\"><span>Next{(next.Section != previous?.Section && next.Section != navigation.SectionOf(page) ? " · " + E(next.Section.Title) : string.Empty)}</span>{E(next.Title)}</a>"));
        }

        return html.Append("</nav>").ToString();
    }

    private static string Summary(string text)
    {
        if (text.Length <= 160)
        {
            return text;
        }

        var cut = text.LastIndexOf(' ', 157);
        return text[..(cut > 80 ? cut : 157)] + "…";
    }

    private static string CultureInvariant(FormattableString text) => FormattableString.Invariant(text);
}
