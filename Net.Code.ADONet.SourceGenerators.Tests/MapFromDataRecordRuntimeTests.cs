using System.ComponentModel.DataAnnotations.Schema;
using System.Data;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Net.Code.ADONet.SourceGenerators.Tests;

/// <summary>
/// Runs the generator, compiles the generated mapping code into an in-memory assembly
/// and exercises the generated To&lt;Type&gt; extension against real data readers.
/// </summary>
public class MapFromDataRecordRuntimeTests
{
    const string ClassSource = """
        using Net.Code.ADONet;
        namespace My.Namespace;

        [MapFromDataRecord]
        public class Person
        {
            public int Id { get; set; }
            public string Name { get; set; } = "";
            public string? MiddleName { get; set; }
        }
        """;

    const string RecordSource = """
        using Net.Code.ADONet;
        namespace My.Namespace;

        [MapFromDataRecord]
        public record Person(int Id, string Name, string? MiddleName);
        """;

    public static IEnumerable<string> Kinds() => ["class", "record"];

    static string SourceFor(string kind) => kind == "record" ? RecordSource : ClassSource;

    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsCorrectly_WhenSameTypeIsReadFromQueriesWithDifferentColumnOrder(string kind)
    {
        var map = GeneratedMapper.Create(SourceFor(kind), "My.Namespace.PersonMapper", "ToPerson");

        using (var reader1 = CreateReader(("Id", typeof(int)), ("Name", typeof(string)), ("MiddleName", typeof(string)))
            .With(1, "Alice", "A."))
        {
            await Assert.That(reader1.Read()).IsTrue();
            var p1 = map(reader1);
            await Assert.That(Get(p1, "Id")).IsEqualTo(1);
            await Assert.That(Get(p1, "Name")).IsEqualTo("Alice");
            await Assert.That(Get(p1, "MiddleName")).IsEqualTo("A.");
        }

        using (var reader2 = CreateReader(("MiddleName", typeof(string)), ("Name", typeof(string)), ("Id", typeof(int)))
            .With("B.", "Bob", 2))
        {
            await Assert.That(reader2.Read()).IsTrue();
            var p2 = map(reader2);
            await Assert.That(Get(p2, "Id")).IsEqualTo(2);
            await Assert.That(Get(p2, "Name")).IsEqualTo("Bob");
            await Assert.That(Get(p2, "MiddleName")).IsEqualTo("B.");
        }
    }

    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsDbNullToNull_ForNullableReferenceTypeProperty(string kind)
    {
        var map = GeneratedMapper.Create(SourceFor(kind), "My.Namespace.PersonMapper", "ToPerson");

        using var reader = CreateReader(("Id", typeof(int)), ("Name", typeof(string)), ("MiddleName", typeof(string)))
            .With(1, "Alice", DBNull.Value);

        await Assert.That(reader.Read()).IsTrue();
        var p = map(reader);
        await Assert.That(Get(p, "Id")).IsEqualTo(1);
        await Assert.That(Get(p, "Name")).IsEqualTo("Alice");
        await Assert.That(Get(p, "MiddleName")).IsNull();
    }

    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task Throws_NamingTheColumn_WhenNullForNonNullableValueTypeProperty(string kind)
    {
        var map = GeneratedMapper.Create(SourceFor(kind), "My.Namespace.PersonMapper", "ToPerson");

        using var reader = CreateReader(("Id", typeof(int)), ("Name", typeof(string)), ("MiddleName", typeof(string)))
            .With(DBNull.Value, "Alice", "A.");

        await Assert.That(reader.Read()).IsTrue();
        Exception? e = null;
        try
        {
            map(reader);
        }
        catch (Exception exception)
        {
            e = exception;
        }
        if (e is System.Reflection.TargetInvocationException { InnerException: { } inner }) e = inner;
        var nullReference = await Assert.That(e).IsTypeOf<NullReferenceException>();
        await Assert.That(nullReference!.Message).Contains("'Id'");
    }

    const string DateTimeClassSource = """
        using System;
        using Net.Code.ADONet;
        namespace My.Namespace;

        [MapFromDataRecord]
        public class Shift
        {
            public DateOnly Day { get; set; }
            public DateOnly? EndDay { get; set; }
            public TimeOnly Start { get; set; }
            public TimeOnly? End { get; set; }
        }
        """;

    const string DateTimeRecordSource = """
        using System;
        using Net.Code.ADONet;
        namespace My.Namespace;

        [MapFromDataRecord]
        public record Shift(DateOnly Day, DateOnly? EndDay, TimeOnly Start, TimeOnly? End);
        """;

    static string DateTimeSourceFor(string kind) => kind == "record" ? DateTimeRecordSource : DateTimeClassSource;

    static readonly DateOnly Day = new(2024, 5, 6);
    static readonly TimeOnly Start = new(8, 30);

