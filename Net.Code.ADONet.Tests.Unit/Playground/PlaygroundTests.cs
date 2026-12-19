#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Markdig;
using Markdig.Syntax;
using Net.Code.ADONet.Playground;
using Net.Code.ADONet.Site;
using Net.Code.ADONet.Tests.Unit.Documentation;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.Playground;

/// <summary>
/// The playground (openspec/changes/browser-playground): its samples are the examples that DocumentationSnippetTests
/// runs, each compiles with the playground's own reference assemblies and prints what its page says, the compiler
/// reports errors and the ADONET diagnostics at their lines, and share links and the site's "Try it" links open the
/// code they hold. What only the browser can show (SQLite on WebAssembly, the editor) is checked by hand; see tasks.md.
/// </summary>
[Collection(ConsoleCollection.Name)]
public sealed class PlaygroundTests
{
    private static readonly string Docs = FindDocs();

    // ---- samples ----

    [Fact]
    public void The_samples_are_the_examples_that_the_documentation_tests_run()
    {
        var expected = RunnableBlocks().Select(block => (block.Page, block.Code)).ToList();

        Assert.NotEmpty(expected);
        Assert.Equal(expected.OrderBy(b => b.Page).ThenBy(b => b.Code), Samples.All.Select(s => (s.Page, Code: s.Code.TrimEnd('\n'))).OrderBy(b => b.Page).ThenBy(b => b.Code));
    }

    [Fact]
    public void The_samples_have_unique_names_and_start_with_the_quick_start()
    {
        Assert.Equal(Samples.All.Count, Samples.All.Select(s => s.Name).Distinct().Count());
        Assert.Equal("quickstart/run-some-sql", Samples.Default.Name);
        Assert.Equal("Quickstart: Run some SQL", Samples.Default.Title);
    }

    [Fact]
    public void Sample_names_come_from_the_page_and_the_heading_above_the_example()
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

        Assert.Equal(["reading/into-a-type", "reading/into-a-type-2"], samples.Select(s => s.Name));
        Assert.Equal("Reading: Into a type", samples[0].Title);
        Assert.Equal("Console.WriteLine(2); // 2\n", samples[1].Code);
        Assert.Equal(9, samples[1].Line);
    }

    [Fact]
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

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    // ---- compiler ----

    [Fact]
    public void The_reference_assemblies_are_embedded()
    {
        var names = SnippetCompiler.LoadReferences().Select(r => Path.GetFileNameWithoutExtension(r.Display)).ToList();

        Assert.Contains("System.Runtime", names);
        Assert.Contains("Net.Code.ADONet", names);
        Assert.Contains("Microsoft.Data.Sqlite", names);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", names);
        Assert.DoesNotContain("Microsoft.CodeAnalysis", names);
    }

    [Fact]
    public async Task A_compile_error_is_reported_at_its_line_and_column()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("Console.WriteLine(1);\nint x = \"text\";\n");

        Assert.Null(compiled.Image);
        var error = Assert.Single(compiled.Diagnostics, d => d.IsError);
        Assert.Equal(("CS0029", 2, 9), (error.Id, error.Line, error.Column));
    }

    [Fact]
    public async Task The_SQL_analyzer_reports_a_missing_parameter_as_a_warning_and_the_program_still_compiles()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            static void Insert(IDb db) => db.Sql("INSERT INTO Product (Id, Name) VALUES (@id, @name)").WithParameter("id", 1).AsNonQuery();
            """);

        Assert.NotNull(compiled.Image);
        var warning = Assert.Single(compiled.Diagnostics, d => d.Id == "ADONET003");
        Assert.Equal(("ADONET003", false, 3), (warning.Id, warning.IsError, warning.Line));
        Assert.Contains("'name'", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_generator_reports_a_type_that_is_not_partial()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            [MapFromDataRecord]
            public record Product(int Id, string Name);
            """);

        Assert.Contains(compiled.Diagnostics, d => d.Id == "ADONET002" && d.Line == 4);
    }

    [Fact]
    public async Task The_generated_mapper_is_used()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("""
            using Net.Code.ADONet;

            Console.WriteLine(typeof(ProductMapper).Name);

            [MapFromDataRecord]
            public partial record Product(int Id, string Name);
            """);

        var run = await SnippetRunner.RunAsync(compiled.Image!);
        Assert.Equal("ProductMapper", run.Output.Trim());
    }

    [Fact]
    public async Task An_exception_is_reported_with_what_was_printed_before_it()
    {
        var compiled = await SnippetCompiler.Shared.CompileAsync("Console.WriteLine(\"before\");\nthrow new InvalidOperationException(\"stop\");\n");

        var run = await SnippetRunner.RunAsync(compiled.Image!);

        Assert.Equal("before", run.Output.Trim());
        Assert.Equal("stop", Assert.IsType<InvalidOperationException>(run.Exception).Message);
    }

    [Fact]
    public void Diagnostics_go_to_the_editor_as_json()
    {
        var json = PlaygroundDiagnostic.ToJson([new PlaygroundDiagnostic("ADONET003", false, 3, 5, 3, 9, "a \"quoted\" message")]);

        Assert.Equal("""[{"id":"ADONET003","error":false,"line":3,"column":5,"endLine":3,"endColumn":9,"message":"a \u0022quoted\u0022 message"}]""", json);
    }

    // ---- share links ----

    [Fact]
    public void Code_survives_a_share_link()
    {
        var code = "Console.WriteLine(\"héllo ✓\");\n// line two\n";

        var link = PlaygroundLink.Parse(new PlaygroundLink(Code: code).ToQuery());

        Assert.Equal(code, link.Code);
        Assert.Null(link.Sample);
        Assert.DoesNotMatch("[+/=]", PlaygroundLink.Encode(code));
    }

    [Fact]
    public void A_sample_link_names_the_sample()
    {
        var query = new PlaygroundLink(Sample: "reading/into-your-own-type").ToQuery();

        Assert.Equal("?sample=reading%2Finto-your-own-type", query);
        Assert.Equal("reading/into-your-own-type", PlaygroundLink.Parse(query).Sample);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?sample=no-such-sample")]
    [InlineData("?code=***")]
    [InlineData("?code=AAAA")]
    [InlineData("?other=1")]
    public void An_unknown_or_broken_link_opens_the_default_sample(string query)
    {
        Assert.Equal(new PlaygroundLink(), PlaygroundLink.Parse(query));
    }

    // ---- the site's "Try it" links ----

    [Fact]
    public void The_site_links_exactly_the_samples_and_each_link_opens_its_sample()
    {
        var linked = new List<string>();
        foreach (var (page, block, code) in Blocks())
        {
            if (!SiteCodeBlockRenderer.Runnable(block, code))
            {
                continue;
            }

            var query = SiteCodeBlockRenderer.PlaygroundQuery(code);
            var sample = Samples.Matching(PlaygroundLink.Parse(query).Code ?? string.Empty);
            Assert.True(sample is not null, $"The Try it link of {page}:{block.Line + 1} opens no sample.");
            Assert.Equal(page, sample.Page);
            linked.Add(sample.Name);
        }

        Assert.Equal(Samples.All.Select(s => s.Name).Order(), linked.Order());
    }

    // ---- helpers ----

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
