using System;
using System.Data;
using NSubstitute;

namespace Net.Code.ADONet.Tests.Unit.DataRecordExtensionTests
{
    public static class DataReaderHelper
    {
        public static IDataReader ToDataReader(this (string name, object value)[] values)
        {
            var reader = Substitute.For<IDataReader>();
            reader.FieldCount.Returns(values.Length);
            for (int i = 0; i < values.Length; i++)
            {
                reader.GetOrdinal(values[i].name).Returns(i);
                reader.GetName(i).Returns(values[i].name);
                reader.GetValue(i).Returns(values[i].value);
            }
            return reader;
        }
    }

    public class DataRecordExtension
    {
        public class MyEntity
        {
            public string? MyProperty { get; set; }
            public int? MyNullableInt1 { get; set; }
            public int? MyNullableInt2 { get; set; }
            public int MyInt1 { get; set; }
        }

        public class SomeEntity
        {
            public string? MyProperty { get; set; }
            public int? MyNullableInt1 { get; set; }
            public int? MyNullableInt2 { get; set; }
            public int MyInt1 { get; set; }
        }

        public record SomeRecord(int Id, string MyString, int? MyNullableInt, double MyDouble);
        public record struct SomeRecordStruct(int Id, string MyString, int? MyNullableInt, double MyDouble);

        [Test]
        public async Task MapTo_WhenCalled_MissingProperty_Throws_MappingException()
        {
            // until 8.0, properties without a column were left at their default
            var values = new[]
            {
                ("UnmappedProperty",  (object)"SomeValue"),
            };

            var record = values.ToDataReader();
            var config = new DbConfig(c => { }, MappingConvention.Default);

            var e = (await Assert.That(() => record.GetMapper<SomeEntity>(config)).ThrowsExactly<MappingException>())!;

            await Assert.That(e.MissingColumns).IsEquivalentTo(["MyProperty", "MyNullableInt1", "MyNullableInt2", "MyInt1"], CollectionOrdering.Matching);
            await Assert.That(e.UnmappedColumns).IsEquivalentTo(["UnmappedProperty"], CollectionOrdering.Matching);
        }

        [Test]
        public async Task MapTo_WhenCalled_EntityIsMapped()
        {
            var values = new[]
            {
                ("MyProperty",  "SomeValue"),
                ("MyNullableInt1", DBNull.Value),
                ("MyNullableInt2", 1),
                ("MyInt1", (object) 2)
            };

            var reader = values.ToDataReader();

            var config = new DbConfig(c => { }, MappingConvention.Default);
            var map = reader.GetMapper<MyEntity>(config);
            var entity = map(reader);

            await Assert.That(entity.MyProperty).IsEqualTo("SomeValue");
            await Assert.That(entity.MyNullableInt1).IsNull();
            await Assert.That(entity.MyNullableInt2).IsEqualTo(1);
            await Assert.That(entity.MyInt1).IsEqualTo(2);
        }

        [Test]
        public async Task MapTo_WhenCalled_RecordClassIsMapped()
        {
            var values = new[]
            {
                (nameof(SomeRecord.Id),  (object)1),
                (nameof(SomeRecord.MyString), "Some String"),
                (nameof(SomeRecord.MyNullableInt), DBNull.Value),
                (nameof(SomeRecord.MyDouble), (object) 2.0)
            };

            var reader = values.ToDataReader();

            var config = new DbConfig(c => { }, MappingConvention.Default);
            var map = reader.GetMapper<SomeRecord>(config);
            var entity = map(reader);

            await Assert.That(entity.Id).IsEqualTo(1);
            await Assert.That(entity.MyString).IsEqualTo("Some String");
            await Assert.That(entity.MyNullableInt).IsNull();
            await Assert.That(entity.MyDouble).IsEqualTo(2.0);
        }

        [Test]
        public async Task MapTo_WhenCalled_RecordStructIsMapped()
        {
            var values = new[]
            {
                (nameof(SomeRecord.Id),  (object)1),
                (nameof(SomeRecord.MyString), "Some String"),
                (nameof(SomeRecord.MyNullableInt), DBNull.Value),
                (nameof(SomeRecord.MyDouble), (object) 2.0)
            };

            var reader = values.ToDataReader();

            var config = new DbConfig(c => { }, MappingConvention.Default);
            var map = reader.GetMapper<SomeRecordStruct>(config);
            var entity = map(reader);

            await Assert.That(entity.Id).IsEqualTo(1);
            await Assert.That(entity.MyString).IsEqualTo("Some String");
            await Assert.That(entity.MyNullableInt).IsNull();
            await Assert.That(entity.MyDouble).IsEqualTo(2.0);
        }


        [Test]
        public async Task GivenDataReaderMock_WhenGetByNameReturnsDbNull_ResultIsNull()
        {
            var reader = Substitute.For<IDataReader>();
            reader.GetOrdinal("Id").Returns(0);
            reader[0].Returns(DBNull.Value);
            var result = reader.Get<int?>("Id");
            await Assert.That(result).IsNull();
        }
        [Test]
        public async Task GivenDataReaderMock_WhenGetByIndexReturnsDbNull_ResultIsNull()
        {
            var reader = Substitute.For<IDataReader>();
            reader[0].Returns(DBNull.Value);
            var result = reader.Get<int?>(0);
            await Assert.That(result).IsNull();
        }
        [Test]
        public async Task GivenDataReaderMock_WhenGetByNameReturnsValue_ResultIsValue()
        {
            var reader = Substitute.For<IDataReader>();
            reader.GetOrdinal("Id").Returns(0);
            reader[0].Returns(1);
            var result = reader.Get<int?>("Id");
            await Assert.That(result).IsEqualTo(1);
        }
        [Test]
        public async Task GivenDataReaderMock_WhenGetByIndexReturnsValue_ResultIsValue()
        {
            var reader = Substitute.For<IDataReader>();
            reader[0].Returns(1);
            var result = reader.Get<int?>(0);
            await Assert.That(result).IsEqualTo(1);
        }
    }
}
