#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;

namespace Net.Code.ADONet.Tests.Unit.DataRecordExtensionTests
{
    public enum Kind
    {
        A = 1,
        B = 2
    }

    public class MappingConversionTests
    {
        public record IntRecord(int Id, int? Count, string? Name);

        public record EnumRecord(int Id, Kind Kind, Kind? NullableKind);

        public record ObjectRecord(int Id, object Value);

        public record BytesRecord(int Id, IEnumerable<byte> Data);

        public record NonNullableRecord(int Id, int Count, Kind Kind, Guid Key, string? Name);

        public class EnumEntity
        {
            public int Id { get; set; }
            public Kind Kind { get; set; }
            public Kind? NullableKind { get; set; }
        }

        private static readonly DbConfig Config = new DbConfig(c => { }, MappingConvention.Default);

        private static DataTable CreateTable(params (string name, Type type)[] columns)
        {
            var table = new DataTable();
            foreach (var (name, type) in columns)
                table.Columns.Add(name, type);
            return table;
        }

        private static T[] MapAll<T>(DataTable table)
        {
            using var reader = table.CreateDataReader();
            var map = reader.GetMapper<T>(Config);
            var result = new System.Collections.Generic.List<T>();
            while (reader.Read()) result.Add(map(reader));
            return result.ToArray();
        }

