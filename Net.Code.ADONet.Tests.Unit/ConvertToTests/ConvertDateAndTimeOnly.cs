using System;
using System.Data;
using System.Linq;

namespace Net.Code.ADONet.Tests.Unit.ConvertToTests
{
    // Npgsql 10 returns DateOnly for 'date' and TimeOnly for 'time' columns from IDataRecord.GetValue;
    // other providers (SqlClient, SQLite, ...) return DateTime / TimeSpan. DateOnly and TimeOnly do not
    // implement IConvertible, so Convert.ChangeType cannot convert between them and the classic types.
    public class ConvertDateAndTimeOnly
    {
        static readonly DateOnly Date = new(2000, 1, 2);
        static readonly TimeOnly Time = new(13, 14, 15);

        [Test]
        public async Task DateOnly_ToDateTime() => await Assert.That(ConvertTo<DateTime>.From(Date)).IsEqualTo(new DateTime(2000, 1, 2));

        [Test]
        public async Task DateOnly_ToNullableDateTime() => await Assert.That(ConvertTo<DateTime?>.From(Date)).IsEqualTo(new DateTime(2000, 1, 2));

        [Test]
        public async Task DateTime_ToDateOnly() => await Assert.That(ConvertTo<DateOnly>.From(new DateTime(2000, 1, 2))).IsEqualTo(Date);

        [Test]
        public async Task DateTime_ToNullableDateOnly() => await Assert.That(ConvertTo<DateOnly?>.From(new DateTime(2000, 1, 2))).IsEqualTo(Date);

        [Test]
        public async Task DateOnly_ToDateOnly() => await Assert.That(ConvertTo<DateOnly>.From(Date)).IsEqualTo(Date);

        [Test]
        public async Task DbNull_ToNullableDateOnly() => await Assert.That(ConvertTo<DateOnly?>.From(DBNull.Value)).IsNull();

        [Test]
        public async Task TimeOnly_ToTimeSpan() => await Assert.That(ConvertTo<TimeSpan>.From(Time)).IsEqualTo(new TimeSpan(13, 14, 15));

        [Test]
        public async Task TimeOnly_ToNullableTimeSpan() => await Assert.That(ConvertTo<TimeSpan?>.From(Time)).IsEqualTo(new TimeSpan(13, 14, 15));

        [Test]
        public async Task TimeSpan_ToTimeOnly() => await Assert.That(ConvertTo<TimeOnly>.From(new TimeSpan(13, 14, 15))).IsEqualTo(Time);

        [Test]
        public async Task TimeSpan_ToNullableTimeOnly() => await Assert.That(ConvertTo<TimeOnly?>.From(new TimeSpan(13, 14, 15))).IsEqualTo(Time);

        [Test]
        public async Task DateTimeOffset_ToDateTimeOffset()
        {
            // DateTimeOffset is not IConvertible either; a value of the exact target type must pass through.
            var value = new DateTimeOffset(2000, 1, 2, 3, 4, 5, TimeSpan.FromHours(2));
            await Assert.That(ConvertTo<DateTimeOffset>.From(value)).IsEqualTo(value);
        }

        public class PersonWithDateTime
        {
            public int Id { get; set; }
            public DateTime BirthDate { get; set; }
            public DateTime? LastSeen { get; set; }
        }

        public record PersonRecordWithDateTime(int Id, DateTime BirthDate, DateTime? LastSeen);

        public class PersonWithDateOnly
        {
            public int Id { get; set; }
            public DateOnly BirthDate { get; set; }
            public DateOnly? LastSeen { get; set; }
        }

        static IDataReader NpgsqlLikeReader()
        {
            var table = new DataTable();
            table.Columns.Add("Id", typeof(int));
            table.Columns.Add("BirthDate", typeof(DateOnly));
            table.Columns.Add("LastSeen", typeof(DateOnly));
            table.Rows.Add(1, Date, DBNull.Value);
            table.Rows.Add(2, Date, new DateOnly(2024, 5, 6));
            return table.CreateDataReader();
        }

        static IDataReader SqlServerLikeReader()
        {
            var table = new DataTable();
            table.Columns.Add("Id", typeof(int));
            table.Columns.Add("BirthDate", typeof(DateTime));
            table.Columns.Add("LastSeen", typeof(DateTime));
            table.Rows.Add(1, new DateTime(2000, 1, 2), DBNull.Value);
            table.Rows.Add(2, new DateTime(2000, 1, 2), new DateTime(2024, 5, 6));
            return table.CreateDataReader();
        }

        static T[] Map<T>(IDataReader reader)
        {
            var map = reader.GetMapper<T>(DbConfig.Default);
            var result = new System.Collections.Generic.List<T>();
            while (reader.Read()) result.Add(map(reader));
            return result.ToArray();
        }

        [Test]
        public async Task Class_WithDateTimeProperties_MapsFromDateOnlyColumns()
        {
            var people = Map<PersonWithDateTime>(NpgsqlLikeReader());
            await Assert.That(people[0].BirthDate).IsEqualTo(new DateTime(2000, 1, 2));
            await Assert.That(people[0].LastSeen).IsNull();
            await Assert.That(people[1].LastSeen).IsEqualTo(new DateTime(2024, 5, 6));
        }

        [Test]
        public async Task Record_WithDateTimeParameters_MapsFromDateOnlyColumns()
        {
            var people = Map<PersonRecordWithDateTime>(NpgsqlLikeReader());
            await Assert.That(people[0]).IsEqualTo(new PersonRecordWithDateTime(1, new DateTime(2000, 1, 2), null));
            await Assert.That(people[1]).IsEqualTo(new PersonRecordWithDateTime(2, new DateTime(2000, 1, 2), new DateTime(2024, 5, 6)));
        }

        [Test]
        public async Task Class_WithDateOnlyProperties_MapsFromDateTimeColumns()
        {
            var people = Map<PersonWithDateOnly>(SqlServerLikeReader());
            await Assert.That(people[0].BirthDate).IsEqualTo(Date);
            await Assert.That(people[0].LastSeen).IsNull();
            await Assert.That(people[1].LastSeen).IsEqualTo(new DateOnly(2024, 5, 6));
        }
    }
}
