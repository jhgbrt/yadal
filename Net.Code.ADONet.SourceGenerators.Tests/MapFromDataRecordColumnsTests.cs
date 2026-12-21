using System.Data;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Generated = Net.Code.ADONet.SourceGenerators.Tests.MapFromDataRecordInterfaceTests.Generated;

namespace Net.Code.ADONet.SourceGenerators.Tests;

/// <summary>
/// The generated IMapFromDataRecord&lt;T&gt;.Columns: one entry per mapped property, with the column name the mapper
/// looks up, the CLR type without Nullable&lt;&gt; and whether NULL is allowed.
/// </summary>
public class MapFromDataRecordColumnsTests
{
    const string Helpers = """
        public static class Reader
        {
            public static System.Collections.Generic.IReadOnlyList<Net.Code.ADONet.MappedColumn> Columns<T>() where T : Net.Code.ADONet.IMapFromDataRecord<T> => T.Columns;
            public static T Read<T>(System.Data.IDataRecord record) where T : Net.Code.ADONet.IMapFromDataRecord<T> => T.Map(record);
        }
        """;

    static (Assembly Assembly, Type Type, IReadOnlyList<MappedColumn> Columns) Compile(string declarations, string typeName = "My.Namespace.Order")
    {
        var source = $$"""
            using System;
            using System.ComponentModel.DataAnnotations.Schema;
            using Net.Code.ADONet;
            namespace My.Namespace;

            {{declarations}}

            {{Helpers}}
            """;
        var (assembly, diagnostics) = Generated.Compile(source);
        if (!diagnostics.IsEmpty)
            Assert.Fail(string.Join(Environment.NewLine, diagnostics));
        var type = assembly.GetType(typeName, throwOnError: true)!;
        var columns = (IReadOnlyList<MappedColumn>)assembly.GetType("My.Namespace.Reader", throwOnError: true)!
            .GetMethod("Columns")!.MakeGenericMethod(type).Invoke(null, null)!;
        return (assembly, type, columns);
    }

