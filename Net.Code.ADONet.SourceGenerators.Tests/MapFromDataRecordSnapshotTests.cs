using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Net.Code.ADONet.SourceGenerators.Tests;

public class Person
{
    public int Id { get; set; }
    [Column("TheAge")]
    public int? Age { get; set; }
    public float Float { get; set; }
    public float? NullableFloat { get; set; }
    public double Double { get; set; }
    public double? NullableDouble { get; set; }
    public short Short { get; set; }
    public short? NullableShort { get; set; }
    public long Long { get; set; }
    public long? NullableLong { get; set; }
    public char Char { get; set; }
    public char? NullableChar { get; set; }
    public byte Byte { get; set; }
    public byte? NullableByte { get; set; }
    public Guid MyGuid { get; set; }
    public Guid? NullableGuid { get; set; }
    public bool IsGood { get; set; }
    public bool? IsBad { get; set; }
    public DateTime BirthDate { get; set; }
    public DateTime? LastSeen { get; set; }
    public string Name { get; set; } = "";
    public string? MiddleName { get; set; }
}

public static class ModuleInitializer
{
    [ModuleInitializer]
    public static void Init()
    {
        VerifySourceGenerators.Initialize();
    }
}

public class MapFromDataRecordSnapshotTests
{

    [Test]
    [Arguments(NamingConvention.PascalCase)]
    [Arguments(NamingConvention.lowercase)]
    [Arguments(NamingConvention.UPPERCASE)]
    public async Task GeneratesMapFromDataRecordExtensionsCorrectlyForClass(NamingConvention convention)
    {
        var source = $$"""
            using Net.Code.ADONet;
            using System;
            using System.ComponentModel.DataAnnotations.Schema;
            namespace My.Namespace;

            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.{{convention}})]
            public partial class Person
            {
                public int Id { get; set; }
                [Column("TheAge")]
                public int? Age { get; set; }
                public float Float { get; set; }
                public float? NullableFloat { get; set; }
                public double Double { get; set; }
                public double? NullableDouble { get; set; }
                public short Short { get; set; }
                public short? NullableShort { get; set; }
                public long Long { get; set; }
                public long? NullableLong { get; set; }
                public char Char { get; set; }
                public char? NullableChar { get; set; }
                public byte Byte { get; set; }
                public byte? NullableByte { get; set; }
                public Guid MyGuid { get; set; }
                public Guid? NullableGuid { get; set; }
                public bool IsGood { get; set; }
                public bool? IsBad { get; set; }
                public DateTime BirthDate { get; set; }
                public DateTime? LastSeen { get; set; }
                public DateOnly HireDate { get; set; }
                public DateOnly? ExitDate { get; set; }
                public TimeOnly StartTime { get; set; }
                public TimeOnly? EndTime { get; set; }
                public TimeSpan Duration { get; set; }
                public TimeSpan? Pause { get; set; }
                public DateTimeOffset CreatedAt { get; set; }
                public DateTimeOffset? DeletedAt { get; set; }
                public byte[] Photo { get; set; }
                public byte[]? Thumbnail { get; set; }
                public Status Status { get; set; }
                public Status? PreviousStatus { get; set; }
                public string Name { get; set; }
                public string? MiddleName { get; set; }
            }

            public enum Status { Active, Inactive }
            """;

        // Pass the source code to our helper and snapshot test the output
        var result = TestHelper.Verify(source, convention);
        await result;
    }
    [Test]
    [Arguments(NamingConvention.PascalCase)]
    [Arguments(NamingConvention.lowercase)]
    [Arguments(NamingConvention.UPPERCASE)]
    public async Task GeneratesMapFromDataRecordExtensionsCorrectlyForRecord(NamingConvention convention)
    {
        var source = $$"""
            using Net.Code.ADONet;
            using System;
            using System.ComponentModel.DataAnnotations.Schema;
            namespace My.Namespace;

            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.{{convention}})]
            public partial record Person(int Id, int? Age, string Name);
            """;

        // Pass the source code to our helper and snapshot test the output
        var result = TestHelper.Verify(source, convention);
        await result;
    }
}


public class UnsupportedPropertyTypeTests
{
    [Test]
    public async Task ReportsDiagnostic_AndGeneratesNothing_ForUnsupportedPropertyType()
    {
        var source = """
            using Net.Code.ADONet;
            using System.Collections.Generic;
            namespace My.Namespace;

            [MapFromDataRecord]
            public class Person
            {
                public int Id { get; set; }
                public List<int> Numbers { get; set; } = new();
            }
            """;

        var compilation = CSharpCompilation.Create("UnsupportedTypeTests",
            [CSharpSyntaxTree.ParseText(source)],
            AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !a.IsDynamic && !string.IsNullOrEmpty(a.Location))
                .Select(a => MetadataReference.CreateFromFile(a.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var result = CSharpGeneratorDriver.Create(new MappingGenerator()).RunGenerators(compilation).GetRunResult();

        var diagnostic = await Assert.That(result.Diagnostics).HasSingleItem();
        await Assert.That(diagnostic.Id).IsEqualTo("ADONET001");
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Error);
        await Assert.That(diagnostic.GetMessage()).Contains("'Numbers'");
        await Assert.That(diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)).IsEqualTo("Numbers");
        await Assert.That(result.GeneratedTrees).IsEmpty();
    }
}

public static class TestHelper
{

    public static Task Verify<T>(string source, T args)
    {

        SyntaxTree syntaxTree = CSharpSyntaxTree.ParseText(source);

        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
            .Cast<MetadataReference>()
            .Concat([
                MetadataReference.CreateFromFile(typeof(ColumnAttribute).Assembly.Location)
                ])
            .ToArray();

        var compilation = CSharpCompilation.Create(
            assemblyName: "SourceGeneratorTests",
            syntaxTrees: [syntaxTree],
                        references,
                        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));


        var generator = new MappingGenerator();

        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation,
                                                          out var outputCompilation,
                                                          out var diagnostics);


        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
            Assert.Fail(string.Join(Environment.NewLine, diagnostics));

        return Verifier.Verify(driver).UseParameters(args);
    }
}

