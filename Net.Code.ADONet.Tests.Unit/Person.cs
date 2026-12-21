using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Net.Code.ADONet.Tests.Unit
{
    [MapFromDataRecord]
    public partial class Person
    {
        public int Id { get; set; }
        // ReSharper disable UnusedAutoPropertyAccessor.Local
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public static IEnumerable<Person> GetList() => GetMultiResultSet().SelectMany(p => p);
        public static Person[][] GetMultiResultSet()
        {
            var data = new[]
                       {
                           new[]
                           {
                               new Person {Id = 1, FirstName = "FirstPersonOfFirstList", LastName = "Janssens"}
                           },
                           new[]
                           {
                               new Person {Id = 2, FirstName = "FirstPersonOfSecondList", LastName = "Janssens"},
                               new Person {Id = 3, FirstName = "SecondPersonOfSecondList", LastName = "Peeters"}
                           },
                           new[]
                           {
                               new Person {Id = 4, FirstName = "FirstPersonOfThirdList", LastName = "Janssens"},
                               new Person {Id = 5, FirstName = "SecondPersonOfThirdList", LastName = "Peeters"}
                           }
                       };
            return data;
        }

        // ReSharper restore UnusedAutoPropertyAccessor.Local
        public static Person[] GetSingleResultSet()
        {
            var data = new[] { new Person { Id = 1, FirstName = "FirstName", LastName = "Janssens" } };
            return data;
        }

        public static async Task VerifySingleResultSet(IEnumerable<Person> result)
        {
            await Assert.That(result.Single().Id).IsEqualTo(1);
        }
        public static async Task VerifyDataTable(DataTable result)
        {
            await Assert.That(result.Rows[0]["Id"]).IsEqualTo(1);
        }

        private static async Task VerifyIds(IEnumerable<int> all)
        {
            var expected = 1;
            foreach (var id in all)
            {
                await Assert.That(id).IsEqualTo(expected);
                expected++;
            }
        }

        public static async Task VerifyResult(Person result)
        {
            await VerifyIds(new[] { result.Id });
        }

        public static async Task VerifyMultiResultSet(
            IReadOnlyCollection<Person> result1,
            IReadOnlyCollection<Person> result2
            )
        {
            var lists = new[]
            {
                result1,
                result2
            };

            await VerifyIds(from list in lists from item in list select item.Id);
        }

        public static async Task VerifyMultiResultSet(
            IReadOnlyCollection<Person> result1,
            IReadOnlyCollection<Person> result2,
            IReadOnlyCollection<Person> result3
            )
        {
            var lists = new[]
            {
                result1,
                result2,
                result3
            };
            await VerifyIds(from list in lists from item in list select item.Id);
        }
        public static async Task VerifyMultiResultSet(
            IReadOnlyCollection<Person> result1,
            IReadOnlyCollection<Person> result2,
            IReadOnlyCollection<Person> result3,
            IReadOnlyCollection<Person> result4
        )
        {
            var lists = new[]
            {
                result1,
                result2,
                result3,
                result4,
            };
            await VerifyIds(from list in lists from item in list select item.Id);
        }
        public static async Task VerifyMultiResultSet(
            IReadOnlyCollection<Person> result1,
            IReadOnlyCollection<Person> result2,
            IReadOnlyCollection<Person> result3,
            IReadOnlyCollection<Person> result4,
            IReadOnlyCollection<Person> result5
            )
        {
            var lists = new[]
            {
                result1,
                result2,
                result3,
                result4,
                result5
            };
            await VerifyIds(from list in lists from item in list select item.Id);
        }

        public static Person From(IDataRecord r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            FirstName = r.GetString(r.GetOrdinal("FirstName")),
            LastName = r.GetString(r.GetOrdinal("LastName"))
        };
    }
}
