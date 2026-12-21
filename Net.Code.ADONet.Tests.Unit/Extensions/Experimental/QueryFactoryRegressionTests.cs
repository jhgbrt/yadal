using System;
using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.ADONet.Tests.Unit.Extensions.Experimental
{
    public class QueryFactoryToKeyNonPrimitiveTests
    {
        record Product([property: Key] string Code, string Name);
        record Document(Guid Id, string Title);
        record Price(decimal Id, string Label);
        record Event(DateTime Id, string Label);
        enum Color { Red, Green }
        record Paint(Color Id, string Label);
        record NullableKey(int? Id, string Label);
        class Line
        {
            [Key] public string? OrderCode { get; set; }
            [Key] public int LineNumber { get; set; }
            public string? Description { get; set; }
        }

        [Test]
        public async Task StringKeyValue()
        {
            var key = QueryFactory<Product>.ToKey("ABC");
            await Assert.That(key.values.Equals(new[] { ("Code", (object)"ABC") })).IsTrue();
        }

        [Test]
        public async Task GuidKeyValue()
        {
            var id = Guid.NewGuid();
            var key = QueryFactory<Document>.ToKey(id);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)id) })).IsTrue();
        }

        [Test]
        public async Task DecimalKeyValue()
        {
            var key = QueryFactory<Price>.ToKey(12.5m);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)12.5m) })).IsTrue();
        }

        [Test]
        public async Task DateTimeKeyValue()
        {
            var d = new DateTime(2024, 1, 2);
            var key = QueryFactory<Event>.ToKey(d);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)d) })).IsTrue();
        }

        [Test]
        public async Task EnumKeyValue()
        {
            var key = QueryFactory<Paint>.ToKey(Color.Green);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)Color.Green) })).IsTrue();
        }

        [Test]
        public async Task NullableKeyWithUnderlyingValue()
        {
            var key = QueryFactory<NullableKey>.ToKey(5);
            await Assert.That(key.values.Equals(new[] { ("Id", (object)5) })).IsTrue();
        }

        [Test]
        public async Task StringKeyPropertyValue()
        {
            var key = QueryFactory<Product>.ToKey(new { Code = "ABC" });
            await Assert.That(key.values.Equals(new[] { ("Code", (object)"ABC") })).IsTrue();
        }

        [Test]
        public async Task EnumKeyPropertyValue()
        {
            var key = QueryFactory<Paint>.ToKey(new { Id = Color.Red });
            await Assert.That(key.values.Equals(new[] { ("Id", (object)Color.Red) })).IsTrue();
        }

        [Test]
        public async Task CompositeKeyWithStringStillWorks()
        {
            var key = QueryFactory<Line>.ToKey(new { OrderCode = "X", LineNumber = 3 });
            await Assert.That(key.values.Count).IsEqualTo(2);
            await Assert.That(key.values).Contains(("OrderCode", (object)"X"));
            await Assert.That(key.values).Contains(("LineNumber", (object)3));
        }

        [Test]
        public async Task IncompatibleBareValue_Throws()
        {
            var ex = (await Assert.That(() => QueryFactory<Document>.ToKey(5)).ThrowsExactly<InvalidOperationException>())!;
            await Assert.That(ex.Message).Contains("Id [Guid]");
            await Assert.That(ex.Message).Contains("Int32");
        }

        [Test]
        public async Task BareValueForCompositeKey_Throws()
        {
            await Assert.That(() => QueryFactory<Line>.ToKey("X")).ThrowsExactly<InvalidOperationException>();
        }

        [Test]
        public async Task SelectOneWithStringKey_AddsKeyParameter()
        {
            var command = new FakeCommand(new FakeConnection());
            var sql = QueryFactory<Product>.SELECTONE(MappingConvention.Default);
            var cb = new CommandBuilder(command, DbConfig.Default)
                .WithCommandText(sql)
                .WithKey(QueryFactory<Product>.ToKey("ABC"));

            await Assert.That(cb.Command.CommandText).IsEqualTo("SELECT Code, Name FROM Product WHERE Code = @Code");
            var p = (IDbDataParameter)await Assert.That(cb.Command.Parameters.Cast<IDbDataParameter>()).HasSingleItem();
            await Assert.That(p.ParameterName).IsEqualTo("Code");
            await Assert.That(p.Value).IsEqualTo("ABC");
        }
    }

    public class QueryFactoryConcurrencyTests
    {
        class ConcurrencyEntity
        {
            public int Id { get; set; }
            public string? Name { get; set; }
        }

        [Test]
        public async Task Get_ConcurrentFirstUseWithDistinctConventions_IsThreadSafe()
        {
            const int n = 500;
            var results = new ConcurrentDictionary<int, Query>();
            var conventions = Enumerable.Range(0, n)
                .Select(i =>
                {
                    var prefix = $"p{i}_";
                    return new MappingConvention(s => prefix + s, s => s, '@');
                })
                .ToArray();

            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount * 2 }, i =>
            {
                results[i] = QueryFactory<ConcurrencyEntity>.Get(conventions[i]);
            });

            for (int i = 0; i < n; i++)
            {
                await Assert.That(results[i].SelectAll).IsEqualTo($"SELECT p{i}_Id, p{i}_Name FROM p{i}_ConcurrencyEntity");
                await Assert.That(QueryFactory<ConcurrencyEntity>.Get(conventions[i])).IsEqualTo(results[i]); // equal, not necessarily cached: the cache is bounded
            }
        }
    }
}
