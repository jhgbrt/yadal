using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Net.Code.ADONet.Playground;

namespace Net.Code.ADONet.Tests.Unit.Playground;

public sealed class BrowserDatabaseImportTests
{
    [Test]
    public async Task Valid_copy_is_queryable_and_invalid_replacement_preserves_it()
    {
        var directory = Directory.CreateTempSubdirectory("yadal-import-");
        try
        {
            var source = Path.Combine(directory.FullName, "source.db");
            var target = Path.Combine(directory.FullName, "opened.db");
            using (var db = new SqliteConnection($"Data Source={source};Pooling=False"))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "CREATE TABLE Items (Value TEXT); INSERT INTO Items VALUES ('hello')";
                cmd.ExecuteNonQuery();
            }
            await using (var file = File.OpenRead(source))
                await BrowserDatabaseImport.CopyAsync(file, target);

            await Assert.That(() => BrowserDatabaseImport.CopyAsync(new MemoryStream([1, 2, 3]), target)).Throws<Exception>();
            using var opened = new SqliteConnection($"Data Source={target};Mode=ReadOnly;Pooling=False");
            opened.Open();
            using var query = opened.CreateCommand();
            query.CommandText = "SELECT Value FROM Items";
            await Assert.That(query.ExecuteScalar()).IsEqualTo("hello");
            await Assert.That(File.Exists(target + ".candidate")).IsFalse();
        }
        finally { directory.Delete(recursive: true); }
    }
}
