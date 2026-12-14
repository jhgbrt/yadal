namespace Net.Code.ADONet.Site;

/// <summary>One resolved sidebar entry: a page, or an address that is not a page.</summary>
internal sealed record NavigationEntry(SiteSection Section, string Title, SitePage? Page, string? Url);

/// <summary>
/// The navigation of the site, resolved against the pages: the sections, each page's place in them, and the page
/// before and after it. Reports entries that name missing pages and pages that are neither listed nor unlisted.
/// </summary>
internal sealed class SiteNavigation
{
    private readonly SiteConfig _config;
    private readonly Dictionary<string, NavigationEntry> _entryBySource = new(StringComparer.Ordinal);

    public SiteNavigation(SiteConfig config, IReadOnlyDictionary<string, SitePage> pages, List<string> errors)
    {
        _config = config;
        var entries = new List<NavigationEntry>();
        foreach (var section in config.Sections)
        {
            var list = new List<NavigationEntry>();
            foreach (var entry in section.Pages)
            {
                if (entry.Path is { } path)
                {
                    if (!pages.TryGetValue(path, out var page))
                    {
                        errors.Add($"{SiteBuilder.ConfigFileName}: section '{section.Id}' lists {path}, which does not exist.");
                        continue;
                    }

                    var resolved = new NavigationEntry(section, entry.Title ?? page.Title, page, null);
                    if (!_entryBySource.TryAdd(path, resolved))
                    {
                        errors.Add($"{SiteBuilder.ConfigFileName}: {path} is listed more than once.");
                    }

                    list.Add(resolved);
                }
                else if (entry.Url is { } url)
                {
                    list.Add(new NavigationEntry(section, entry.Title ?? url, null, url));
                }
            }

            Sections.Add((section, list));
            entries.AddRange(list);
        }

        PageOrder = [.. entries.Where(entry => entry.Page is not null)];
        foreach (var page in pages.Values.Where(page => !_entryBySource.ContainsKey(page.Source) && !config.IsUnlisted(page.Source)))
        {
            errors.Add($"{SiteBuilder.ConfigFileName}: {page.Source} is neither in a section nor unlisted.");
        }

        foreach (var tab in config.Tabs.Where(tab => tab.Section is not null && config.Sections.All(section => section.Id != tab.Section)))
        {
            errors.Add($"{SiteBuilder.ConfigFileName}: tab '{tab.Title}' names section '{tab.Section}', which does not exist.");
        }
    }

    /// <summary>Gets the sections with their resolved entries, in order.</summary>
    public List<(SiteSection Section, List<NavigationEntry> Entries)> Sections { get; } = [];

    /// <summary>Gets every listed page in reading order.</summary>
    public IReadOnlyList<NavigationEntry> PageOrder { get; }

    /// <summary>Whether the page is published without being listed.</summary>
    public bool IsUnlisted(SitePage page) => !_entryBySource.ContainsKey(page.Source);

    /// <summary>The section that lists the page, or <see langword="null"/>.</summary>
    public SiteSection? SectionOf(SitePage page) => _entryBySource.TryGetValue(page.Source, out var entry) ? entry.Section : null;

    /// <summary>The sidebar title of the page.</summary>
    public string TitleOf(SitePage page) => _entryBySource.TryGetValue(page.Source, out var entry) ? entry.Title : page.Title;

    /// <summary>The first page of a section, for tabs.</summary>
    public SitePage? FirstPageOf(string sectionId) =>
        Sections.FirstOrDefault(pair => pair.Section.Id == sectionId).Entries?.FirstOrDefault(entry => entry.Page is not null)?.Page;

    /// <summary>The listed pages just before and after the page in reading order.</summary>
    public (NavigationEntry? Previous, NavigationEntry? Next) Neighbors(SitePage page)
    {
        var index = PageOrder.ToList().FindIndex(entry => entry.Page == page);
        if (index < 0)
        {
            return (null, null);
        }

        return (index > 0 ? PageOrder[index - 1] : null, index < PageOrder.Count - 1 ? PageOrder[index + 1] : null);
    }

    /// <summary>The configuration this navigation was built from.</summary>
    public SiteConfig Config => _config;
}
