#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CoCreative.DocSite;
using Markdig;
using Markdig.Syntax;
using Net.Code.ADONet.Playground;
using Net.Code.ADONet.Tests.Unit.Documentation;

namespace Net.Code.ADONet.Tests.Unit.Playground;

/// <summary>
/// The playground (openspec/specs/playground): its samples are the examples that DocumentationSnippetTests
/// runs, each compiles with the playground's own reference assemblies and prints what its page says, the compiler
/// reports errors and the ADONET diagnostics at their lines, and share links and the site's "Try it" links open the
/// code they hold. What only the browser can show (SQLite on WebAssembly, the editor) is checked by hand; see tasks.md.
/// </summary>
[NotInParallel(ConsoleCollection.Name)]
public sealed class PlaygroundTests
{
    private static readonly string Docs = FindDocs();

    // ---- samples ----

    [Test]
    public async Task The_samples_are_the_examples_that_the_documentation_tests_run()
    {
        var expected = RunnableBlocks().Select(block => (block.Page, block.Code)).ToList();

        await Assert.That(expected).IsNotEmpty();
        await Assert.That(Samples.All.Select(s => (s.Page, Code: s.Code.TrimEnd('\n'))).OrderBy(b => b.Page).ThenBy(b => b.Code)).IsEquivalentTo(expected.OrderBy(b => b.Page).ThenBy(b => b.Code), CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_samples_have_unique_names_and_start_with_the_quick_start()
    {
        await Assert.That(Samples.All.Select(s => s.Name).Distinct().Count()).IsEqualTo(Samples.All.Count);
        await Assert.That(Samples.Default.Name).IsEqualTo("quickstart/run-some-sql");
        await Assert.That(Samples.Default.Title).IsEqualTo("Quickstart: Run some SQL");
    }

    [Test]
    public async Task Sample_names_come_from_the_page_and_the_heading_above_the_example()
    {
        var markdown = """
            # Reading

            ## Into a type

            ```csharp
            Console.WriteLine(1); // 1
            ```

            ```csharp
            Console.WriteLine(2); // 2
            ```

            ```csharp fragment
            Console.WriteLine(3); // 3
            ```

            ```csharp
            var noOutput = 4;
            ```

            ```bash
            # not a heading
            ```
            """;

        var samples = Samples.FromPage("READING.md", markdown).ToList();

        await Assert.That(samples.Select(s => s.Name)).IsEquivalentTo(["reading/into-a-type", "reading/into-a-type-2"], CollectionOrdering.Matching);
        await Assert.That(samples[0].Title).IsEqualTo("Reading: Into a type");
        await Assert.That(samples[1].Code).IsEqualTo("Console.WriteLine(2); // 2\n");
        await Assert.That(samples[1].Line).IsEqualTo(9);
    }

    [Test]
    public async Task Every_sample_compiles_without_warnings_and_prints_what_its_page_says()
    {
        var problems = new List<string>();
        foreach (var sample in Samples.All)
        {
            var compiled = await SnippetCompiler.Shared.CompileAsync(sample.Code);
            if (compiled.Image is null || compiled.Diagnostics.Count > 0)
            {
                problems.Add($"{sample.Name}: {string.Join("; ", compiled.Diagnostics)}");
                continue;
            }

            // In a folder of its own, as in the browser's empty file system: the approval test sample writes files.
            var directory = Environment.CurrentDirectory;
            var scratch = Directory.CreateTempSubdirectory("yadal-playground-");
            RunResult run;
            try
            {
                Environment.CurrentDirectory = scratch.FullName;
                run = await SnippetRunner.RunAsync(compiled.Image);
            }
            finally
            {
                Environment.CurrentDirectory = directory;
                try { scratch.Delete(recursive: true); } catch (IOException) { }
            }

            var printed = run.Output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.Trim());
            if (run.Exception is not null || !printed.SequenceEqual(DocumentationSnippetTests.ExpectedOutput(sample.Code)))
            {
                problems.Add($"{sample.Name}: {run.Exception?.ToString() ?? run.Output}");
            }
        }

        await Assert.That(problems.Count == 0).IsTrue().Because(string.Join(Environment.NewLine, problems));
    }

    // ---- compiler ----

    [Test]
    public async Task The_reference_assemblies_are_embedded()
    {
        var names = SnippetCompiler.LoadReferences().Select(r => Path.GetFileNameWithoutExtension(r.Display)).ToList();

        await Assert.That(names).Contains("System.Runtime");
        await Assert.That(names).Contains("Net.Code.ADONet");
        await Assert.That(names).Contains("Microsoft.Data.Sqlite");
        await Assert.That(names).DoesNotContain("Microsoft.Data.SqlClient");
        await Assert.That(names).DoesNotContain("Microsoft.CodeAnalysis");
    }

    [Test]
    public async Task A_compile_error_is_reported_at_its_line_and_column()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("Console.WriteLine(1);\nint x = \"text\";\n");

        await Assert.That(compiled.Image).IsNull();
        var error = await Assert.That(compiled.Diagnostics).HasSingleItem(d => d.IsError);
        await Assert.That((error.Id, error.Line, error.Column)).IsEqualTo(("CS0029", 2, 9));
    }

