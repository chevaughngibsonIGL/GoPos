namespace GoPos.Data.Services;


using GoPos.Data.Models;
using Microsoft.Data.Sqlite;

public class ConfigRepository : IConfigRepository
{
    private readonly DbConnectionFactory _connectionFactory;

    public ConfigRepository(DbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public string? GetValue(string key)
    {
        using var conn = _connectionFactory.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Value FROM AppConfig WHERE Key = @key;";
        cmd.Parameters.AddWithValue("@key", key);

        var result = cmd.ExecuteScalar();
        return result as string;
    }

    public void SetValue(string key, string value)
    {
        using var conn = _connectionFactory.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO AppConfig (Key, Value, LastModifiedUtc)
            VALUES (@key, @value, @now)
            ON CONFLICT(Key) DO UPDATE SET
                Value = @value,
                LastModifiedUtc = @now;
            """;
        cmd.Parameters.AddWithValue("@key", key);
        cmd.Parameters.AddWithValue("@value", value);
        cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("o"));
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<AppConfig> GetAll()
    {
        var results = new List<AppConfig>();
        using var conn = _connectionFactory.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Key, Value, LastModifiedUtc FROM AppConfig;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new AppConfig
            {
                Key = reader.GetString(0),
                Value = reader.GetString(1),
                LastModifiedUtc = DateTime.Parse(reader.GetString(2))
            });
        }
        return results;
    }
}