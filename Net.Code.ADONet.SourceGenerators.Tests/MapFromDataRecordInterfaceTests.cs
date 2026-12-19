using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.Collections.Immutable;
using System.Data;
using System.Reflection;
using System.Runtime.Loader;

namespace Net.Code.ADONet.SourceGenerators.Tests;

/// <summary>
/// The generator makes partial [MapFromDataRecord] types implement IMapFromDataRecord&lt;T&gt;, and warns (ADONET002)
/// when a type or a containing type is not partial.
/// </summary>
public class MapFromDataRecordInterfaceTests
{
    // A generic method constrained to IMapFromDataRecord<T>, as the library's AsEnumerable<T>() is.
    const string Reader = """
        public static class Reader
        {
            public static T Read<T>(System.Data.IDataRecord record) where T : Net.Code.ADONet.IMapFromDataRecord<T> => T.Map(record);
        }
        """;

    [Theory]
    [InlineData("public partial record Person(int Id, string Name);")]
    [InlineData("public partial class Person { public int Id { get; set; } public string Name { get; set; } = \"\"; }")]
    public void PartialType_ImplementsInterface_ExplicitlyAndLikeTheMapper(string declaration)
    {
        var source = $$"""
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            {{declaration}}

            {{Reader}}
            """;

        var (assembly, diagnostics) = Generated.Compile(source);
        Assert.Empty(diagnostics);

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        Assert.Contains(person.GetInterfaces(), i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapFromDataRecord<>) && i.GetGenericArguments()[0] == person);
        // explicit: the type's own public surface has no Map
        Assert.Null(person.GetMethod("Map", BindingFlags.Public | BindingFlags.Static));

