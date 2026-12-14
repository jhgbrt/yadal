using System.Net;
using System.Text.RegularExpressions;

namespace Net.Code.ADONet.Site;

/// <summary>
/// Checks every relative link and image in the generated site: the file must exist and, for a link with an anchor
/// into a page, the page must have an element with that id. External addresses are not fetched.
/// </summary>
internal static partial class LinkChecker
{
    /// <summary>Checks the site in a folder.</summary>
    /// <param name="output">The generated site.</param>
    /// <param name="optional">Top-level folders that may be missing when the check runs (published separately), such as generated API reference.</param>
    /// <returns>One message per broken link.</returns>
    public static IReadOnlyList<string> Check(string output, IReadOnlyCollection<string> optional)
    {
        var errors = new List<string>();
        var ids = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(output, "*.html", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(output, file).Replace('\\', '/');
            if (relative == "404.html" || optional.Any(folder => relative.StartsWith(folder + "/", StringComparison.Ordinal)))
            {
                continue;
            }

            var html = File.ReadAllText(file);
            foreach (Match match in Reference().Matches(html))
            {
                var url = WebUtility.HtmlDecode(match.Groups["url"].Value);
                if (url.Length == 0 || Scheme().IsMatch(url) || url.StartsWith("//", StringComparison.Ordinal))
                {
                    continue;
                }

                var hash = url.IndexOf('#', StringComparison.Ordinal);
                var fragment = hash < 0 ? null : url[(hash + 1)..];
                var path = hash < 0 ? url : url[..hash];
                var query = path.IndexOf('?', StringComparison.Ordinal);
                path = query < 0 ? path : path[..query];

                string target;
                if (path.Length == 0)
                {
                    target = relative;
                }
                else
                {
                    var combined = SitePaths.Combine(SitePaths.FolderOf(relative), Uri.UnescapeDataString(path));
                    if (combined is null)
                    {
                        errors.Add($"{relative}: links above the site root: {url}");
                        continue;
                    }

                    target = combined.Length == 0 || combined.EndsWith('/') ? combined + "index.html" : combined;
                }

                var top = target.Split('/')[0];
                var full = Path.Combine(output, target);
                if (!File.Exists(full))
                {
                    if (Directory.Exists(full) && File.Exists(Path.Combine(full, "index.html")))
                    {
                        target += "/index.html";
                        full = Path.Combine(output, target);
                    }
                    else if (optional.Contains(top) && !Directory.Exists(Path.Combine(output, top)))
                    {
                        continue;
                    }
                    else
                    {
                        errors.Add($"{relative}: broken link {url}");
                        continue;
                    }
                }

                // Fragments with '=' carry page state, not anchors.
                if (fragment is { Length: > 0 } && !fragment.Contains('=', StringComparison.Ordinal) && target.EndsWith(".html", StringComparison.Ordinal))
                {
                    if (!ids.TryGetValue(target, out var known))
                    {
                        known = [.. Id().Matches(File.ReadAllText(full)).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value))];
                        ids[target] = known;
                    }

                    if (!known.Contains(Uri.UnescapeDataString(fragment)))
                    {
                        errors.Add($"{relative}: broken anchor {url}");
                    }
                }
            }
        }

        return errors;
    }

    [GeneratedRegex("""(?:href|src)="(?<url>[^"]*)"|(?:href|src)='(?<url>[^']*)'""")]
    private static partial Regex Reference();

    [GeneratedRegex("""\sid="([^"]+)"|\sname="([^"]+)" """)]
    private static partial Regex Id();

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9+.-]*:")]
    private static partial Regex Scheme();
}