    [Test]
    public async Task Record_WithRenamedNullableColumn_UpperCase()
    {
        var (_, _, columns) = Compile("""
            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.UPPERCASE)]
            public partial record Order(int OrderId, [property: Column("CUST")] string? Customer);
            """);

        await Assert.That(columns).IsEquivalentTo([new MappedColumn("ORDER_ID", typeof(int), false), new MappedColumn("CUST", typeof(string), true)], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(NamingConvention.PascalCase, "OrderId", "OrderDate", "TheAmount")]
    [Arguments(NamingConvention.lowercase, "order_id", "order_date", "the_amount")]
    [Arguments(NamingConvention.UPPERCASE, "ORDER_ID", "ORDER_DATE", "THE_AMOUNT")]
    public async Task Class_FollowsTheNamingConvention_AlsoForColumnAttributes(NamingConvention convention, string id, string date, string amount)
    {
        var (_, _, columns) = Compile($$"""
            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.{{convention}})]
            public partial class Order
            {
                public int OrderId { get; set; }
                public DateTime? OrderDate { get; set; }
                [Column("TheAmount")]
                public decimal Amount { get; set; }
            }
            """);

        await Assert.That(columns).IsEquivalentTo([new MappedColumn(id, typeof(int), false), new MappedColumn(date, typeof(DateTime), true), new MappedColumn(amount, typeof(decimal), false)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task NullableValueAndReferenceTypes_EnumsAndBinary()
    {
        var (assembly, type, columns) = Compile("""
            public enum Status { Active = 1, Inactive = 2 }

            [MapFromDataRecord]
            public partial record Order(
                long Id, int? Quantity, string Name, string? Note, Status Status, Status? Previous,
                byte[] Photo, byte[]? Thumbnail, Guid Key, Guid? OtherKey, bool Done, TimeSpan Duration);
            """);

        var status = assembly.GetType("My.Namespace.Status", throwOnError: true)!;
        await Assert.That(columns).IsEquivalentTo([
                new MappedColumn("Id", typeof(long), false),
                new MappedColumn("Quantity", typeof(int), true),
                new MappedColumn("Name", typeof(string), false),
                new MappedColumn("Note", typeof(string), true),
                new MappedColumn("Status", status, false),
                new MappedColumn("Previous", status, true),
                new MappedColumn("Photo", typeof(byte[]), false),
                new MappedColumn("Thumbnail", typeof(byte[]), true),
                new MappedColumn("Key", typeof(Guid), false),
                new MappedColumn("OtherKey", typeof(Guid), true),
                new MappedColumn("Done", typeof(bool), false),
                new MappedColumn("Duration", typeof(TimeSpan), false),
            ], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("PascalCase")]
    [Arguments("lowercase")]
    [Arguments("UPPERCASE")]
    public async Task TheMapperReadsExactlyTheColumnsItDescribes(string convention)
    {
        var (assembly, type, columns) = Compile($$"""
            [MapFromDataRecord(ColumnNamingConvention = NamingConvention.{{convention}})]
            public partial class Order
            {
                public int OrderId { get; set; }
                [Column("CustomerName")]
                public string? Customer { get; set; }
            }
            """);

        // a row with exactly the described columns maps; GetOrdinal on a DataTableReader is case-insensitive,
        // so compare the names the mapper asks for, too
        var table = new DataTable();
        foreach (var c in columns) table.Columns.Add(c.Name, c.Type);
        table.Rows.Add(7, "x");
        var reader = new RecordingReader(table.CreateDataReader());
        await Assert.That(reader.Read()).IsTrue();
        var order = assembly.GetType("My.Namespace.Reader")!.GetMethod("Read")!.MakeGenericMethod(type).Invoke(null, [reader])!;

        await Assert.That(reader.Requested).IsEquivalentTo(columns.Select(c => c.Name), CollectionOrdering.Matching);
        await Assert.That(type.GetProperty("OrderId")!.GetValue(order)).IsEqualTo(7);
        await Assert.That(type.GetProperty("Customer")!.GetValue(order)).IsEqualTo("x");
    }

    [Test]
    public async Task ColumnsAreExplicit_AndDoNotClashWithAMemberOfTheType()
    {
        var (_, type, columns) = Compile("""
            [MapFromDataRecord]
            public partial record Order(int Id, string Name)
            {
                public static string Columns => "own";
            }
            """);

        await Assert.That(columns).IsEquivalentTo([new MappedColumn("Id", typeof(int), false), new MappedColumn("Name", typeof(string), false)], CollectionOrdering.Matching);
        await Assert.That(type.GetProperty("Columns", BindingFlags.Public | BindingFlags.Static)!.GetValue(null)).IsEqualTo("own");
    }

    [Test]
    [Arguments(NamingConvention.PascalCase, "OrderID")]
    [Arguments(NamingConvention.UPPERCASE, "ORDER_ID")]
    [Arguments(NamingConvention.lowercase, "order_id")]
    public async Task ColumnNames_GetColumnName_IsThePureNamingFunction(NamingConvention convention, string expected)
    {
        var compilation = CSharpCompilation.Create("Names",
            [CSharpSyntaxTree.ParseText("public class Order { public int OrderID { get; set; } }")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        var property = (IPropertySymbol)compilation.GetTypeByMetadataName("Order")!.GetMembers("OrderID").Single();

        await Assert.That(SourceGenerators.ColumnNames.GetColumnName(property, (global::NamingConvention)(int)convention)).IsEqualTo(expected);
    }

    /// <summary>Records the names passed to GetOrdinal.</summary>
    sealed class RecordingReader(DataTableReader inner) : IDataRecord
    {
        public List<string> Requested { get; } = [];
        public bool Read() => inner.Read();
        public int GetOrdinal(string name) { Requested.Add(name); return inner.GetOrdinal(name); }
        public object this[int i] => inner[i];
        public object this[string name] => inner[name];
        public int FieldCount => inner.FieldCount;
        public bool GetBoolean(int i) => inner.GetBoolean(i);
        public byte GetByte(int i) => inner.GetByte(i);
        public long GetBytes(int i, long fieldOffset, byte[]? buffer, int bufferoffset, int length) => inner.GetBytes(i, fieldOffset, buffer, bufferoffset, length);
        public char GetChar(int i) => inner.GetChar(i);
        public long GetChars(int i, long fieldoffset, char[]? buffer, int bufferoffset, int length) => inner.GetChars(i, fieldoffset, buffer, bufferoffset, length);
        public IDataReader GetData(int i) => inner.GetData(i);
        public string GetDataTypeName(int i) => inner.GetDataTypeName(i);
        public DateTime GetDateTime(int i) => inner.GetDateTime(i);
        public decimal GetDecimal(int i) => inner.GetDecimal(i);
        public double GetDouble(int i) => inner.GetDouble(i);
        public Type GetFieldType(int i) => inner.GetFieldType(i);
        public float GetFloat(int i) => inner.GetFloat(i);
        public Guid GetGuid(int i) => inner.GetGuid(i);
        public short GetInt16(int i) => inner.GetInt16(i);
        public int GetInt32(int i) => inner.GetInt32(i);
        public long GetInt64(int i) => inner.GetInt64(i);
        public string GetName(int i) => inner.GetName(i);
        public string GetString(int i) => inner.GetString(i);
        public object GetValue(int i) => inner.GetValue(i);
        public int GetValues(object[] values) => inner.GetValues(values);
        public bool IsDBNull(int i) => inner.IsDBNull(i);
    }
}
