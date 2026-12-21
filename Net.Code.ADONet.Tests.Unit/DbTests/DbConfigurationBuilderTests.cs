using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;
using NSubstitute;

namespace Net.Code.ADONet.Tests.Unit.DbTests
{
    public class DbConfigurationBuilderTests
    {
        [Test]
        public void Default_PrepareCommand_DoesNothing()
        {
            var config = DbConfig.FromProviderName("unkown");
            var command = Substitute.For<IDbCommand>();
            config.PrepareCommand(command);
        }

        [Test]
        public void SqlServer_PrepareCommand_DoesNothing()
        {
            var config = DbConfig.FromProviderName("System.Data.SqlClient");
            var command = new SqlCommand();
            config.PrepareCommand(command);
        }

        [Test]
        public async Task Oracle_PrepareCommand_SetsBindByName()
        {
            var config = DbConfig.FromProviderName("Oracle.DataAccess.Client");
            var oracleCommand = new FakeOracleDbCommand();
            config.PrepareCommand(oracleCommand);
            await Assert.That(oracleCommand.BindByName).IsTrue();
        }

        [Test]
        public async Task Oracle_PrepareCommand_CommandWithoutBindByName_Throws()
        {
            var config = DbConfig.FromProviderName("Oracle.ManagedDataAccess.Client");
            await Assert.That(() => config.PrepareCommand(new SqlCommand())).ThrowsExactly<System.InvalidOperationException>();
        }

        [Test]
        public async Task OracleManaged_PrepareCommand_SetsBindByName()
        {
            var config = DbConfig.FromProviderName("Oracle.ManagedDataAccess.Client");
            var oracleCommand = new FakeOracleDbCommand();
            config.PrepareCommand(oracleCommand);
            await Assert.That(oracleCommand.BindByName).IsTrue();
        }

        [Test]
        public void GivenDb_WhenNoSpecificConfigure__AndExecuteIsCalled_UsesDefaultConfig()
        {
            var fakeConnection = new FakeConnection();
            var db = new Db(fakeConnection, DbConfig.Default);
            db.Execute("");
        }

        [Test]
        public async Task GivenDb_WhenOnPrepareIsConfigured__AndExecuteIsCalled_CommandIsPrepared()
        {
            var fakeConnection = new FakeConnection();
            var db = new Db(fakeConnection, new DbConfig(
                c => ((FakeCommand)c).Comment = "PREPARED",
                MappingConvention.Default)
                );
            db.Execute("");
            await Assert.That(fakeConnection.Commands.Single().Comment).IsEqualTo("PREPARED");
        }
    }
}
