using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Text;
using Microsoft.Data.SqlClient;
using Net.Code.ADONet.Extensions.SqlClient;
using NSubstitute;

namespace Net.Code.ADONet.Tests.Unit
{
    public record R
    {
        public int Id { get; set; }
    }

    public class CommandBuilderTests
    {
        private string DefaultCreatePersonTable(Func<string, string> s) =>
            $"FOO {nameof(R)} (" +
            $"   {s(nameof(R))} int not null, " +
            ");";


        [Test]
        public void Test()
        {
            var config = DbConfig.FromProviderName("SqLite");

            var s = DefaultCreatePersonTable(s => s);
            Console.WriteLine(s);
        }


        [Test]
        public async Task CommandBuilder_WithParameterOfTypeString_Adds_Parameter()
        {
            var command = PrepareCommand();

            var b = new CommandBuilder(command, DbConfig.Default).WithParameter("name", "value");

            var result = (IDbDataParameter)b.Command.Parameters[0];

            await Assert.That(result.ParameterName).IsEqualTo("name");
            await Assert.That(result.Value).IsEqualTo("value");
        }

        [Test]
        public async Task CommandBuilder_WithParameterOfTypeString_WhenParameterExists_ChangesValue()
        {
            var command = PrepareCommand();

            var b = new CommandBuilder(command, DbConfig.Default)
                .WithParameter("name", "value1")
                .WithParameter("name", "value2");

            var result = (IDbDataParameter)b.Command.Parameters[0];

            await Assert.That(result.ParameterName).IsEqualTo("name");
            await Assert.That(result.Value).IsEqualTo("value2");
        }

        [Test]
        public async Task CommandBuilder_WithParameterOfTypeGuid_Adds_Parameter()
        {
            var command = PrepareCommand();

            var newGuid = Guid.NewGuid();
            var b = new CommandBuilder(command, DbConfig.Default).WithParameter("name", newGuid);

            var result = (IDbDataParameter)b.Command.Parameters[0];

            await Assert.That(result.ParameterName).IsEqualTo("name");
            await Assert.That(result.Value).IsEqualTo(newGuid);
        }

        [Test]
        public async Task CommandBuilder_WithDbDataParameter_Adds_Parameters()
        {
            var command = PrepareCommand();
            var parameter = Substitute.For<DbParameter>();
            parameter.ParameterName.Returns("MyParameterName");
            parameter.Value.Returns("MyParameterValue");
            var b = new CommandBuilder(command, DbConfig.Default)
                .WithParameter(parameter);

            var parameters = b.Command.Parameters;

            IDbDataParameter param1 = (IDbDataParameter)parameters[0];
            await Assert.That(param1).IsNotNull();
            await Assert.That(param1.Value).IsEqualTo("MyParameterValue");
        }

        [Test]
        public async Task CommandBuilder_WithParametersAnonymous_Adds_Parameters()
        {
            var command = PrepareCommand();

            var b = new CommandBuilder(command, DbConfig.Default)
                .WithParameters(new
                {
                    Param1_Int32 = 0,
                    Param2_string = string.Empty,
                    Param3_DateTime = DateTime.MaxValue
                });

            var parameters = b.Command.Parameters;

            var param1 = parameters.OfType<IDbDataParameter>().FirstOrDefault(p => p.ParameterName == "Param1_Int32");
            await Assert.That(param1).IsNotNull();
            await Assert.That(param1.Value).IsEqualTo(0);

            var param2 = parameters.OfType<IDbDataParameter>().FirstOrDefault(p => p.ParameterName == "Param2_string");
            await Assert.That(param2).IsNotNull();
            await Assert.That(param2.Value).IsEqualTo(string.Empty);

            var param3 = parameters.OfType<IDbDataParameter>().FirstOrDefault(p => p.ParameterName == "Param3_DateTime");
            await Assert.That(param3).IsNotNull();
            await Assert.That(param3.Value).IsEqualTo(DateTime.MaxValue);
        }

        [Test]
        public async Task CommandBuilder_WithTimeout_SetsTimeout()
        {
            var command = PrepareCommand();
            var b = new CommandBuilder(command, DbConfig.Default);
            b.WithTimeout(TimeSpan.FromSeconds(123));
            await Assert.That(command.CommandTimeout).IsEqualTo(123);
        }

        [Test]
        public async Task WithParameter_utd()
        {
            var command = PrepareCommand();

            var b = new CommandBuilder(command, DbConfig.Default)
               .WithParameter("ParamName", new[] { new { ID = 123 } }, "dbo.udtname");

            var p = (SqlParameter)b.Command.Parameters[0];
            await Assert.That(p.ParameterName).IsEqualTo("ParamName");
            await Assert.That(p.Value is DataTable).IsTrue();
            await Assert.That(System.Data.DataTableExtensions.AsEnumerable((DataTable)p.Value).Single().Field<int>("ID") == 123).IsTrue();
            await Assert.That(p.TypeName).IsEqualTo("dbo.udtname");
            await Assert.That(p.SqlDbType).IsEqualTo(SqlDbType.Structured);
        }

        [Test]
        public async Task InTransaction_SetsTransactionOnCommand()
        {
            var command = PrepareCommand();

            var tx = Substitute.For<DbTransaction>();

            new CommandBuilder(command, DbConfig.Default).InTransaction(tx);

            await Assert.That(command.Transaction).IsEqualTo(tx);
        }

        private static DbCommand PrepareCommand()
        {
            var command = new FakeCommand(new FakeConnection());
            return command;
        }
    }
}