        var viaInterface = Generated.Read(assembly, person, Row(1, "Alice"));
        var viaMapper = assembly.GetType("My.Namespace.PersonMapper", throwOnError: true)!.GetMethod("ToPerson")!.Invoke(null, [Row(1, "Alice")]);
        Assert.Equal(1, person.GetProperty("Id")!.GetValue(viaInterface));
        Assert.Equal("Alice", person.GetProperty("Name")!.GetValue(viaInterface));
        Assert.Equal(person.GetProperty("Id")!.GetValue(viaMapper), person.GetProperty("Id")!.GetValue(viaInterface));
        Assert.Equal(person.GetProperty("Name")!.GetValue(viaMapper), person.GetProperty("Name")!.GetValue(viaInterface));
    }

    [Fact]
    public void PositionalRecord_WithOneProperty_GetsAMapper()
    {
        // its copy constructor also has one parameter
        var source = $$"""
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            public partial record Person(int Id);

            {{Reader}}
            """;

        var (assembly, diagnostics) = Generated.Compile(source);
        Assert.Empty(diagnostics);

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        Assert.Contains(person.GetInterfaces(), i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapFromDataRecord<>) && i.GetGenericArguments()[0] == person);
        Assert.NotNull(assembly.GetType("My.Namespace.PersonMapper")?.GetMethod("ToPerson"));
        Assert.Equal(7, person.GetProperty("Id")!.GetValue(Generated.Read(assembly, person, Row(7, "ignored"))));
    }

    [Theory]
    [InlineData("public partial class Outer")]
    [InlineData("public static partial class Outer")]
    [InlineData("public partial record Outer")]
    [InlineData("public partial struct Outer")]
    public void NestedPartialType_InPartialContainer_ImplementsInterface(string container)
    {
        var source = $$"""
            using Net.Code.ADONet;
            namespace My.Namespace;

            {{container}}
            {
                [MapFromDataRecord]
                public partial record Person(int Id, string Name);
            }

            {{Reader}}
            """;

        var (assembly, diagnostics) = Generated.Compile(source);
        Assert.Empty(diagnostics);

        var person = assembly.GetType("My.Namespace.Outer+Person", throwOnError: true)!;
        var p = Generated.Read(assembly, person, Row(2, "Bob"));
        Assert.Equal(2, person.GetProperty("Id")!.GetValue(p));
        Assert.Equal("Bob", person.GetProperty("Name")!.GetValue(p));
    }

    [Fact]
    public void TypeThatDeclaresItsOwnMap_Compiles_AndTheInterfaceUsesTheGeneratedMapping()
    {
        var source = $$"""
            using System.Data;
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            public partial record Person(int Id, string Name)
            {
                public static Person Map(IDataRecord r) => new(-1, "own");
            }

            {{Reader}}
            """;

        var (assembly, diagnostics) = Generated.Compile(source);
        Assert.Empty(diagnostics);

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        var p = Generated.Read(assembly, person, Row(3, "Carol"));
        Assert.Equal(3, person.GetProperty("Id")!.GetValue(p));
        Assert.Equal("Carol", person.GetProperty("Name")!.GetValue(p));
    }

    [Fact]
    public void NoImplementation_WithoutVirtualStaticsInInterfaces()
    {
        // A core library without RuntimeFeature.VirtualStaticsInInterfaces, like netstandard2.0 or .NET 6.
        var corlib = CSharpCompilation.Create("corlib",
                [CSharpSyntaxTree.ParseText("""
                    namespace System
                    {
                        public class Object { }
                        public abstract class ValueType { }
                        public abstract class Enum : ValueType { }
                        public struct Void { }
                        public struct Boolean { }
                        public struct Int32 { }
                        public sealed class String { }
                        public abstract class Attribute { }
                        public class Type { }
                    }
                    """)],
                [],
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .ToMetadataReference();
        var source = """
            namespace Net.Code.ADONet
            {
                public sealed class MapFromDataRecordAttribute : System.Attribute { }
                public interface IMapFromDataRecord<T> where T : IMapFromDataRecord<T> { }
            }
            namespace My.Namespace
            {
                [Net.Code.ADONet.MapFromDataRecord]
                public partial class Person { public int Id { get; set; } }
            }
            """;
        var compilation = CSharpCompilation.Create("NoVirtualStatics", [CSharpSyntaxTree.ParseText(source)], [corlib],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        Assert.False(compilation.SupportsRuntimeCapability(RuntimeCapability.VirtualStaticsInInterfaces));

        var result = CSharpGeneratorDriver.Create(new MappingGenerator()).RunGenerators(compilation).GetRunResult();

        var generated = Assert.Single(result.GeneratedTrees).ToString();
        Assert.Contains("class PersonMapper", generated);
        Assert.DoesNotContain("IMapFromDataRecord", generated);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void NonPartialType_Warns_ADONET002_AndStillGeneratesTheMapper()
    {
        var source = """
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            public record Person(int Id, string Name);
            """;

        var (result, compilation) = Generated.Run(source);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("ADONET002", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("'Person'", diagnostic.GetMessage());
        Assert.Contains("partial", diagnostic.GetMessage());
        Assert.Equal("Person", diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan));
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(compilation.GetTypeByMetadataName("My.Namespace.PersonMapper"));
        Assert.DoesNotContain("IMapFromDataRecord", Assert.Single(result.GeneratedTrees).ToString());
    }

    [Fact]
    public void NonPartialContainingType_Warns_ADONET002_NamingTheContainer()
    {
        var source = """
            using Net.Code.ADONet;
            namespace My.Namespace;

            public class Outer
            {
                [MapFromDataRecord]
                public partial record Person(int Id, string Name);
            }
            """;

        var (result, compilation) = Generated.Run(source);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("ADONET002", diagnostic.Id);
        Assert.Contains("'Outer'", diagnostic.GetMessage());
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Theory]
    [InlineData("public record Person(int Id, string Name);", "CS0311")]
    [InlineData("public class Person { public int Id { get; set; } }", "CS0311")]
    [InlineData("public struct Person { public int Id { get; set; } }", "CS0315")]
    public void GenericRead_WithTypeWithoutGeneratedMapper_DoesNotCompile(string declaration, string expectedError)
    {
        var source = $$"""
            using Net.Code.ADONet;
            namespace My.Namespace;

            {{declaration}}

            public static class Use
            {
                public static object Read(CommandBuilder cb) => cb.AsEnumerable<Person>();
            }
            """;

        var (_, compilation) = Generated.Run(source);

        var error = Assert.Single(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Equal(expectedError, error.Id);
    }

    static DataTableReader Row(int id, string name)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.Rows.Add(id, name);
        var reader = table.CreateDataReader();
        Assert.True(reader.Read());
        return reader;
    }

    internal static class Generated
    {
        static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

        static readonly MetadataReference[] References = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Append(typeof(IMapFromDataRecord<>).Assembly.Location)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();

        public static (GeneratorDriverRunResult Result, Compilation Compilation) Run(string source)
        {
            var compilation = CSharpCompilation.Create(
                "InterfaceTests_" + Guid.NewGuid().ToString("N"),
                [CSharpSyntaxTree.ParseText(source, ParseOptions)],
                References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            var driver = CSharpGeneratorDriver.Create([new MappingGenerator().AsSourceGenerator()], parseOptions: ParseOptions)
                .RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
            return (driver.GetRunResult(), output);
        }

        public static (Assembly Assembly, ImmutableArray<Diagnostic> Diagnostics) Compile(string source)
        {
            var (result, compilation) = Run(source);
            using var stream = new MemoryStream();
            var emitted = compilation.Emit(stream);
            Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
            stream.Position = 0;
            var context = new AssemblyLoadContext(compilation.AssemblyName, isCollectible: true);
            return (context.LoadFromStream(stream), result.Diagnostics);
        }

        public static object Read(Assembly assembly, Type type, IDataRecord record)
        {
            var read = assembly.GetType("My.Namespace.Reader", throwOnError: true)!.GetMethod("Read")!.MakeGenericMethod(type);
            try
            {
                return read.Invoke(null, [record])!;
            }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }
    }
}
