using System.Data;
using System.Linq;

namespace Net.Code.ADONet.Tests.Unit
{
    // Properties with a non-public setter or getter are skipped by reflection-based mapping
    // (only public accessors are used), instead of crashing the whole mapping.
    public class MappingNonPublicAccessorTests
    {
        public class WithPrivateSetter
        {
            public int Id { get; private set; } = -1;
            public string Name { get; set; } = "";
        }

        public class WithPrivateGetter
        {
            public int Id { get; set; }
            public string Secret { private get; set; } = "";
        }

        [Test]
        public async Task MapFromRecord_SkipsPropertyWithPrivateSetter()
        {
            var table = new DataTable();
            table.Columns.Add("Id", typeof(int));
            table.Columns.Add("Name", typeof(string));
            table.Rows.Add(5, "Alice");
            using var reader = table.CreateDataReader();
            var map = reader.GetMapper<WithPrivateSetter>(DbConfig.Default);

            await Assert.That(reader.Read()).IsTrue();
            var item = map(reader);
            await Assert.That(item.Id).IsEqualTo(-1);
            await Assert.That(item.Name).IsEqualTo("Alice");
        }

        [Test]
        public async Task AsDataReader_SkipsValuesOfPropertyWithPrivateGetter()
        {
            using var reader = new[] { new WithPrivateGetter { Id = 1, Secret = "s" } }.AsDataReader();
            await Assert.That(reader.Read()).IsTrue();
            await Assert.That(reader.GetInt32(reader.GetOrdinal("Id"))).IsEqualTo(1);
        }
    }
}
