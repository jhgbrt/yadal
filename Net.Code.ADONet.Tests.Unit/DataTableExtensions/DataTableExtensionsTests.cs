using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace Net.Code.ADONet.Tests.Unit.DataTableExtensions
{
    public class ToDataTableTests
    {
        public class Person
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public Guid UniqueID { get; set; }
            public string Description { get; set; }
            public string Address { get; set; }
        }

        IEnumerable<Person> People
        {
            get { return Enumerable.Range(0, 10000).Select(i => new Person
                                                               {
                                                                   Id = 1,
                                                                   Name = "Person " + i,
                                                                   Description = "Description of person " + i,
                                                                   Address = "Address of person " + i,
                                                                   UniqueID = Guid.NewGuid()
                                                               }); }
        }

        [Fact]
        public void ToDataTable()
        {
            var sw = Stopwatch.StartNew();
            People.ToDataTable();
            Console.WriteLine(sw.Elapsed);

            sw = Stopwatch.StartNew();
            People.ToDataTable();
            Console.WriteLine(sw.Elapsed);
        }
    }
}
