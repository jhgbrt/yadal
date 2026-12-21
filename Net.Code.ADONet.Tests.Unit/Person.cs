using System.Collections.Generic;
using System.Data;
using System.Linq;
using Xunit;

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

        public static void VerifySingleResultSet(IEnumerable<Person> result)
        {
            Assert.Equal(1, result.Single().Id);
        }
        public static void VerifyDataTable(DataTable result)
        {
            Assert.Equal(1, result.Rows[0]["Id"]);
        }

        private static void VerifyIds(IEnumerable<int> all)
        {
            var expected = 1;
            foreach (var id in all)
            {
                Assert.Equal(expected, id);
                expected++;
            }
        }

        public static void VerifyResult(Person result)
        {
            VerifyIds(new[] { result.Id });
        }

        public static void VerifyMultiResultSet(
            IReadOnlyCollection<Person> result1,
            IReadOnlyCollection<Person> result2
            )
        {
            var lists = new[]
            {
                result1,
                result2
            };

            VerifyIds(from list in lists from item in list select item.Id);
        }

        public static void VerifyMultiResultSet(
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
            VerifyIds(from list in lists from item in list select item.Id);
        }
        public static void VerifyMultiResultSet(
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
            VerifyIds(from list in lists from item in list select item.Id);
        }
        public static void VerifyMultiResultSet(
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
            VerifyIds(from list in lists from item in list select item.Id);
        }

        public static Person From(IDataRecord r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            FirstName = r.GetString(r.GetOrdinal("FirstName")),
            LastName = r.GetString(r.GetOrdinal("LastName"))
        };
    }
}
