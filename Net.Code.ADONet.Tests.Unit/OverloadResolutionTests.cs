using System.Threading.Tasks;
namespace Net.Code.ADONet.Tests.Unit
{
    public class OverloadResolutionTests
    {
        public class Row { public string? Name { get; set; } }
        CommandBuilder Create() { var c = new FakeCommand(new FakeConnection()); c.SetResultSet(new[] { new Row { Name = null } }); return new CommandBuilder(c, DbConfig.Default); }
        [Test]
        public async Task UntypedLambda_BindsToDataRecordOverload_SyncAndAsync()
        {
            object? asyncResult = null;
            await foreach (var x in Create().AsEnumerableAsync(r => r["Name"])) asyncResult = x;
            object? syncResult = null;
            foreach (var x in Create().AsEnumerable(r => r["Name"])) syncResult = x;
            await Assert.That(syncResult).IsEqualTo(System.DBNull.Value);
            await Assert.That(asyncResult).IsEqualTo(syncResult);
        }
    }
}
