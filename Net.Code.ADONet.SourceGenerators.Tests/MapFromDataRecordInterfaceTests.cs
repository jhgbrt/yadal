using System.Collections.Immutable;
using System.Data;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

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

    [Test]
    [Arguments("public partial record Person(int Id, string Name);")]
    [Arguments("public partial class Person { public int Id { get; set; } public string Name { get; set; } = \"\"; }")]
    public async Task PartialType_ImplementsInterface_ExplicitlyAndLikeTheMapper(string declaration)
    {
        var source = $$"""
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            {{declaration}}

            {{Reader}}
            """;

        var (assembly, diagnostics) = Generated.Compile(source);
        await Assert.That(diagnostics).IsEmpty();

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        await Assert.That(person.GetInterfaces()).Contains(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapFromDataRecord<>) && i.GetGenericArguments()[0] == person);
        // explicit: the type's own public surface has no Map
        await Assert.That(person.GetMethod("Map", BindingFlags.Public | BindingFlags.Static)).IsNull();

        var viaInterface = Generated.Read(assembly, person, Row(1, "Alice"));
        var viaMapper = assembly.GetType("My.Namespace.PersonMapper", throwOnError: true)!.GetMethod("ToPerson")!.Invoke(null, [Row(1, "Alice")]);
        await Assert.That(person.GetProperty("Id")!.GetValue(viaInterface)).IsEqualTo(1);
        await Assert.That(person.GetProperty("Name")!.GetValue(viaInterface)).IsEqualTo("Alice");
        await Assert.That(person.GetProperty("Id")!.GetValue(viaInterface)).IsEqualTo(person.GetProperty("Id")!.GetValue(viaMapper));
        await Assert.That(person.GetProperty("Name")!.GetValue(viaInterface)).IsEqualTo(person.GetProperty("Name")!.GetValue(viaMapper));
    }

    [Test]
    public async Task PositionalRecord_WithOneProperty_GetsAMapper()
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
        await Assert.That(diagnostics).IsEmpty();

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        await Assert.That(person.GetInterfaces()).Contains(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IMapFromDataRecord<>) && i.GetGenericArguments()[0] == person);
        await Assert.That(assembly.GetType("My.Namespace.PersonMapper")?.GetMethod("ToPerson")).IsNotNull();
        await Assert.That(person.GetProperty("Id")!.GetValue(Generated.Read(assembly, person, Row(7, "ignored")))).IsEqualTo(7);
    }

    [Test]
    [Arguments("public partial class Outer")]
    [Arguments("public static partial class Outer")]
    [Arguments("public partial record Outer")]
    [Arguments("public partial struct Outer")]
    public async Task NestedPartialType_InPartialContainer_ImplementsInterface(string container)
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
        await Assert.That(diagnostics).IsEmpty();

        var person = assembly.GetType("My.Namespace.Outer+Person", throwOnError: true)!;
        var p = Generated.Read(assembly, person, Row(2, "Bob"));
        await Assert.That(person.GetProperty("Id")!.GetValue(p)).IsEqualTo(2);
        await Assert.That(person.GetProperty("Name")!.GetValue(p)).IsEqualTo("Bob");
    }

    [Test]
    public async Task TypeThatDeclaresItsOwnMap_Compiles_AndTheInterfaceUsesTheGeneratedMapping()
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
        await Assert.That(diagnostics).IsEmpty();

        var person = assembly.GetType("My.Namespace.Person", throwOnError: true)!;
        var p = Generated.Read(assembly, person, Row(3, "Carol"));
        await Assert.That(person.GetProperty("Id")!.GetValue(p)).IsEqualTo(3);
        await Assert.That(person.GetProperty("Name")!.GetValue(p)).IsEqualTo("Carol");
    }

    [Test]
    public async Task NoImplementation_WithoutVirtualStaticsInInterfaces()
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
        await Assert.That(compilation.SupportsRuntimeCapability(RuntimeCapability.VirtualStaticsInInterfaces)).IsFalse();

        var result = CSharpGeneratorDriver.Create(new MappingGenerator()).RunGenerators(compilation).GetRunResult();

        var generated = (await Assert.That(result.GeneratedTrees).HasSingleItem()).ToString();
        await Assert.That(generated).Contains("class PersonMapper");
        await Assert.That(generated).DoesNotContain("IMapFromDataRecord");
        await Assert.That(result.Diagnostics).IsEmpty();
    }

    [Test]
    public async Task NonPartialType_Warns_ADONET002_AndStillGeneratesTheMapper()
    {
        var source = """
            using Net.Code.ADONet;
            namespace My.Namespace;

            [MapFromDataRecord]
            public record Person(int Id, string Name);
            """;

        var (result, compilation) = Generated.Run(source);

        var diagnostic = await Assert.That(result.Diagnostics).HasSingleItem();
        await Assert.That(diagnostic.Id).IsEqualTo("ADONET002");
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Warning);
        await Assert.That(diagnostic.GetMessage()).Contains("'Person'");
        await Assert.That(diagnostic.GetMessage()).Contains("partial");
        await Assert.That(diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan)).IsEqualTo("Person");
        await Assert.That(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
        await Assert.That(compilation.GetTypeByMetadataName("My.Namespace.PersonMapper")).IsNotNull();
        await Assert.That((await Assert.That(result.GeneratedTrees).HasSingleItem()).ToString()).DoesNotContain("IMapFromDataRecord");
    }

    [Test]
    public async Task NonPartialContainingType_Warns_ADONET002_NamingTheContainer()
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

        var diagnostic = await Assert.That(result.Diagnostics).HasSingleItem();
        await Assert.That(diagnostic.Id).IsEqualTo("ADONET002");
        await Assert.That(diagnostic.GetMessage()).Contains("'Outer'");
        await Assert.That(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
    }

    [Test]
    [Arguments("public record Person(int Id, string Name);", "CS0311")]
    [Arguments("public class Person { public int Id { get; set; } }", "CS0311")]
    [Arguments("public struct Person { public int Id { get; set; } }", "CS0315")]
    public async Task GenericRead_WithTypeWithoutGeneratedMapper_DoesNotCompile(string declaration, string expectedError)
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

        var error = await Assert.That(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)).HasSingleItem();
        await Assert.That(error.Id).IsEqualTo(expectedError);
    }

    static DataTableReader Row(int id, string name)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.Rows.Add(id, name);
        var reader = table.CreateDataReader();
        if (!reader.Read())
            Assert.Fail("The table has no row.");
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
            if (!emitted.Success)
                Assert.Fail(string.Join(Environment.NewLine, emitted.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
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
