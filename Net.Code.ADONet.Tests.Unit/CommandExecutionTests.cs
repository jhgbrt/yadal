using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Net.Code.ADONet.Tests.Unit
{
    public class CommandExecutionTests
    {
        [Test]
        public async Task AsDatatable_WhenCalled_ReturnsResults()
        {
            var command = PrepareCommand();

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            command.SetResultSet(Person.GetSingleResultSet());

            var result = commandBuilder.AsDataTable();

            await Person.VerifyDataTable(result);
        }

        [Test]
        public async Task Single_WhenCalled_ReturnsSingleItem()
        {
            var command = PrepareCommand();

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            command.SetResultSet(Person.GetSingleResultSet());

            var result = commandBuilder.Single<Person>();

            await Person.VerifyResult(result);
        }
        [Test]
        public async Task SingleAsync_WhenCalled_ReturnsSingleItem()
        {
            var command = PrepareCommand();

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            command.SetResultSet(Person.GetSingleResultSet());

            var result = await commandBuilder.SingleAsync<Person>();

            await Person.VerifyResult(result);
        }

        [Test]
        public async Task AsEnumerableWithSelector_WhenCalled_ReturnsResults()
        {
            var command = PrepareCommand();

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            command.SetResultSet(Person.GetSingleResultSet());

            var result = commandBuilder.AsEnumerable(Person.From).ToList();

            await Person.VerifySingleResultSet(result);
        }
        [Test]
        public async Task AsEnumerableGeneric_WhenCalled_ReturnsResults()
        {
            var command = PrepareCommand();

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            command.SetResultSet(Person.GetSingleResultSet());

            var result = commandBuilder.AsEnumerable<Person>().ToList();

            await Person.VerifySingleResultSet(result);
        }

        [Test]
        public async Task AsScalar_WhenCalled_ReturnsScalarValue()
        {
            var command = PrepareCommand();
            command.SetScalarValue(1);

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsScalar<int>();

            await Assert.That(result).IsEqualTo(1);
        }

        [Test]
        public async Task AsScalarObject_WhenCalled_ReturnsScalarValue()
        {
            var command = PrepareCommand();
            command.SetScalarValue(1);

            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsScalar<object>();

            await Assert.That(result).IsEqualTo(1);
        }

        [Test]
        public async Task AsNonQuery_WhenCalled_ReturnsNonQueryResult()
        {
            var command = PrepareCommand();
            command.SetNonQueryResult(1);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsNonQuery();

            await Assert.That(result).IsEqualTo(1);
        }

        [Test]
        public async Task AsMultiResultSetGeneric_WhenCalled_ReturnsMultipleResultSets()
        {
            var command = PrepareCommand();

            var data = Person.GetMultiResultSet();

            command.SetMultiResultSet(data);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsMultiResultSet<Person, Person>();

            await Person.VerifyMultiResultSet(result.Item1, result.Item2);
        }
        [Test]
        public async Task AsMultiResultSetGeneric3_WhenCalled_ReturnsMultipleResultSets()
        {
            var command = PrepareCommand();

            var data = Person.GetMultiResultSet();

            command.SetMultiResultSet(data);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsMultiResultSet<Person, Person, Person>();

            await Person.VerifyMultiResultSet(result.Item1, result.Item2, result.Item3);
        }
        [Test]
        public async Task AsMultiResultSetGeneric4_WhenCalled_ReturnsMultipleResultSets()
        {
            var command = PrepareCommand();

            var data = Person.GetMultiResultSet();

            command.SetMultiResultSet(data);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsMultiResultSet<Person, Person, Person, Person>();

            await Person.VerifyMultiResultSet(result.Item1, result.Item2, result.Item3, result.Item4);
        }
        [Test]
        public async Task AsMultiResultSetGeneric5_WhenCalled_ReturnsMultipleResultSets()
        {
            var command = PrepareCommand();

            var data = Person.GetMultiResultSet();

            command.SetMultiResultSet(data);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = commandBuilder.AsMultiResultSet<Person, Person, Person, Person, Person>();

            await Person.VerifyMultiResultSet(result.Item1, result.Item2, result.Item3, result.Item4, result.Item5);
        }

        [Test]
        public async Task AsEnumerableAsyncWithSelector_WhenCalledAndAwaited_ReturnsResultSet()
        {
            var command = PrepareCommand();
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);
            command.SetResultSet(Person.GetSingleResultSet());

            var result = new List<Person>();
            await foreach (var p in commandBuilder.AsEnumerableAsync(Person.From))
                result.Add(p);

            await Person.VerifySingleResultSet(result);
        }
        [Test]
        public async Task AsEnumerableAsyncForType_WhenCalledAndAwaited_ReturnsResultSet()
        {
            var command = PrepareCommand();
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);
            command.SetResultSet(Person.GetSingleResultSet());

            var result = new List<Person>();
            await foreach (var p in commandBuilder.AsEnumerableAsync<Person>())
                result.Add(p);

            await Person.VerifySingleResultSet(result);
        }

        [Test]
        public async Task AsScalarAsync_WhenCalledAndAwaited_ReturnsScalarValue()
        {
            var command = PrepareCommand();
            command.SetScalarValue(1);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = await commandBuilder.AsScalarAsync<int>();

            await Assert.That(result).IsEqualTo(1);
        }

        [Test]
        public async Task AsNonQueryAsync_WhenCalledAndAwaited_ReturnsNonQueryValue()
        {
            var command = PrepareCommand();
            command.SetNonQueryResult(1);
            var commandBuilder = new CommandBuilder(command, DbConfig.Default);

            var result = await commandBuilder.AsNonQueryAsync();

            await Assert.That(result).IsEqualTo(1);
        }

        private static FakeCommand PrepareCommand()
        {
            var command = new FakeCommand(new FakeConnection());
            return command;
        }
    }
}