        [Test]
        public async Task Record_WithInt64Columns_IsMapped()
        {
            var table = CreateTable(("Id", typeof(long)), ("Count", typeof(long)), ("Name", typeof(string)));
            table.Rows.Add(1L, 5L, "first");
            table.Rows.Add(2L, DBNull.Value, DBNull.Value);

            var result = MapAll<IntRecord>(table);

            await Assert.That(result).IsEquivalentTo(new[] { new IntRecord(1, 5, "first"), new IntRecord(2, null, null) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Record_WithColumnsInDifferentOrder_IsMapped()
        {
            var table = CreateTable(("Name", typeof(string)), ("Count", typeof(long)), ("Id", typeof(long)));
            table.Rows.Add("x", 3L, 7L);

            var result = MapAll<IntRecord>(table);

            await Assert.That(result.Single()).IsEqualTo(new IntRecord(7, 3, "x"));
        }

        [Test]
        public async Task Record_WithEnumFromInt64_IsMapped()
        {
            var table = CreateTable(("Id", typeof(long)), ("Kind", typeof(long)), ("NullableKind", typeof(long)));
            table.Rows.Add(1L, 2L, 1L);
            table.Rows.Add(2L, 1L, DBNull.Value);

            var result = MapAll<EnumRecord>(table);

            await Assert.That(result).IsEquivalentTo(new[] { new EnumRecord(1, Kind.B, Kind.A), new EnumRecord(2, Kind.A, null) }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Record_WithEnumFromString_IsMapped()
        {
            var table = CreateTable(("Id", typeof(int)), ("Kind", typeof(string)), ("NullableKind", typeof(string)));
            table.Rows.Add(1, "b", "A");

            var result = MapAll<EnumRecord>(table);

            await Assert.That(result.Single()).IsEqualTo(new EnumRecord(1, Kind.B, Kind.A));
        }

        [Test]
        public async Task Class_WithEnumFromInt64_IsMapped()
        {
            var table = CreateTable(("Id", typeof(long)), ("Kind", typeof(long)), ("NullableKind", typeof(long)));
            table.Rows.Add(1L, 2L, 1L);
            table.Rows.Add(2L, 1L, DBNull.Value);

            var result = MapAll<EnumEntity>(table);

            await Assert.That(result[0].Kind).IsEqualTo(Kind.B);
            await Assert.That(result[0].NullableKind).IsEqualTo(Kind.A);
            await Assert.That(result[1].Kind).IsEqualTo(Kind.A);
            await Assert.That(result[1].NullableKind).IsNull();
        }

        [Test]
        public async Task Class_WithEnumFromInt32_IsMapped()
        {
            var table = CreateTable(("Id", typeof(int)), ("Kind", typeof(int)), ("NullableKind", typeof(int)));
            table.Rows.Add(1, 2, 2);

            var result = MapAll<EnumEntity>(table).Single();

            await Assert.That(result.Kind).IsEqualTo(Kind.B);
            await Assert.That(result.NullableKind).IsEqualTo(Kind.B);
        }

        [Test]
        public async Task Class_WithEnumFromString_IsMapped()
        {
            var table = CreateTable(("Id", typeof(int)), ("Kind", typeof(string)), ("NullableKind", typeof(string)));
            table.Rows.Add(1, "B", "a");
            table.Rows.Add(2, "a", DBNull.Value);

            var result = MapAll<EnumEntity>(table);

            await Assert.That(result[0].Kind).IsEqualTo(Kind.B);
            await Assert.That(result[0].NullableKind).IsEqualTo(Kind.A);
            await Assert.That(result[1].Kind).IsEqualTo(Kind.A);
            await Assert.That(result[1].NullableKind).IsNull();
        }

        [Test]
        public async Task Record_WithObjectParameter_AcceptsNonConvertibleValue()
        {
            var id = Guid.NewGuid();
            var table = CreateTable(("Id", typeof(int)), ("Value", typeof(Guid)));
            table.Rows.Add(1, id);

            var result = MapAll<ObjectRecord>(table).Single();

            await Assert.That(result.Id).IsEqualTo(1);
            await Assert.That(result.Value).IsEqualTo(id);
        }

        [Test]
        public async Task Record_WithObjectParameter_KeepsOriginalValueType()
        {
            var table = CreateTable(("Id", typeof(int)), ("Value", typeof(long)));
            table.Rows.Add(1, 42L);

            var result = MapAll<ObjectRecord>(table).Single();

            await Assert.That(result.Value).IsTypeOf<long>();
            await Assert.That(result.Value).IsEqualTo(42L);
        }

        [Test]
        public async Task Record_WithInterfaceParameter_AcceptsAssignableValue()
        {
            var table = CreateTable(("Id", typeof(int)), ("Data", typeof(byte[])));
            table.Rows.Add(1, new byte[] { 1, 2, 3 });

            var result = MapAll<BytesRecord>(table).Single();

            await Assert.That(result.Data).IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task Record_WithDbNullForNonNullableValueTypeParameter_Throws_LikeAPropertySetter()
        {
            // until 7.1, the constructor path silently passed default(T); the setter path threw
            var table = CreateTable(("Id", typeof(int)), ("Count", typeof(long)), ("Kind", typeof(long)), ("Key", typeof(Guid)), ("Name", typeof(string)));
            table.Rows.Add(1, DBNull.Value, 0L, Guid.Empty, "x");

            var e = (await Assert.That(() => MapAll<NonNullableRecord>(table).Single()).ThrowsExactly<NullReferenceException>())!;
            await Assert.That(e.Message).Contains("'Count'");
        }

        [Test]
        public async Task Record_WithDbNullForReferenceTypeParameter_MapsToNull()
        {
            var table = CreateTable(("Id", typeof(int)), ("Count", typeof(long)), ("Kind", typeof(long)), ("Key", typeof(Guid)), ("Name", typeof(string)));
            table.Rows.Add(1, 0L, 0L, Guid.Empty, DBNull.Value);

            await Assert.That(MapAll<NonNullableRecord>(table).Single().Name).IsNull();
        }

        private class TableCommand : FakeCommand
        {
            private readonly DataTable _table;
            public TableCommand(DataTable table) : base(new FakeConnection()) => _table = table;
            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => _table.CreateDataReader();
        }

        [Test]
        public async Task AsEnumerable_RecordWithInt64AndEnum_IsMapped()
        {
            var table = CreateTable(("Id", typeof(long)), ("Kind", typeof(long)), ("NullableKind", typeof(long)));
            table.Rows.Add(1L, 2L, DBNull.Value);

            var result = new CommandBuilder(new TableCommand(table), DbConfig.Default).AsEnumerableByReflection<EnumRecord>().ToList();

            await Assert.That(result.Single()).IsEqualTo(new EnumRecord(1, Kind.B, null));
        }

        [Test]
        public async Task AsEnumerable_ClassWithEnum_IsMapped()
        {
            var table = CreateTable(("Id", typeof(long)), ("Kind", typeof(long)), ("NullableKind", typeof(string)));
            table.Rows.Add(1L, 1L, "b");

            var result = new CommandBuilder(new TableCommand(table), DbConfig.Default).AsEnumerableByReflection<EnumEntity>().Single();

            await Assert.That(result.Kind).IsEqualTo(Kind.A);
            await Assert.That(result.NullableKind).IsEqualTo(Kind.B);
        }
    }

    public class ConvertToEnumTests
    {
        [Test]
        public async Task FromInt64_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From(1L)).IsEqualTo(Kind.A);

        [Test]
        public async Task FromInt32_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From(2)).IsEqualTo(Kind.B);

        [Test]
        public async Task FromByte_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From((byte)2)).IsEqualTo(Kind.B);

        [Test]
        public async Task FromDecimal_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From(2m)).IsEqualTo(Kind.B);

        [Test]
        public async Task FromString_CaseInsensitive_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From("b")).IsEqualTo(Kind.B);

        [Test]
        public async Task FromEnum_ReturnsEnum() => await Assert.That(ConvertTo<Kind>.From(Kind.B)).IsEqualTo(Kind.B);

        [Test]
        public async Task Nullable_FromDbNull_ReturnsNull() => await Assert.That(ConvertTo<Kind?>.From(DBNull.Value)).IsNull();

        [Test]
        public async Task Nullable_FromNull_ReturnsNull() => await Assert.That(ConvertTo<Kind?>.From(null)).IsNull();

        [Test]
        public async Task Nullable_FromInt64_ReturnsEnum() => await Assert.That(ConvertTo<Kind?>.From(1L)).IsEqualTo(Kind.A);

        [Test]
        public async Task Nullable_FromString_ReturnsEnum() => await Assert.That(ConvertTo<Kind?>.From("B")).IsEqualTo(Kind.B);

        [Test]
        public async Task FromDbNull_Throws() => await Assert.That(() => ConvertTo<Kind>.From(DBNull.Value)).ThrowsExactly<NullReferenceException>();

        [Test]
        public async Task FromUnknownString_Throws() => await Assert.That(() => ConvertTo<Kind>.From("nope")).ThrowsExactly<ArgumentException>();
    }
}
