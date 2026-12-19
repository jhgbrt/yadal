using Microsoft.Data.Sqlite;

namespace Net.Code.ADONet.Playground;

/// <summary>Copies a validated SQLite file into the playground's temporary filesystem.</summary>
internal static class BrowserDatabaseImport
{
    public const long MaxBytes = 100L * 1024 * 1024;
    public const string DatabasePath = "/finance.db";

    public static async Task CopyAsync(Stream source, string destination, CancellationToken cancellationToken = default)
    {
        var candidate = destination + ".candidate";
        try
        {
            await using (var file = new FileStream(candidate, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    total += read;
                    if (total > MaxBytes) throw new InvalidDataException("The file exceeds the 100 MiB limit.");
                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }

            var settings = new SqliteConnectionStringBuilder { DataSource = candidate, Mode = SqliteOpenMode.ReadOnly, Pooling = false };
            using (var connection = new SqliteConnection(settings.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "PRAGMA integrity_check";
                if (!string.Equals(command.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
                    throw new InvalidDataException("SQLite integrity check failed.");
            }

            File.Move(candidate, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(candidate)) File.Delete(candidate);
        }
    }
}
