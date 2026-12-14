In order to run the integration tests for the different database drivers, 
a database should be running of the corresponding type.

These are the drivers tested:

* Microsoft.Data.SqlClient (SQL Server)
* Microsoft.Data.Sqlite and System.Data.SQLite (SQLite)
* Oracle.ManagedDataAccess.Core (Oracle)
* MySql.Data (MySQL)
* Npgsql (PostgreSQL)
* <del>IBM.Data.DB2.Core</del> (should still be ok, but can't get DB2 container to work ATM)

For SQLite, no additional configuration should be necessary.

For the other databases, a script is provided that starts these databases as podman images
(see the start_databases.cmd script). This obviously requires Podman to be installed.

