using System;
using System.Data;

namespace Net.Code.ADONet.Tests.Unit.Extensions
{
    public class EnumerableToDatatableTests
    {
        private static readonly DataTable Datatable = new[]
        {
            new Product {Id = 1, Name = "P1", Quantity = 10},
            new Product {Id = 2, Name = "P2", Quantity = null}
        }.ToDataTable();


        [Test]
        public async Task result_contains_two_rows()
        {
            await Assert.That(Datatable.Rows.Count).IsEqualTo(2);
        }
        [Test]
        public async Task result_has_3_columns()
        {
            await Assert.That(Datatable.Columns.Count).IsEqualTo(3);
        }
        [Test]
        public async Task result_has_correct_name()
        {
            await Assert.That(Datatable.TableName).IsEqualTo("Product");
        }
        [Test]
        public async Task First_row_has_correct_values()
        {
            await Assert.That(Datatable.Rows[0]["Id"]).IsEqualTo(1);
            await Assert.That(Datatable.Rows[0]["Name"]).IsEqualTo("P1");
            await Assert.That(Datatable.Rows[0]["Quantity"]).IsEqualTo(10);
        }
        [Test]
        public async Task Second_row_has_correct_values()
        {
            await Assert.That(Datatable.Rows[1]["Id"]).IsEqualTo(2);
            await Assert.That(Datatable.Rows[1]["Name"]).IsEqualTo("P2");
            await Assert.That(Datatable.Rows[1]["Quantity"]).IsEqualTo(DBNull.Value);
        }
    }

    internal class Product
    {
        // ReSharper disable UnusedAutoPropertyAccessor.Global
        public int Id { get; set; }
        public string? Name { get; set; }
        public int? Quantity { get; set; }
        // ReSharper restore UnusedAutoPropertyAccessor.Global
    }
}
