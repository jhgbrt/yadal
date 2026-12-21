#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Markdig;
using Markdig.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Net.Code.ADONet.SourceGenerators;
using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.Tests.Unit.Documentation;

/// <summary>
/// Compiles every C# example in docs/ as a program of its own, against the library and its source generator as they
/// are now, with Microsoft.Data.Sqlite and Microsoft.Data.SqlClient available. When an example states what it prints,
/// it is also run and must print exactly that, in the invariant culture. Output is stated either at the end of the line
/// that prints (<c>Console.WriteLine(x); // 42</c>) or as a run of comment lines right after a line that prints or a
/// closing brace. A block marked <c>```csharp fragment</c> is skipped. The SQL analyzer runs too: an example that
/// shows one of its warnings on purpose must be a fragment.
/// </summary>
[NotInParallel(ConsoleCollection.Name)]
public sealed partial class DocumentationSnippetTests
{
    private static readonly string Docs = FindDocs();

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    // The framework, plus the packages a reader of the documentation would reference: the library and its
    // dependencies, and the SQLite provider the runnable examples use. Test-only packages are left out, so an
    // example that compiles here also compiles in a new console project.
    private static readonly string[] PackagePrefixes =
    [
        "Net.Code.ADONet.dll",
        "Microsoft.Data.",
        "Microsoft.Extensions.",
        "Microsoft.SqlServer.",
        "SQLitePCLRaw.",
    ];

    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetDirectoryName(path) != Path.GetDirectoryName(typeof(DocumentationSnippetTests).Assembly.Location));
        var packages = Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll")
            .Where(path => PackagePrefixes.Any(prefix => Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)));
        return [.. platform.Concat(packages)
            .Where(IsManaged)
            .DistinctBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path))];
    });

    // The implicit usings of a new console project.
    private const string ImplicitUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    public static TheoryData<string> Pages()
    {
        var data = new TheoryData<string>();
        foreach (var page in Directory.EnumerateFiles(Docs, "*.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Docs, path).Replace('\\', '/'))
            .Where(path => File.ReadAllText(Path.Combine(Docs, path)).Contains("```csharp", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal))
        {
            data.Add(page);
        }

        return data;
    }

    [Test]
    [MethodDataSource(nameof(Pages))]
    public async Task Every_CSharp_example_compiles_and_prints_what_it_says(string page)
    {
        var markdown = File.ReadAllText(Path.Combine(Docs, page));
        var document = Markdown.Parse(markdown, new MarkdownPipelineBuilder().UseYamlFrontMatter().Build());
        var problems = new List<string>();
        foreach (var block in document.Descendants<FencedCodeBlock>())
        {
            if (block.Info is not ("csharp" or "cs") || (block.Arguments ?? string.Empty).Contains("fragment", StringComparison.Ordinal))
            {
                continue;
            }

            var code = block.Lines.ToString();
            var where = $"{page}:{block.Line + 1}";
            var (image, errors) = Compile(code);
            if (errors.Count > 0)
            {
                problems.Add($"{where} does not compile:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", errors.Take(5))}");
                continue;
            }

            var expected = ExpectedOutput(code);
            if (expected.Count == 0)
            {
                continue;
            }

            List<string> actual;
            try
            {
                actual = Run(image!);
            }
            catch (Exception e)
            {
                problems.Add($"{where} throws {(e is TargetInvocationException { InnerException: { } inner } ? inner : e)}");
                continue;
            }

            if (!actual.SequenceEqual(expected))
            {
                problems.Add($"{where} prints{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", actual)}{Environment.NewLine}but its comments say{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", expected)}");
            }
        }

        await Assert.That(problems.Count == 0).IsTrue().Because(string.Join(Environment.NewLine + Environment.NewLine, problems));
    }

    [Test]
    public async Task The_output_comments_are_found()
    {
        var code = """
            Console.WriteLine(1); // one
            foreach (var x in new[] { 2, 3 })
            {
                Console.WriteLine(x);
            }
            // 2
            // 3

            // A remark before code, not output.
            Console.Write("4\n");
            // 4
            """;

        await Assert.That(ExpectedOutput(code)).IsEquivalentTo(["one", "2", "3", "4"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_source_generator_runs_on_examples()
    {
        var code = """
            using Net.Code.ADONet;

            Console.WriteLine(typeof(ProductMapper).Name); // ProductMapper

            [MapFromDataRecord]
            public partial record Product(int Id, string Name);
            """;

        var (image, errors) = Compile(code);
        await Assert.That(errors).IsEmpty();
        await Assert.That(Run(image!)).IsEquivalentTo(["ProductMapper"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_SQL_analyzer_runs_on_examples()
    {
        var code = """
            using Net.Code.ADONet;

            static void Delete(IDb db) => db.Sql("DELETE FROM Product WHERE Id = @id").AsNonQuery();
            """;

        var (_, errors) = Compile(code);
        await Assert.That((await Assert.That(errors).HasSingleItem()).Id).IsEqualTo("ADONET003");
    }

    /// <summary>The lines an example says it prints, in order.</summary>
    internal static List<string> ExpectedOutput(string code)
    {
        var lines = code.ReplaceLineEndings("\n").Split('\n');
        var expected = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            var inline = PrintsComment().Match(lines[i]);
            if (inline.Success)
            {
                expected.Add(inline.Groups["output"].Value.Trim());
                continue;
            }

            var previous = lines[i].Trim();
            if (previous == "}" || PrintsStatement().IsMatch(previous))
            {
                while (i + 1 < lines.Length && OutputLine().Match(lines[i + 1]) is { Success: true } output)
                {
                    expected.Add(output.Groups["output"].Value.Trim());
                    i++;
                }
            }
        }

        return expected;
    }

    /// <summary>
    /// Compiles a complete program with the library, the implicit usings of a console project and the mapping
    /// source generator. Errors, and the warnings of the SQL analyzer (ADONET003-005), are returned as errors.
    /// </summary>
    internal static (byte[]? Image, IReadOnlyList<Diagnostic> Errors) Compile(string code)
    {
        var compilation = CSharpCompilation.Create(
            "Snippet" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(code, ParseOptions), CSharpSyntaxTree.ParseText(ImplicitUsings, ParseOptions)],
            References.Value,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver
            .Create(new MappingGenerator())
            .WithUpdatedParseOptions(ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var generatorDiagnostics);
        using var image = new MemoryStream();
        var emitted = generated.Emit(image);
        var analyzerDiagnostics = generated.WithAnalyzers([new SqlLiteralAnalyzer()])
            .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
        var errors = generatorDiagnostics.Concat(emitted.Diagnostics)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Concat(analyzerDiagnostics)
            .ToList();
        return (errors.Count == 0 ? image.ToArray() : null, errors);
    }

    /// <summary>Runs a compiled program in a temporary folder and returns the lines it printed, in the invariant culture.</summary>
    internal static List<string> Run(byte[] image)
    {
        var assembly = System.Reflection.Assembly.Load(image);
        var entry = assembly.EntryPoint!;
        ResolveEventHandler resolve = (_, args) => args.Name == assembly.FullName ? assembly : null;
        var original = Console.Out;
        var culture = CultureInfo.CurrentCulture;
        var directory = Environment.CurrentDirectory;
        var scratch = Directory.CreateTempSubdirectory("yadal-docs-");
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        // The example's output is what the test checks: the tests that use the console run one at a time
        // (NotInParallel ConsoleCollection), and the writer is restored below.
#pragma warning disable TUnit0055
        Console.SetOut(output);
#pragma warning restore TUnit0055
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Environment.CurrentDirectory = scratch.FullName;
        try
        {
            var result = entry.Invoke(null, entry.GetParameters().Length == 0 ? null : [Array.Empty<string>()]);
            if (result is Task task)
            {
                task.GetAwaiter().GetResult();
            }
        }
        finally
        {
#pragma warning disable TUnit0055 // restores the writer replaced above
            Console.SetOut(original);
#pragma warning restore TUnit0055
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            CultureInfo.CurrentCulture = culture;
            Environment.CurrentDirectory = directory;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try { scratch.Delete(recursive: true); } catch (IOException) { }
        }

        return [.. output.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(line => line.Trim())];
    }

    private static bool IsManaged(string path)
    {
        try
        {
            AssemblyName.GetAssemblyName(path);
            return true;
        }
        catch (BadImageFormatException)
        {
            return false;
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

    [GeneratedRegex(@"^\s*Console\.Write(Line)?\(.*\);\s*//\s*(?<output>.+)$")]
    private static partial Regex PrintsComment();

    [GeneratedRegex(@"^Console\.Write(Line)?\(.*\);$")]
    private static partial Regex PrintsStatement();

    [GeneratedRegex(@"^\s*//\s?(?<output>.*)$")]
    private static partial Regex OutputLine();
}

/// <summary>Tests that redirect the console or change the current folder run one at a time.</summary>
public static class ConsoleCollection
{
    public const string Name = "Console";
}