    [Test]
    public async Task The_SQL_analyzer_reports_a_missing_parameter_as_a_warning_and_the_program_still_compiles()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            static void Insert(IDb db) => db.Sql("INSERT INTO Product (Id, Name) VALUES (@id, @name)").WithParameter("id", 1).AsNonQuery();
            """);

        await Assert.That(compiled.Image).IsNotNull();
        var warning = await Assert.That(compiled.Diagnostics).HasSingleItem(d => d.Id == "ADONET003");
        await Assert.That((warning.Id, warning.IsError, warning.Line)).IsEqualTo(("ADONET003", false, 3));
        await Assert.That(warning.Message).Contains("'name'", StringComparison.Ordinal);
    }

    [Test]
    public async Task The_generator_reports_a_type_that_is_not_partial()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            [MapFromDataRecord]
            public record Product(int Id, string Name);
            """);

        await Assert.That(compiled.Diagnostics).Contains(d => d.Id == "ADONET002" && d.Line == 4);
    }

    [Test]
    public async Task The_generated_mapper_is_used()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            Console.WriteLine(typeof(ProductMapper).Name);

            [MapFromDataRecord]
            public partial record Product(int Id, string Name);
            """);

        var run = await SnippetRunner.RunAsync(compiled.Image!);
        await Assert.That(run.Output.Trim()).IsEqualTo("ProductMapper");
    }

    [Test]
    public async Task An_exception_is_reported_with_what_was_printed_before_it()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("Console.WriteLine(\"before\");\nthrow new InvalidOperationException(\"stop\");\n");

        var run = await SnippetRunner.RunAsync(compiled.Image!);

        await Assert.That(run.Output.Trim()).IsEqualTo("before");
        await Assert.That((await Assert.That(run.Exception).IsTypeOf<InvalidOperationException>())!.Message).IsEqualTo("stop");
    }

    [Test]
    public async Task Diagnostics_go_to_the_editor_as_json()
    {
        var json = PlaygroundDiagnostic.ToJson([new PlaygroundDiagnostic("ADONET003", false, 3, 5, 3, 9, "a \"quoted\" message")]);

        await Assert.That(json).IsEqualTo("""[{"id":"ADONET003","error":false,"line":3,"column":5,"endLine":3,"endColumn":9,"message":"a \u0022quoted\u0022 message"}]""");
    }

    // ---- share links ----

    [Test]
    public async Task Code_survives_a_share_link()
    {
        var code = "Console.WriteLine(\"héllo ✓\");\n// line two\n";

        var link = PlaygroundLink.Parse(new PlaygroundLink(Code: code).ToQuery());

        await Assert.That(link.Code).IsEqualTo(code);
        await Assert.That(link.Sample).IsNull();
        await Assert.That(PlaygroundLink.Encode(code)).DoesNotMatch("[+/=]");
    }

    [Test]
    public async Task A_sample_link_names_the_sample()
    {
        var query = new PlaygroundLink(Sample: "reading/into-your-own-type").ToQuery();

        await Assert.That(query).IsEqualTo("?sample=reading%2Finto-your-own-type");
        await Assert.That(PlaygroundLink.Parse(query).Sample).IsEqualTo("reading/into-your-own-type");
    }

    [Test]
    [Arguments("")]
    [Arguments("?sample=no-such-sample")]
    [Arguments("?code=***")]
    [Arguments("?code=AAAA")]
    [Arguments("?other=1")]
    public async Task An_unknown_or_broken_link_opens_the_default_sample(string query)
    {
        await Assert.That(PlaygroundLink.Parse(query)).IsEqualTo(new PlaygroundLink());
    }

    // ---- the site's "Try it" links ----

    [Test]
    public async Task The_site_links_exactly_the_samples_and_each_link_opens_its_sample()
    {
        var linked = new List<string>();
        foreach (var (page, block, code) in Blocks())
        {
            if (!TryItRuleAccepts(block, code))
            {
                continue;
            }

            var query = SiteCodeBlock.CodeQuery(code);
            var sample = Samples.Matching(PlaygroundLink.Parse(query).Code ?? string.Empty);
            await Assert.That(sample is not null).IsTrue().Because($"The Try it link of {page}:{block.Line + 1} opens no sample.");
            await Assert.That(sample!.Page).IsEqualTo(page);
            linked.Add(sample.Name);
        }

        await Assert.That(linked.Order()).IsEquivalentTo(Samples.All.Select(s => s.Name).Order(), CollectionOrdering.Matching);
    }

    // ---- helpers ----

    /// <summary>
    /// The "Try it" rule of CoCreative.DocSite with the <c>tryIt</c> of <c>docs/site.json</c>: C#, not marked
    /// <c>fragment</c>, and holding the rule's text.
    /// </summary>
    private static bool TryItRuleAccepts(FencedCodeBlock block, string code) =>
        block.Info is "csharp" or "cs" &&
        !(block.Arguments ?? string.Empty).Contains("fragment", StringComparison.Ordinal) &&
        code.Contains(TryItContains.Value, StringComparison.Ordinal);

    private static readonly Lazy<string> TryItContains = new(() =>
    {
        using var site = JsonDocument.Parse(File.ReadAllText(Path.Combine(Docs, "site.json")),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return site.RootElement.GetProperty("tryIt").GetProperty("contains").GetString()!;
    });

    private static IEnumerable<(string Page, string Code)> RunnableBlocks() =>
        Blocks()
            .Where(b => b.Block.Info is "csharp" or "cs" && !(b.Block.Arguments ?? string.Empty).Contains("fragment", StringComparison.Ordinal))
            .Where(b => DocumentationSnippetTests.ExpectedOutput(b.Code).Count > 0)
            .Select(b => (b.Page, b.Code.TrimEnd('\n')));

    private static IEnumerable<(string Page, FencedCodeBlock Block, string Code)> Blocks()
    {
        var pipeline = new MarkdownPipelineBuilder().UseYamlFrontMatter().Build();
        foreach (var path in Directory.EnumerateFiles(Docs, "*.md").Order(StringComparer.Ordinal))
        {
            var document = Markdown.Parse(File.ReadAllText(path), pipeline);
            foreach (var block in document.Descendants<FencedCodeBlock>())
            {
                yield return (Path.GetFileName(path), block, block.Lines.ToString().ReplaceLineEndings("\n"));
            }
        }
    }

    private static string FindDocs()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var docs = Path.Combine(folder.FullName, "docs");
            if (File.Exists(Path.Combine(docs, "site.json")))
            {
                return docs;
            }
        }

        throw new DirectoryNotFoundException("The docs folder was not found above the test output folder.");
    }
}
