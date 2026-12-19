using Markdig.Syntax;

namespace Net.Code.ADONet.Site;

/// <summary>A heading of a page, for the table of contents and for checking links to anchors.</summary>
internal sealed record PageHeading(int Level, string Id, string Text);

/// <summary>One Markdown page of the docs folder and what the builder learned about it.</summary>
internal sealed class SitePage
{
    /// <summary>Gets the path relative to the docs folder, with forward slashes, such as <c>design/README.md</c>.</summary>
    public required string Source { get; init; }

    /// <summary>Gets the path of the generated file relative to the site root, such as <c>design/index.html</c>.</summary>
    public required string Output { get; init; }

    /// <summary>Gets the Markdown source, with <c>\n</c> line endings.</summary>
    public required string Markdown { get; init; }

    /// <summary>Gets the parsed Markdown. Its links are rewritten for the HTML page.</summary>
    public required MarkdownDocument Document { get; init; }

    /// <summary>Gets the values of the front matter block, if any.</summary>
    public required IReadOnlyDictionary<string, string> FrontMatter { get; init; }

    /// <summary>Gets the page title: the front matter title, else the first level-one heading, else the file name.</summary>
    public required string Title { get; init; }

    /// <summary>Gets the headings of the page, in order.</summary>
    public required IReadOnlyList<PageHeading> Headings { get; init; }

    /// <summary>Gets the plain text of the page, for search.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the layout name from the front matter; <c>home</c> is the landing page layout.</summary>
    public string Layout => FrontMatter.TryGetValue("layout", out var layout) ? layout : "page";

    /// <summary>Gets the address of the page relative to the site root: the folder for an index page, else the file.</summary>
    public string Url => SitePaths.UrlOf(Output);
}

/// <summary>Path arithmetic for site-relative addresses.</summary>
internal static class SitePaths
{
    /// <summary>The address of a generated file: <c>a/index.html</c> becomes <c>a/</c>, the root index becomes the empty string.</summary>
    public static string UrlOf(string output) =>
        output == "index.html" ? string.Empty : output.EndsWith("/index.html", StringComparison.Ordinal) ? output[..^"index.html".Length] : output;

    /// <summary>
    /// The relative address from a generated file to a site-relative address, such as <c>../QUICKSTART.html</c> from
    /// <c>design/SPEC.html</c>. An empty result means the root and is returned as <c>./</c>.
    /// </summary>
    public static string Relative(string fromOutput, string toUrl)
    {
        var depth = fromOutput.Count(c => c == '/');
        var up = string.Concat(Enumerable.Repeat("../", depth));
        var url = up + toUrl;
        if (url.Length == 0)
        {
            return "./";
        }

        // Shorten a/b/../c to the address the browser would resolve anyway, so the links read naturally.
        var fromFolder = fromOutput.Contains('/') ? fromOutput[..(fromOutput.LastIndexOf('/') + 1)] : string.Empty;
        if (fromFolder.Length > 0 && toUrl.StartsWith(fromFolder, StringComparison.Ordinal))
        {
            var rest = toUrl[fromFolder.Length..];
            return rest.Length == 0 ? "./" : rest;
        }

        return url;
    }

    /// <summary>The prefix that leads from a generated file back to the site root, such as <c>../</c>.</summary>
    public static string Root(string fromOutput) => string.Concat(Enumerable.Repeat("../", fromOutput.Count(c => c == '/')));

    /// <summary>Combines a folder and a relative path, resolving <c>.</c> and <c>..</c>; returns <see langword="null"/> above the root.</summary>
    public static string? Combine(string folder, string relative)
    {
        var parts = new List<string>(folder.Split('/', StringSplitOptions.RemoveEmptyEntries));
        foreach (var part in relative.Split('/'))
        {
            switch (part)
            {
                case "" or ".":
                    continue;
                case "..":
                    if (parts.Count == 0)
                    {
                        return null;
                    }

                    parts.RemoveAt(parts.Count - 1);
                    break;
                default:
                    parts.Add(part);
                    break;
            }
        }

        return string.Join('/', parts) + (relative.EndsWith('/') && parts.Count > 0 ? "/" : string.Empty);
    }

    /// <summary>The folder part of a site-relative path, with a trailing slash, or the empty string.</summary>
    public static string FolderOf(string path) => path.Contains('/') ? path[..(path.LastIndexOf('/') + 1)] : string.Empty;
}
