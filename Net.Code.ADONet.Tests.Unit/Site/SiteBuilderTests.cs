#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Net.Code.ADONet.Site;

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

    [Test]
    public async Task LlmsTxt_FollowsTheNavigation()
    {
        var (output, result) = Build(withAgentGuide: false);

        await Assert.That(result.Errors).IsEmpty();
        var llms = Read(output, "llms.txt");
        await Assert.That(llms).StartsWith("# Lib\n\n> A small library. Not an ORM.\n");
        await Assert.That(Headings(llms)).IsEquivalentTo(["Get started", "Guide", "Optional"], CollectionOrdering.Matching);
        await Assert.That(Entries(llms)).IsEquivalentTo([
                ("Overview", SiteUrl + "index.md", "The home page description."),
                ("Connections", SiteUrl + "CONNECTIONS.md", "A `Db` wraps one connection and opens it when the first command runs."),
                ("Reading", SiteUrl + "guide/READING.md", "Read rows into records."),
            ], CollectionOrdering.Matching);
        await Assert.That(llms).EndsWith("\n## Optional\n\n- [llms-full.txt](" + SiteUrl + "llms-full.txt): every page above in one file.\n");
    }

    [Test]
    public async Task LlmsTxt_ListsTheAgentGuideFirst_InItsOwnSection()
    {
        var (output, result) = Build(withAgentGuide: true);

        await Assert.That(result.Errors).IsEmpty();
        var llms = Read(output, "llms.txt");
        await Assert.That(Headings(llms)).IsEquivalentTo(["Agent guide", "Get started", "Guide", "Optional"], CollectionOrdering.Matching);
        await Assert.That(AnyLink().Match(llms).Groups["url"].Value).IsEqualTo(SiteUrl + "FOR_AGENTS.md");
        var entries = Entries(llms);
        await Assert.That(entries[0]).IsEqualTo(("For agents", SiteUrl + "FOR_AGENTS.md", "The one way to do each task."));
        await Assert.That(entries).HasSingleItem(entry => entry.Url.EndsWith("/FOR_AGENTS.md", StringComparison.Ordinal));
        await Assert.That(entries.Count).IsEqualTo(4);
    }

    [Test]
    public async Task LlmsTxt_LinksResolveToPublishedMarkdown()
    {
        var (output, result) = Build(withAgentGuide: true);

        await Assert.That(result.Errors).IsEmpty();
        foreach (var (_, url, _) in Entries(Read(output, "llms.txt")))
        {
            await Assert.That(url).StartsWith(SiteUrl);
            await Assert.That(url).EndsWith(".md");
            await Assert.That(File.Exists(Path.Combine(output, url[SiteUrl.Length..]))).IsTrue().Because(url);
        }
    }

    [Test]
    public async Task LlmsFull_HoldsEveryListedPage_InNavigationOrder()
    {
        var (output, result) = Build(withAgentGuide: true);

        await Assert.That(result.Errors).IsEmpty();
        var full = Read(output, "llms-full.txt");
        await Assert.That(full).StartsWith("# Lib\n\n> A small library. Not an ORM.\n");
        await Assert.That(SourceLine().Matches(full).Select(match => match.Groups["url"].Value)).IsEquivalentTo([SiteUrl + "FOR_AGENTS.md", SiteUrl + "index.md", SiteUrl + "CONNECTIONS.md", SiteUrl + "guide/READING.md"], CollectionOrdering.Matching);
        await Assert.That(full).Contains("Page: Connections\nSource: " + SiteUrl + "CONNECTIONS.md\n");
        await Assert.That(full).DoesNotContain("Hidden page");
        await Assert.That(full).DoesNotContain("layout: home");

        // Links are absolute, since the file is read away from the site.
        await Assert.That(full).Contains("[reading](" + SiteUrl + "guide/READING.md#rows)");
        await Assert.That(full).Contains("[the repository readme](https://github.com/owner/lib/blob/main/README.md)");
        await Assert.That(full).Contains("[connections](" + SiteUrl + "CONNECTIONS.md)");
    }

    [Test]
    public async Task LlmsFull_GivesAHomePage_AsItsTitleDescriptionAndCode_WithoutHtml()
    {
        var (output, result) = Build(withAgentGuide: false);

        await Assert.That(result.Errors).IsEmpty();
        var full = Read(output, "llms-full.txt");
        var overview = full[full.IndexOf("Page: Overview\n", StringComparison.Ordinal)..full.IndexOf("Page: Connections\n", StringComparison.Ordinal)];
        await Assert.That(overview).Contains("# Lib\n\nThe home page description.\n");
        await Assert.That(overview).Contains("```csharp\nvar db = new Db();\n```");
        await Assert.That(overview).DoesNotContain("<div");
        await Assert.That(overview).DoesNotContain("CONNECTIONS.html");
    }

    [Test]
    public async Task MarkdownCopies_ArePublishedNextToEveryPage()
    {
        var (output, result) = Build(withAgentGuide: false);

        await Assert.That(result.Errors).IsEmpty();
        foreach (var page in new[] { "index", "CONNECTIONS", "guide/READING", "HIDDEN" })
        {
            await Assert.That(File.Exists(Path.Combine(output, page + ".html"))).IsTrue().Because(page + ".html");
            await Assert.That(File.Exists(Path.Combine(output, page + ".md"))).IsTrue().Because(page + ".md");
        }

        var copy = Read(output, "CONNECTIONS.md");
        await Assert.That(copy).Contains("[reading](guide/READING.md#rows)");
        await Assert.That(copy).Contains("[the repository readme](https://github.com/owner/lib/blob/main/README.md)");
        await Assert.That(Read(output, "guide/READING.md")).Contains("[connections](../CONNECTIONS.md)");
    }

    [Test]
    public async Task LinkChecker_ReportsBrokenLinksInTheLlmsFiles()
    {
        var (output, result) = Build(withAgentGuide: false);
        await Assert.That(result.Errors).IsEmpty();

        File.AppendAllText(Path.Combine(output, "llms.txt"), "\n- [Missing](" + SiteUrl + "MISSING.md): not published\n");
        File.AppendAllText(Path.Combine(output, "llms-full.txt"), "\nSee [missing](MISSING.md).\n");

        var errors = LinkChecker.Check(output, [], SiteUrl);

        await Assert.That(errors).Contains(error => error.StartsWith("llms.txt:", StringComparison.Ordinal) && error.Contains("MISSING.md"));
        await Assert.That(errors).Contains(error => error.StartsWith("llms-full.txt:", StringComparison.Ordinal) && error.Contains("MISSING.md"));
    }

    [Test]
    public async Task Playground_GetsTheSiteHeader_WithItsTabCurrent()
    {
        var (result, playground) = BuildWithPlayground("<body>\n<!-- site:header --><p>fallback</p><!-- /site:header -->\n<div id=\"app\"></div>\n</body>");

        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(playground).DoesNotContain("fallback");
        await Assert.That(playground).Contains("<header class=\"site-header\">");
        await Assert.That(playground).Contains("<a href=\"../\">Start</a><a href=\"./\" aria-current=\"true\">Playground</a>");
        await Assert.That(playground).Contains("<dialog class=\"search\"");
    }

    [Test]
    public async Task Playground_WithoutTheHeaderBlock_FailsTheBuild()
    {
        var (result, _) = BuildWithPlayground("<body><div id=\"app\"></div></body>");

        await Assert.That(result.Errors).Contains(error => error.StartsWith("playground/index.html: has no", StringComparison.Ordinal));
    }

    /// <summary>Builds a one-page site with a published playground and header tabs; returns the playground's page after the build.</summary>
    [Test]
    public async Task Version_IsShownNextToTheTitle_AndPutInPlaceOfThePlaceholder()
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

        await Assert.That(result.Errors).IsEmpty();
        await Assert.That(index).Contains("Version=&quot;1.2.3&quot;");
        await Assert.That(index).DoesNotContain("{{version}}");
        await Assert.That(index).Contains("<a class=\"version\" href=\"RELEASE_NOTES.html\"");
    }

    [Test]
    public async Task VersionPlaceholder_WithoutAVersion_FailsTheBuild()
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

        await Assert.That(result.Errors).Contains(error => error.StartsWith("index.md: uses {{version}}", StringComparison.Ordinal));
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