    // Npgsql 10+ reports 'date' and 'time' columns as DateOnly / TimeOnly
    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsDateOnlyAndTimeOnly_FromDateOnlyAndTimeOnlyColumns(string kind)
    {
        var map = GeneratedMapper.Create(DateTimeSourceFor(kind), "My.Namespace.ShiftMapper", "ToShift");

        using var reader = CreateReader(("Day", typeof(DateOnly)), ("EndDay", typeof(DateOnly)), ("Start", typeof(TimeOnly)), ("End", typeof(TimeOnly)))
            .With(Day, DBNull.Value, Start, new TimeOnly(17, 0));

        await Assert.That(reader.Read()).IsTrue();
        var s = map(reader);
        await Assert.That(Get(s, "Day")).IsEqualTo(Day);
        await Assert.That(Get(s, "EndDay")).IsNull();
        await Assert.That(Get(s, "Start")).IsEqualTo(Start);
        await Assert.That(Get(s, "End")).IsEqualTo(new TimeOnly(17, 0));
    }

    // SqlClient, Sqlite, MySql, ... report 'date' and 'time' columns as DateTime / TimeSpan
    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsDateOnlyAndTimeOnly_FromDateTimeAndTimeSpanColumns(string kind)
    {
        var map = GeneratedMapper.Create(DateTimeSourceFor(kind), "My.Namespace.ShiftMapper", "ToShift");

        using var reader = CreateReader(("Day", typeof(DateTime)), ("EndDay", typeof(DateTime)), ("Start", typeof(TimeSpan)), ("End", typeof(TimeSpan)))
            .With(new DateTime(2024, 5, 6), new DateTime(2024, 5, 7), new TimeSpan(8, 30, 0), DBNull.Value);

        await Assert.That(reader.Read()).IsTrue();
        var s = map(reader);
        await Assert.That(Get(s, "Day")).IsEqualTo(Day);
        await Assert.That(Get(s, "EndDay")).IsEqualTo(new DateOnly(2024, 5, 7));
        await Assert.That(Get(s, "Start")).IsEqualTo(Start);
        await Assert.That(Get(s, "End")).IsNull();
    }

    const string OtherTypesClassSource = """
        using System;
        using Net.Code.ADONet;
        namespace My.Namespace;

        public enum Status { Active = 1, Inactive = 2 }
        public enum Level : byte { Low = 1, High = 200 }

        [MapFromDataRecord]
        public class Item
        {
            public TimeSpan Duration { get; set; }
            public TimeSpan? Pause { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
            public DateTimeOffset? DeletedAt { get; set; }
            public byte[] Photo { get; set; } = [];
            public byte[]? Thumbnail { get; set; }
            public Status Status { get; set; }
            public Status? PreviousStatus { get; set; }
            public Level Level { get; set; }
        }
        """;

    const string OtherTypesRecordSource = """
        using System;
        using Net.Code.ADONet;
        namespace My.Namespace;

        public enum Status { Active = 1, Inactive = 2 }
        public enum Level : byte { Low = 1, High = 200 }

        [MapFromDataRecord]
        public record Item(TimeSpan Duration, TimeSpan? Pause, DateTimeOffset CreatedAt, DateTimeOffset? DeletedAt,
            byte[] Photo, byte[]? Thumbnail, Status Status, Status? PreviousStatus, Level Level);
        """;

    static string OtherTypesSourceFor(string kind) => kind == "record" ? OtherTypesRecordSource : OtherTypesClassSource;

    static readonly DateTimeOffset Created = new(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(2));

    static readonly (string, Type)[] OtherTypesColumns =
    [
        ("Duration", typeof(TimeSpan)), ("Pause", typeof(TimeSpan)), ("CreatedAt", typeof(DateTimeOffset)), ("DeletedAt", typeof(DateTimeOffset)),
        ("Photo", typeof(byte[])), ("Thumbnail", typeof(byte[])), ("Status", typeof(int)), ("PreviousStatus", typeof(int)), ("Level", typeof(byte)),
    ];

