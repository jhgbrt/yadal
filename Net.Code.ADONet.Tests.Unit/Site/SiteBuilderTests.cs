#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Net.Code.ADONet.Site;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.Site;

/// <summary>
/// Builds a small documentation site and checks the files written for agents: <c>llms.txt</c>, <c>llms-full.txt</c>
/// and the Markdown copy of each page.
/// </summary>
public sealed partial class SiteBuilderTests : IDisposable
{
    private const string SiteUrl = "https://example.org/lib/";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("yadal-site-");

    public void Dispose()
    {
        try { _root.Delete(recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void LlmsTxt_FollowsTheNavigation()
    {
        var (output, result) = Build(withAgentGuide: false);

        Assert.Empty(result.Errors);
        var llms = Read(output, "llms.txt");
        Assert.StartsWith("# Lib\n\n> A small library. Not an ORM.\n", llms);
        Assert.Equal(["Get started", "Guide", "Optional"], Headings(llms));
        Assert.Equal(
            [
                ("Overview", SiteUrl + "index.md", "The home page description."),
                ("Connections", SiteUrl + "CONNECTIONS.md", "A `Db` wraps one connection and opens it when the first command runs."),
                ("Reading", SiteUrl + "guide/READING.md", "Read rows into records."),
            ],
            Entries(llms));
        Assert.EndsWith("\n## Optional\n\n- [llms-full.txt](" + SiteUrl + "llms-full.txt): every page above in one file.\n", llms);
    }

    [Fact]
    public void LlmsTxt_ListsTheAgentGuideFirst_InItsOwnSection()
    {
        var (output, result) = Build(withAgentGuide: true);

        Assert.Empty(result.Errors);
        var llms = Read(output, "llms.txt");
        Assert.Equal(["Agent guide", "Get started", "Guide", "Optional"], Headings(llms));
        Assert.Equal(SiteUrl + "FOR_AGENTS.md", AnyLink().Match(llms).Groups["url"].Value);
        var entries = Entries(llms);
        Assert.Equal(("For agents", SiteUrl + "FOR_AGENTS.md", "The one way to do each task."), entries[0]);
        Assert.Single(entries, entry => entry.Url.EndsWith("/FOR_AGENTS.md", StringComparison.Ordinal));
        Assert.Equal(4, entries.Count);
    }

    [Fact]
    public void LlmsTxt_LinksResolveToPublishedMarkdown()
    {
        var (output, result) = Build(withAgentGuide: true);

        Assert.Empty(result.Errors);
        foreach (var (_, url, _) in Entries(Read(output, "llms.txt")))
        {
            Assert.StartsWith(SiteUrl, url);
            Assert.EndsWith(".md", url);
            Assert.True(File.Exists(Path.Combine(output, url[SiteUrl.Length..])), url);
        }
    }

    [Fact]
    public void LlmsFull_HoldsEveryListedPage_InNavigationOrder()
    {
        var (output, result) = Build(withAgentGuide: true);

        Assert.Empty(result.Errors);
        var full = Read(output, "llms-full.txt");
        Assert.StartsWith("# Lib\n\n> A small library. Not an ORM.\n", full);
        Assert.Equal(
            [SiteUrl + "FOR_AGENTS.md", SiteUrl + "index.md", SiteUrl + "CONNECTIONS.md", SiteUrl + "guide/READING.md"],
            SourceLine().Matches(full).Select(match => match.Groups["url"].Value));
        Assert.Contains("Page: Connections\nSource: " + SiteUrl + "CONNECTIONS.md\n", full);
        Assert.DoesNotContain("Hidden page", full);
        Assert.DoesNotContain("layout: home", full);

        // Links are absolute, since the file is read away from the site.
        Assert.Contains("[reading](" + SiteUrl + "guide/READING.md#rows)", full);
        Assert.Contains("[the repository readme](https://github.com/owner/lib/blob/main/README.md)", full);
        Assert.Contains("[connections](" + SiteUrl + "CONNECTIONS.md)", full);
    }

    [Fact]
    public void LlmsFull_GivesAHomePage_AsItsTitleDescriptionAndCode_WithoutHtml()
    {
        var (output, result) = Build(withAgentGuide: false);

        Assert.Empty(result.Errors);
        var full = Read(output, "llms-full.txt");
        var overview = full[full.IndexOf("Page: Overview\n", StringComparison.Ordinal)..full.IndexOf("Page: Connections\n", StringComparison.Ordinal)];
        Assert.Contains("# Lib\n\nThe home page description.\n", overview);
        Assert.Contains("```csharp\nvar db = new Db();\n```", overview);
        Assert.DoesNotContain("<div", overview);
        Assert.DoesNotContain("CONNECTIONS.html", overview);
    }

    [Fact]
    public void MarkdownCopies_ArePublishedNextToEveryPage()
    {
        var (output, result) = Build(withAgentGuide: false);

        Assert.Empty(result.Errors);
        foreach (var page in new[] { "index", "CONNECTIONS", "guide/READING", "HIDDEN" })
        {
            Assert.True(File.Exists(Path.Combine(output, page + ".html")), page + ".html");
            Assert.True(File.Exists(Path.Combine(output, page + ".md")), page + ".md");
        }

        var copy = Read(output, "CONNECTIONS.md");
        Assert.Contains("[reading](guide/READING.md#rows)", copy);
        Assert.Contains("[the repository readme](https://github.com/owner/lib/blob/main/README.md)", copy);
        Assert.Contains("[connections](../CONNECTIONS.md)", Read(output, "guide/READING.md"));
    }

    [Fact]
    public void LinkChecker_ReportsBrokenLinksInTheLlmsFiles()
    {
        var (output, result) = Build(withAgentGuide: false);
        Assert.Empty(result.Errors);

        File.AppendAllText(Path.Combine(output, "llms.txt"), "\n- [Missing](" + SiteUrl + "MISSING.md): not published\n");
        File.AppendAllText(Path.Combine(output, "llms-full.txt"), "\nSee [missing](MISSING.md).\n");

        var errors = LinkChecker.Check(output, [], SiteUrl);

        Assert.Contains(errors, error => error.StartsWith("llms.txt:", StringComparison.Ordinal) && error.Contains("MISSING.md"));
        Assert.Contains(errors, error => error.StartsWith("llms-full.txt:", StringComparison.Ordinal) && error.Contains("MISSING.md"));
    }

    [Fact]
    public void Playground_GetsTheSiteHeader_WithItsTabCurrent()
    {
        var (result, playground) = BuildWithPlayground("<body>\n<!-- site:header --><p>fallback</p><!-- /site:header -->\n<div id=\"app\"></div>\n</body>");

        Assert.Empty(result.Errors);
        Assert.DoesNotContain("fallback", playground);
        Assert.Contains("<header class=\"site-header\">", playground);
        Assert.Contains("<a href=\"../\">Start</a><a href=\"./\" aria-current=\"true\">Playground</a>", playground);
        Assert.Contains("<dialog class=\"search\"", playground);
    }

    [Fact]
    public void Playground_WithoutTheHeaderBlock_FailsTheBuild()
    {
        var (result, _) = BuildWithPlayground("<body><div id=\"app\"></div></body>");

        Assert.Contains(result.Errors, error => error.StartsWith("playground/index.html: has no", StringComparison.Ordinal));
    }

    /// <summary>Builds a one-page site with a published playground and header tabs; returns the playground's page after the build.</summary>
    [Fact]
    public void Version_IsShownNextToTheTitle_AndPutInPlaceOfThePlaceholder()
    {
        var docs = Path.Combine(_root.FullName, "version-repo", "docs");
        var output = Path.Combine(_root.FullName, "version-site");
        Write(docs, "site.json", $$"""
            {
              "title": "Lib", "description": "A small library.", "repository": "https://github.com/owner/lib",
              "siteUrl": "{{SiteUrl}}",
              "sections": [ { "id": "start", "title": "Get started", "pages": [ "index.md", "RELEASE_NOTES.md" ] } ]
            }
            """);
        Write(docs, "index.md", "# Lib\n\n```xml\n<PackageReference Include=\"Net.Code.ADONet\" Version=\"{{version}}\" />\n```\n");
        Write(docs, "RELEASE_NOTES.md", "# Release notes\n");

        var result = SiteBuilder.Build(docs, output, version: "1.2.3");
        var index = Read(output, "index.html");

        Assert.Empty(result.Errors);
        Assert.Contains("Version=&quot;1.2.3&quot;", index);
        Assert.DoesNotContain("{{version}}", index);
        Assert.Contains("<a class=\"version\" href=\"RELEASE_NOTES.html\"", index);
    }

    [Fact]
    public void VersionPlaceholder_WithoutAVersion_FailsTheBuild()
    {
        var docs = Path.Combine(_root.FullName, "no-version-repo", "docs");
        Write(docs, "site.json", $$"""
            {
              "title": "Lib", "description": "A small library.", "repository": "https://github.com/owner/lib",
              "siteUrl": "{{SiteUrl}}",
              "sections": [ { "id": "start", "title": "Get started", "pages": [ "index.md" ] } ]
            }
            """);
        Write(docs, "index.md", "# Lib\n\nVersion {{version}}.\n");

        var result = SiteBuilder.Build(docs, Path.Combine(_root.FullName, "no-version-site"));

        Assert.Contains(result.Errors, error => error.StartsWith("index.md: uses {{version}}", StringComparison.Ordinal));
    }

    private (SiteBuildResult Result, string Playground) BuildWithPlayground(string html)
    {
        var docs = Path.Combine(_root.FullName, "playground-repo", "docs");
        var output = Path.Combine(_root.FullName, "playground-site");
        Write(docs, "site.json", $$"""
            {
              "title": "Lib", "description": "A small library.", "repository": "https://github.com/owner/lib",
              "siteUrl": "{{SiteUrl}}",
              "tabs": [ { "title": "Start", "section": "start" }, { "title": "Playground", "url": "playground/" } ],
              "sections": [ { "id": "start", "title": "Get started", "pages": [ "index.md" ] } ]
            }
            """);
        Write(docs, "index.md", "# Lib\n");
        Write(Path.Combine(output, "playground"), "index.html", html);

        var result = SiteBuilder.Build(docs, output, ["playground"]);
        return (result, Read(output, "playground/index.html"));
    }

    private (string Output, SiteBuildResult Result) Build(bool withAgentGuide)
    {
        var repository = Path.Combine(_root.FullName, "repo");
        var docs = Path.Combine(repository, "docs");
        var output = Path.Combine(_root.FullName, "site");
        Write(repository, "README.md", "# Lib\n");
        Write(docs, "site.json", $$"""
            {
              "title": "Lib",
              "description": "A small library. Not an ORM.",
              "repository": "https://github.com/owner/lib",
              "branch": "main",
              "siteUrl": "{{SiteUrl}}",
              "unlisted": [ "HIDDEN.md" ],
              "sections": [
                { "id": "start", "title": "Get started", "pages": [ { "path": "index.md", "title": "Overview" } ] },
                {
                  "id": "guide",
                  "title": "Guide",
                  "pages": [
                    { "path": "CONNECTIONS.md", "title": "Connections" },
                    {{(withAgentGuide ? "{ \"path\": \"FOR_AGENTS.md\", \"title\": \"For agents\" }," : string.Empty)}}
                    "guide/READING.md",
                    { "url": "https://www.nuget.org/packages/Lib", "title": "NuGet" }
                  ]
                }
              ]
            }
            """);
        Write(docs, "index.md", """
            ---
            title: Lib
            layout: home
            description: The home page description.
            ---

            <div class="home"><a href="CONNECTIONS.html">Start</a></div>

            ```csharp
            var db = new Db();
            ```

            <div class="end"></div>
            """);
        Write(docs, "CONNECTIONS.md", """
            # Connections

            A `Db` wraps one connection
            and opens it when the first command runs.

            See [reading](guide/READING.md#rows) and [the repository readme](../README.md).
            """);
        Write(docs, "guide/READING.md", """
            # Reading

            Read rows into **records**.

            ## Rows

            Back to [connections](../CONNECTIONS.md).
            """);
        Write(docs, "HIDDEN.md", "# Hidden page\n\nNot listed.\n");
        if (withAgentGuide)
        {
            Write(docs, "FOR_AGENTS.md", "# For agents\n\nThe one way to do each task.\n");
        }

        return (output, SiteBuilder.Build(docs, output));
    }

    private static void Write(string folder, string path, string content)
    {
        var full = Path.Combine(folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    private static string Read(string output, string path) => File.ReadAllText(Path.Combine(output, path));

    private static List<string> Headings(string llms) =>
        [.. llms.Split('\n').Where(line => line.StartsWith("## ", StringComparison.Ordinal)).Select(line => line[3..])];

    /// <summary>The page entries of <c>llms.txt</c>: every list item that links to a Markdown page.</summary>
    private static List<(string Title, string Url, string Description)> Entries(string llms) =>
        [.. Entry().Matches(llms)
            .Where(match => match.Groups["url"].Value.EndsWith(".md", StringComparison.Ordinal))
            .Select(match => (match.Groups["title"].Value, match.Groups["url"].Value, match.Groups["description"].Value))];

    [GeneratedRegex(@"^- \[(?<title>[^\]]+)\]\((?<url>[^)]+)\)(?:: (?<description>.+))?$", RegexOptions.Multiline)]
    private static partial Regex Entry();

    [GeneratedRegex(@"\]\((?<url>[^)]+)\)")]
    private static partial Regex AnyLink();

    [GeneratedRegex(@"^Source: (?<url>\S+)$", RegexOptions.Multiline)]
    private static partial Regex SourceLine();
}
