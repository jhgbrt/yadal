using System.Linq;


namespace Net.Code.ADONet.Tests.Unit.Extensions
{
    public class EnumerableDataReaderTests
    {
        class SomeClass
        {
            public int Id { get; set; }
            public char[]? CharArray { get; set; }
            public bool Bool { get; set; }
        }

        SomeClass[] Items = Enumerable.Range(2, 10).Select(i => new SomeClass
        {
            Id = i,
            CharArray = "0123456789".ToCharArray(),
            Bool = true,
        }).ToArray();

        [Test]
        public async Task AsDataReader()
        {
            var reader = Items.AsDataReader();

            reader.Read();

            var id = reader.Get<int>("Id");
            await Assert.That(id).IsEqualTo(2);

            var b = reader.Get<bool>("Bool");
            await Assert.That(b).IsTrue();

            var bytes = reader.Get<char[]>("CharArray");
            await Assert.That(new string(bytes)).IsEqualTo("0123456789");

            char[] buffer = new char[5];
            reader.GetChars(reader.GetOrdinal("CharArray"), 2, buffer, 0, 5);

            await Assert.That(new string(buffer)).IsEqualTo("23456");
        }
    }
}
