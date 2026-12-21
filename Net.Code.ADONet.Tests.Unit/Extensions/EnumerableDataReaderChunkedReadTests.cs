using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Text;


namespace Net.Code.ADONet.Tests.Unit.Extensions
{
    public class EnumerableDataReaderChunkedReadTests
    {
        class Item
        {
            public byte[]? Bytes { get; set; }
            public char[]? Chars { get; set; }
            public string? Text { get; set; }
        }

        private static DbDataReader ReaderFor(Item item)
        {
            var reader = new[] { item }.AsDataReader();
            if (!reader.Read()) Assert.Fail("Expected a row.");
            return reader;
        }

        private static byte[] ReadAllBytes(DbDataReader reader, int ordinal, int chunkSize)
        {
            var result = new List<byte>();
            var buffer = new byte[chunkSize];
            long offset = 0;
            long read;
            while ((read = reader.GetBytes(ordinal, offset, buffer, 0, chunkSize)) > 0)
            {
                result.AddRange(buffer.Take((int)read));
                offset += read;
            }
            return result.ToArray();
        }

        [Test]
        [Arguments(10, 4)]
        [Arguments(12, 4)]
        [Arguments(3, 4)]
        [Arguments(1, 1)]
        public async Task GetBytes_ReadInChunks_ReassemblesFullArray(int size, int chunkSize)
        {
            var data = Enumerable.Range(1, size).Select(i => (byte)i).ToArray();
            var reader = ReaderFor(new Item { Bytes = data });

            var result = ReadAllBytes(reader, reader.GetOrdinal("Bytes"), chunkSize);

            await Assert.That(result).IsEquivalentTo(data, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetBytes_LastPartialChunk_ReturnsRemainingCount()
        {
            var data = Enumerable.Range(1, 10).Select(i => (byte)i).ToArray();
            var reader = ReaderFor(new Item { Bytes = data });
            var buffer = new byte[4];

            var read = reader.GetBytes(reader.GetOrdinal("Bytes"), 8, buffer, 0, 4);

            await Assert.That(read).IsEqualTo(2);
            await Assert.That(buffer.Take(2).ToArray()).IsEquivalentTo(new byte[] { 9, 10 }, CollectionOrdering.Matching);
        }

        [Test]
        [Arguments(10)]
        [Arguments(11)]
        [Arguments(100)]
        public async Task GetBytes_DataOffsetAtOrPastEnd_ReturnsZero(long dataOffset)
        {
            var reader = ReaderFor(new Item { Bytes = new byte[10] });

            var read = reader.GetBytes(reader.GetOrdinal("Bytes"), dataOffset, new byte[4], 0, 4);

            await Assert.That(read).IsEqualTo(0);
        }

        [Test]
        public async Task GetBytes_NullBuffer_ReturnsTotalLength()
        {
            var reader = ReaderFor(new Item { Bytes = new byte[10] });

            var length = reader.GetBytes(reader.GetOrdinal("Bytes"), 0, null, 0, 0);

            await Assert.That(length).IsEqualTo(10);
        }

        [Test]
        public async Task GetChars_NullBuffer_ReturnsTotalLength()
        {
            var reader = ReaderFor(new Item { Text = "hello" });

            var length = reader.GetChars(reader.GetOrdinal("Text"), 0, null, 0, 0);

            await Assert.That(length).IsEqualTo(5);
        }

        [Test]
        public async Task GetBytes_NonZeroBufferOffset_CopiesIntoBufferAtOffset()
        {
            var data = new byte[] { 1, 2, 3, 4, 5 };
            var reader = ReaderFor(new Item { Bytes = data });
            var buffer = new byte[6];

            var read = reader.GetBytes(reader.GetOrdinal("Bytes"), 1, buffer, 2, 10);

            // limited by available buffer space (6 - 2 = 4)
            await Assert.That(read).IsEqualTo(4);
            await Assert.That(buffer).IsEquivalentTo(new byte[] { 0, 0, 2, 3, 4, 5 }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetChars_StringProperty_ReadsCharsOfString()
        {
            var reader = ReaderFor(new Item { Text = "0123456789" });
            var buffer = new char[4];

            var read = reader.GetChars(reader.GetOrdinal("Text"), 8, buffer, 0, 4);

            await Assert.That(read).IsEqualTo(2);
            await Assert.That(new string(buffer, 0, 2)).IsEqualTo("89");
        }

        [Test]
        public async Task GetChars_StringProperty_ChunkedReadReassemblesString()
        {
            var reader = ReaderFor(new Item { Text = "The quick brown fox" });
            var ordinal = reader.GetOrdinal("Text");
            var buffer = new char[4];
            var result = new StringBuilder();
            long offset = 0;
            long read;
            while ((read = reader.GetChars(ordinal, offset, buffer, 0, buffer.Length)) > 0)
            {
                result.Append(buffer, 0, (int)read);
                offset += read;
            }

            await Assert.That(result.ToString()).IsEqualTo("The quick brown fox");
        }

        [Test]
        public async Task GetChars_CharArrayProperty_ReadsChunk()
        {
            var reader = ReaderFor(new Item { Chars = "0123456789".ToCharArray() });
            var buffer = new char[4];

            var read = reader.GetChars(reader.GetOrdinal("Chars"), 7, buffer, 1, 3);

            await Assert.That(read).IsEqualTo(3);
            await Assert.That(buffer).IsEquivalentTo(new[] { '\0', '7', '8', '9' }, CollectionOrdering.Matching);
        }

        [Test]
        public async Task GetBytes_NullValue_ReturnsZero()
        {
            var reader = ReaderFor(new Item { Bytes = null });
            var ordinal = reader.GetOrdinal("Bytes");

            await Assert.That(reader.IsDBNull(ordinal)).IsTrue();
            await Assert.That(reader.GetBytes(ordinal, 0, new byte[4], 0, 4)).IsEqualTo(0);
            await Assert.That(reader.GetBytes(ordinal, 0, null, 0, 0)).IsEqualTo(0);
        }

        [Test]
        public async Task GetChars_NullValue_ReturnsZero()
        {
            var reader = ReaderFor(new Item { Text = null, Chars = null });

            await Assert.That(reader.GetChars(reader.GetOrdinal("Text"), 0, new char[4], 0, 4)).IsEqualTo(0);
            await Assert.That(reader.GetChars(reader.GetOrdinal("Chars"), 0, new char[4], 0, 4)).IsEqualTo(0);
        }
    }
}
