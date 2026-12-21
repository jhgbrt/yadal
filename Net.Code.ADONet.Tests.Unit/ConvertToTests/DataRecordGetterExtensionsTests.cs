#nullable enable
using System;
using System.Data;

namespace Net.Code.ADONet.Tests.Unit.ConvertToTests
{
    public class DataRecordGetterExtensionsTests
    {
        static readonly DateOnly Date = new(2000, 1, 2);
        static readonly TimeOnly Time = new(13, 14, 15);

        static DataTableReader Reader(Type dateType, object date, Type timeType, object time)
        {
            var table = new DataTable();
            table.Columns.Add("d", dateType);
            table.Columns.Add("t", timeType);
            table.Rows.Add(date, time);
            var reader = table.CreateDataReader();
            if (!reader.Read()) Assert.Fail("Expected a row.");
            return reader;
        }

        static DataTableReader NpgsqlLike() => Reader(typeof(DateOnly), Date, typeof(TimeOnly), Time);
        static DataTableReader SqlServerLike() => Reader(typeof(DateTime), new DateTime(2000, 1, 2), typeof(TimeSpan), new TimeSpan(13, 14, 15));

        [Test]
        public async Task GetDateOnly_FromDateOnlyColumn() => await Assert.That(NpgsqlLike().GetDateOnly(0)).IsEqualTo(Date);

        [Test]
        public async Task GetDateOnly_FromDateTimeColumn() => await Assert.That(SqlServerLike().GetDateOnly(0)).IsEqualTo(Date);

        [Test]
        public async Task GetTimeOnly_FromTimeOnlyColumn() => await Assert.That(NpgsqlLike().GetTimeOnly(1)).IsEqualTo(Time);

        [Test]
        public async Task GetTimeOnly_FromTimeSpanColumn() => await Assert.That(SqlServerLike().GetTimeOnly(1)).IsEqualTo(Time);

        // a record that is not a DbDataReader goes through IDataRecord.GetValue
        [Test]
        public async Task PlainDataRecord_FromDateOnlyAndTimeOnlyColumns()
        {
            IDataRecord record = new PlainRecord(NpgsqlLike());
            await Assert.That(record.GetDateOnly(0)).IsEqualTo(Date);
            await Assert.That(record.GetTimeOnly(1)).IsEqualTo(Time);
        }

        [Test]
        public async Task PlainDataRecord_FromDateTimeAndTimeSpanColumns()
        {
            IDataRecord record = new PlainRecord(SqlServerLike());
            await Assert.That(record.GetDateOnly(0)).IsEqualTo(Date);
            await Assert.That(record.GetTimeOnly(1)).IsEqualTo(Time);
        }

        public enum Status { Active = 1, Inactive = 2 }
        public enum Level : byte { Low = 1, High = 200 }
        public enum Big : long { Huge = long.MaxValue }

        static DataTableReader Single(Type type, object value)
        {
            var table = new DataTable();
            // DataTable drops DateTimeKind by default; keep it, like real providers do
            table.Columns.Add("c", type).DateTimeMode = type == typeof(DateTime) ? DataSetDateTime.Utc : DataSetDateTime.UnspecifiedLocal;
            table.Rows.Add(value);
            var reader = table.CreateDataReader();
            if (!reader.Read()) Assert.Fail("Expected a row.");
            return reader;
        }

        [Test]
        [Arguments(typeof(int), 2)]
        [Arguments(typeof(long), 2L)]
        [Arguments(typeof(short), (short)2)]
        [Arguments(typeof(byte), (byte)2)]
        [Arguments(typeof(decimal), 2)]
        [Arguments(typeof(string), "Inactive")]
        [Arguments(typeof(string), "inactive")]
        [Arguments(typeof(string), "2")]
        public async Task GetEnum_FromColumnOfType(Type columnType, object value)
            => await Assert.That(Single(columnType, Convert.ChangeType(value, columnType)).GetEnum<Status>(0)).IsEqualTo(Status.Inactive);

        [Test]
        public async Task GetEnum_ByteBacked() => await Assert.That(Single(typeof(int), 200).GetEnum<Level>(0)).IsEqualTo(Level.High);

        [Test]
        public async Task GetEnum_LongBacked() => await Assert.That(Single(typeof(long), long.MaxValue).GetEnum<Big>(0)).IsEqualTo(Big.Huge);

        [Test]
        public async Task GetEnum_PlainDataRecord() => await Assert.That(((IDataRecord)new PlainRecord(Single(typeof(long), 2L))).GetEnum<Status>(0)).IsEqualTo(Status.Inactive);

        [Test]
        public async Task GetTimeSpan_FromTimeSpanColumn() => await Assert.That(Single(typeof(TimeSpan), TimeSpan.FromMinutes(90)).GetTimeSpan(0)).IsEqualTo(TimeSpan.FromMinutes(90));

        [Test]
        public async Task GetTimeSpan_FromTimeOnlyColumn() => await Assert.That(Single(typeof(TimeOnly), Time).GetTimeSpan(0)).IsEqualTo(new TimeSpan(13, 14, 15));

        [Test]
        public async Task GetDateTimeOffset_FromDateTimeOffsetColumn()
        {
            var value = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.FromHours(2));
            await Assert.That(Single(typeof(DateTimeOffset), value).GetDateTimeOffset(0)).IsEqualTo(value);
        }

        [Test]
        public async Task GetDateTimeOffset_FromUtcDateTimeColumn()
        {
            var value = Single(typeof(DateTime), new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc)).GetDateTimeOffset(0);
            await Assert.That(value).IsEqualTo(new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero));
            await Assert.That(value.Offset).IsEqualTo(TimeSpan.Zero);
        }

        [Test]
        public async Task GetByteArray() => await Assert.That(Single(typeof(byte[]), new byte[] { 1, 2, 3 }).GetByteArray(0)).IsEquivalentTo(new byte[] { 1, 2, 3 }, CollectionOrdering.Matching);

        [Test]
        public async Task ConvertTo_DateTimeOffset_FromUtcDateTime()
            => await Assert.That(ConvertTo<DateTimeOffset?>.From(new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc))).IsEqualTo(new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero));

        sealed class PlainRecord(IDataRecord inner) : IDataRecord
        {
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
            public int GetOrdinal(string name) => inner.GetOrdinal(name);
            public string GetString(int i) => inner.GetString(i);
            public object GetValue(int i) => inner.GetValue(i);
            public int GetValues(object[] values) => inner.GetValues(values);
            public bool IsDBNull(int i) => inner.IsDBNull(i);
        }
    }
}
