using System;
using System.Collections.Generic;

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Net.Code.ADONet;
using Net.Code.ADONet.Tests.Integration;
using Net.Code.ADONet.Tests.Integration.Databases;


// ReSharper disable UnusedMember.Local
// ReSharper disable InconsistentNaming
namespace IntegrationTests
{
    public static class DatabaseFixture
    {
        /// <summary>The tests that use a database run one at a time: they create and drop the same tables.</summary>
        public const string NotInParallelKey = "Database";
    }

    /// <summary>One per test class (TUnit's ClassDataSource, shared per class): creates the database of the target.</summary>
    /// <remarks>
    /// TUnit can create the fixtures of all classes up front and at the same time, and several classes share a
    /// database (SQLite): the database is created by the first test of the class (<see cref="EnsureCreated"/>), which
    /// runs one at a time with the other database tests.
    /// </remarks>
    public class DatabaseFixture<T> : IDisposable where T : IDatabaseImpl, new()
    {
        private bool _created;

        public DatabaseFixture()
        {
            Target = new T();
        }

        public void EnsureCreated()
        {
            if (_created) return;
            _created = true;

            var master = $"{Target.Name}Master";
#if DEBUG
            var logger = TestLogger.CreateLogger(Console.Out);
#else
            var logger = NullLogger.Instance;
#endif
            try
            {
                var masterDb = CreateDb(logger, master);

                foreach (var statement in Target.GetDropAndRecreateDdl())
                {
                    masterDb.Execute(statement);
                }

                var db = CreateDb(logger);
                foreach (var statement in Target.GetAfterInitSql())
                {
                    db.Execute(statement);
                }
            }
            catch (Exception e)
            {
                ConnectionFailureException = e;
                IsAvailable = false;
            }
        }
        public void Dispose()
        {

        }
        public bool IsAvailable { get; private set; }
        public T Target { get; private set; }
        public IDb CreateDb(ILogger logger)
        => CreateDb(logger, Target.Name);

        IReadOnlyDictionary<string, string>? connectionStrings;
        private IDb CreateDb(ILogger logger, string name)
        {
            if (IsAvailable && connectionStrings is not null)
            {
                var db = new Db(connectionStrings[name], Target.Config, Target.Factory, logger);
                return db;
            }
            else
            {
                var cs = Target.AlternateConnectionStrings ?? Configuration.ConnectionStrings;

                var db = new Db(
                        cs[name], Target.Config, Target.Factory, logger
                        );

                try
                {
                    db.Connect();
                }
                catch when (Target.AlternateConnectionStrings is not null)
                {
                    db.Dispose();
                    cs = Configuration.ConnectionStrings;
                    db = new Db(
                            cs[name], Target.Config, Target.Factory, logger
                            );
                }

                db.Connect();
                connectionStrings = cs;
                IsAvailable = true;
                return db;

            }

        }

        public Exception? ConnectionFailureException { get; private set; }
    }
}