    // each column holds the type that maps most directly to the property
    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsOtherTypes_FromMatchingColumns(string kind)
    {
        var map = GeneratedMapper.Create(OtherTypesSourceFor(kind), "My.Namespace.ItemMapper", "ToItem");

        using var reader = CreateReader(OtherTypesColumns)
            .With(TimeSpan.FromMinutes(90), DBNull.Value, Created, DBNull.Value, new byte[] { 1, 2, 3 }, DBNull.Value, 2, DBNull.Value, (byte)200);

        await Assert.That(reader.Read()).IsTrue();
        var item = map(reader);
        await Assert.That(Get(item, "Duration")).IsEqualTo(TimeSpan.FromMinutes(90));
        await Assert.That(Get(item, "Pause")).IsNull();
        await Assert.That(Get(item, "CreatedAt")).IsEqualTo(Created);
        await Assert.That(Get(item, "DeletedAt")).IsNull();
        await Assert.That((byte[])Get(item, "Photo")!).IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);
        await Assert.That(Get(item, "Thumbnail")).IsNull();
        await Assert.That(Get(item, "Status")!.ToString()).IsEqualTo("Inactive");
        await Assert.That(Get(item, "PreviousStatus")).IsNull();
        await Assert.That(Get(item, "Level")!.ToString()).IsEqualTo("High");
    }

    // the other representations that providers use: TimeOnly for 'time' (Npgsql 10), DateTime for
    // timestamps (e.g. Npgsql timestamptz, UTC), Int64 integers (Sqlite) and enums stored as strings
    [Test]
    [MethodDataSource(nameof(Kinds))]
    public async Task MapsOtherTypes_FromAlternativeColumnTypes(string kind)
    {
        var map = GeneratedMapper.Create(OtherTypesSourceFor(kind), "My.Namespace.ItemMapper", "ToItem");

        using var reader = CreateReader(
                ("Duration", typeof(TimeOnly)), ("Pause", typeof(TimeOnly)), ("CreatedAt", typeof(DateTime)), ("DeletedAt", typeof(DateTime)),
                ("Photo", typeof(byte[])), ("Thumbnail", typeof(byte[])), ("Status", typeof(string)), ("PreviousStatus", typeof(long)), ("Level", typeof(long)))
            .With(new TimeOnly(1, 30), new TimeOnly(0, 15), new DateTime(2024, 5, 6, 5, 8, 9, DateTimeKind.Utc), new DateTime(2024, 5, 7, 0, 0, 0, DateTimeKind.Utc),
                new byte[] { 1 }, new byte[] { 2 }, "inactive", 1L, 1L);

        await Assert.That(reader.Read()).IsTrue();
        var item = map(reader);
        await Assert.That(Get(item, "Duration")).IsEqualTo(TimeSpan.FromMinutes(90));
        await Assert.That(Get(item, "Pause")).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(Get(item, "CreatedAt")).IsEqualTo(Created); // same instant
        await Assert.That(Get(item, "DeletedAt")).IsEqualTo(new DateTimeOffset(2024, 5, 7, 0, 0, 0, TimeSpan.Zero));
        await Assert.That((byte[])Get(item, "Thumbnail")!).IsEquivalentTo(new byte[] { 2 }, CollectionOrdering.Matching);
        await Assert.That(Get(item, "Status")!.ToString()).IsEqualTo("Inactive");
        await Assert.That(Get(item, "PreviousStatus")!.ToString()).IsEqualTo("Active");
        await Assert.That(Get(item, "Level")!.ToString()).IsEqualTo("Low");
    }

    static object? Get(object o, string property) => o.GetType().GetProperty(property)!.GetValue(o);

    static ReaderBuilder CreateReader(params (string name, Type type)[] columns)
    {
        var table = new DataTable();
        foreach (var (name, type) in columns)
            // DataTable drops DateTimeKind by default; keep it, like real providers do
            table.Columns.Add(name, type).DateTimeMode = type == typeof(DateTime) ? DataSetDateTime.Utc : DataSetDateTime.UnspecifiedLocal;
        return new ReaderBuilder(table);
    }

    sealed class ReaderBuilder(DataTable table)
    {
        public DataTableReader With(params object[] values)
        {
            table.Rows.Add(values);
            return table.CreateDataReader();
        }
    }

    static class GeneratedMapper
    {
        public static Func<IDataRecord, object> Create(string source, string mapperTypeName, string methodName)
        {
            var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
            var syntaxTree = CSharpSyntaxTree.ParseText(source, parseOptions);

            var trustedAssemblies = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

            var references = trustedAssemblies
                .Concat([
                    typeof(MapFromDataRecordAttribute).Assembly.Location,
                    typeof(ColumnAttribute).Assembly.Location,
                ])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
                .ToArray();

            var compilation = CSharpCompilation.Create(
                assemblyName: "GeneratedMapperRuntimeTests_" + Guid.NewGuid().ToString("N"),
                syntaxTrees: [syntaxTree],
                references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

            GeneratorDriver driver = CSharpGeneratorDriver.Create([new MappingGenerator().AsSourceGenerator()], parseOptions: parseOptions);
            driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);
            if (generatorDiagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
                Assert.Fail(string.Join(Environment.NewLine, generatorDiagnostics));

            using var stream = new MemoryStream();
            var emitResult = outputCompilation.Emit(stream);
            if (!emitResult.Success)
                Assert.Fail(string.Join(Environment.NewLine, emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

            stream.Position = 0;
            var context = new AssemblyLoadContext(compilation.AssemblyName, isCollectible: true);
            var assembly = context.LoadFromStream(stream);
            var method = assembly.GetType(mapperTypeName, throwOnError: true)!
                .GetMethod(methodName, BindingFlags.Public | BindingFlags.Static)!;

            return record =>
            {
                try
                {
                    return method.Invoke(null, [record])!;
                }
                catch (TargetInvocationException e) when (e.InnerException is not null)
                {
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                    throw;
                }
            };
        }
    }
}
