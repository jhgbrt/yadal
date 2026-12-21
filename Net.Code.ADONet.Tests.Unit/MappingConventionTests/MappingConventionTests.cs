
namespace Net.Code.ADONet.Tests.Unit.MappingConventionTests
{
    public class MappingConventionTest
    {
        [Test]
        public async Task ToDbTest()
        {
            var mappingConvention = new MappingConvention(
                s => s.ToUpper(),
                s => s,
                '@'
                );

            var result = mappingConvention.ToDb("a");

            await Assert.That(result).IsEqualTo("A");
        }
        [Test]
        public async Task FromDbTest()
        {
            var mappingConvention = new MappingConvention(
                s => s,
                s => s.ToUpper(),
                '@'
                );

            var result = mappingConvention.FromDb("a");

            await Assert.That(result).IsEqualTo("A");
        }
    }
}
