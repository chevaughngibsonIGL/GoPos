namespace GoPos.Data;

using Microsoft.Data.Sqlite;

public class DbConnectionFactory
{
    private readonly string _dbPath;

    public DbConnectionFactory(string dbPath)
    {
        _dbPath = dbPath;
    }

    public SqliteConnection CreateConnection()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        var connection = new SqliteConnection(connectionString);
        connection.Open();

        // WAL mode: allows the settings app and the transaction app to
        // read/write concurrently without blocking each other.
        using var walCmd = connection.CreateCommand();
        walCmd.CommandText = "PRAGMA journal_mode=WAL;";
        walCmd.ExecuteNonQuery();

        // If a write collides with another writer, retry for up to 5s
        // instead of throwing SqliteException immediately.
        using var timeoutCmd = connection.CreateCommand();
        timeoutCmd.CommandText = "PRAGMA busy_timeout=5000;";
        timeoutCmd.ExecuteNonQuery();

        return connection;
    }
}