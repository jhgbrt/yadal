using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Net.Code.ADONet.SourceGenerators;
using Net.Code.ADONet.SourceGenerators.Sql;

namespace Net.Code.ADONet.Playground;

/// <summary>An error or warning, at its place in the reader's code (1-based lines and columns, end exclusive).</summary>
internal sealed record PlaygroundDiagnostic(string Id, bool IsError, int Line, int Column, int EndLine, int EndColumn, string Message)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"Line {Line}: {(IsError ? "error" : "warning")} {Id}: {Message}");

    /// <summary>
    /// As the editor takes them: a JSON array of <c>{ id, error, line, column, endLine, endColumn, message }</c>,
    /// written here so that trimming can't drop a property.
    /// </summary>
    public static string ToJson(IEnumerable<PlaygroundDiagnostic> diagnostics)
    {
        using var buffer = new MemoryStream();
        using (var writer = new System.Text.Json.Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            foreach (var diagnostic in diagnostics)
            {
                writer.WriteStartObject();
                writer.WriteString("id", diagnostic.Id);
                writer.WriteBoolean("error", diagnostic.IsError);
                writer.WriteNumber("line", diagnostic.Line);
                writer.WriteNumber("column", diagnostic.Column);
                writer.WriteNumber("endLine", diagnostic.EndLine);
                writer.WriteNumber("endColumn", diagnostic.EndColumn);
                writer.WriteString("message", diagnostic.Message);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}

/// <summary>The compiled program, or null when there are errors; and every error and warning.</summary>
internal sealed record CompileResult(byte[]? Image, IReadOnlyList<PlaygroundDiagnostic> Diagnostics);

/// <summary>
/// Compiles the reader's code as a console program, as DocumentationSnippetTests compiles the examples: C# preview,
/// nullable enabled, the implicit usings of a console project, the mapping source generator and the SQL analyzer
/// (ADONET001-005). The references are the reference assemblies embedded in the playground (see the project file).
/// </summary>
internal sealed class SnippetCompiler(IReadOnlyList<MetadataReference> references)
{
    public const string FileName = "Program.cs";

    private static readonly Lazy<SnippetCompiler> SharedInstance = new(() => new SnippetCompiler(LoadReferences()));

    /// <summary>The compiler with the playground's references, loaded on first use.</summary>
    public static SnippetCompiler Shared => SharedInstance.Value;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview);

    private static readonly CSharpCompilationOptions CompilationOptions = new(
        OutputKind.ConsoleApplication,
        nullableContextOptions: NullableContextOptions.Enable,
        // The browser has one thread.
        concurrentBuild: false,
        // As the SDK does: the library and SQLite reference older framework versions than the reference assemblies.
        specificDiagnosticOptions: new Dictionary<string, ReportDiagnostic>
        {
            ["CS1701"] = ReportDiagnostic.Suppress,
            ["CS1702"] = ReportDiagnostic.Suppress,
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

    public IReadOnlyList<MetadataReference> References => references;

    public async Task<CompileResult> CompileAsync(string code, CancellationToken cancellationToken = default)
    {
        var compilation = CSharpCompilation.Create(
            "Playground",
            [
                CSharpSyntaxTree.ParseText(code, ParseOptions, FileName, cancellationToken: cancellationToken),
                CSharpSyntaxTree.ParseText(ImplicitUsings, ParseOptions, "GlobalUsings.cs", cancellationToken: cancellationToken),
            ],
            references,
            CompilationOptions);
        CSharpGeneratorDriver.Create(new MappingGenerator())
            .WithUpdatedParseOptions(ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var generatorDiagnostics, cancellationToken);

        using var image = new MemoryStream();
        var emitted = generated.Emit(image, cancellationToken: cancellationToken);

        var analyzerDiagnostics = await generated
            .WithAnalyzers(
                ImmutableArray.Create<DiagnosticAnalyzer>(new SqlLiteralAnalyzer()),
                new CompilationWithAnalyzersOptions(new AnalyzerOptions([]), onAnalyzerException: null, concurrentAnalysis: false, logAnalyzerExecutionTime: false))
            .GetAnalyzerDiagnosticsAsync(cancellationToken);

        var diagnostics = generatorDiagnostics.Concat(emitted.Diagnostics).Concat(analyzerDiagnostics)
            .Where(diagnostic => diagnostic.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .Select(ToPlayground)
            .Distinct()
            .OrderBy(diagnostic => diagnostic.Line).ThenBy(diagnostic => diagnostic.Column)
            .ToList();
        return new CompileResult(emitted.Success ? image.ToArray() : null, diagnostics);
    }

    private static PlaygroundDiagnostic ToPlayground(Diagnostic diagnostic)
    {
        var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        var span = diagnostic.Location.GetLineSpan();
        var inCode = diagnostic.Location.IsInSource && span.Path == FileName;
        if (!inCode && diagnostic.Location.IsInSource)
        {
            // In generated code or the implicit usings: shown on the first line, naming the file.
            message = $"{Path.GetFileName(span.Path)}: {message}";
        }

        return new PlaygroundDiagnostic(
            diagnostic.Id,
            diagnostic.Severity == DiagnosticSeverity.Error,
            inCode ? span.StartLinePosition.Line + 1 : 1,
            inCode ? span.StartLinePosition.Character + 1 : 1,
            inCode ? span.EndLinePosition.Line + 1 : 1,
            inCode ? span.EndLinePosition.Character + 1 : 1,
            message);
    }

    /// <summary>The reference assemblies embedded under <c>refs/</c>.</summary>
    public static IReadOnlyList<MetadataReference> LoadReferences()
    {
        const string prefix = "refs/";
        var assembly = typeof(SnippetCompiler).Assembly;
        return [.. assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return (MetadataReference)MetadataReference.CreateFromStream(stream, filePath: name[prefix.Length..]);
            })];
    }
}
