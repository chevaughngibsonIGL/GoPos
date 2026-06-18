namespace GoPos.Data;

using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Thread-safe singleton that owns the shared SQLite connection and bootstraps the database schema.
/// Call <see cref="Configure"/> once at application startup before the first access to
/// <see cref="Instance"/> to override the default database path and/or supply a logger factory.
/// </summary>
public sealed class AppStorage
{
    // ── static configuration ──────────────────────────────────────────────────

    private static AppStorage? _instance;
    private static readonly object _padlock = new();
    private static string? _configuredDbPath;
    private static ILoggerFactory _loggerFactory = NullLoggerFactory.Instance;

    /// <summary>
    /// Optionally override the database path and/or inject a logger factory.
    /// Must be called before the first access to <see cref="Instance"/>.
    /// </summary>
    public static void Configure(string? dbPath = null, ILoggerFactory? loggerFactory = null)
    {
        _configuredDbPath = dbPath;
        if (loggerFactory != null)
            _loggerFactory = loggerFactory;
    }

    /// <summary>Exposes the active logger factory so ORM classes can create their own loggers.</summary>
    public static ILoggerFactory LoggerFactory => _loggerFactory;

    public static AppStorage Instance
    {
        get
        {
            lock (_padlock)
                return _instance ??= new AppStorage();
        }
    }

    // ── instance ──────────────────────────────────────────────────────────────

    private readonly string _dbPath;
    private readonly ILogger<AppStorage> _log;
    private SqliteConnection? _conn;
    private readonly object _connLock = new();
    

    private AppStorage()
    {
        _log = _loggerFactory.CreateLogger<AppStorage>();
        _dbPath = _configuredDbPath ?? ResolveDefaultDbPath();
        InitializeDatabase();
    }

    private static string ResolveDefaultDbPath()
    {
        var asm = Assembly.GetEntryAssembly() ?? Assembly.GetCallingAssembly();
        string company = "Interlinc";
        string product  = "GoPos";

        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            company,
            product);

        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "AppStorage.db");
    }

    private void InitializeDatabase()
    {
        try
        {
            var conn = Connection();
            ApplyPragmas(conn);

        

            // Bootstrap every ORM-managed table
            CreateTable(new MerchantSettings(this));
            CreateTable(new PluConfig(this));
            CreateTable(new StoreConfig(this));
            CreateTable(new UserSession(this));
            CreateTable(new Carriers(this));
            CreateTable(new Denoms(this));

            // Migration: add columns introduced in schema v2 (PluConfig simplification)
            MigratePluConfig(conn);

            // Migration: CarrierID must be unique so Denoms FK is valid.
            // CREATE UNIQUE INDEX IF NOT EXISTS is idempotent — safe on every startup.
            using (var mig = conn.CreateCommand())
            {
                mig.CommandText =
                    "CREATE UNIQUE INDEX IF NOT EXISTS idx_carriers_carrier_id ON Carriers (CarrierID);";
                mig.ExecuteNonQuery();
            }

            // AppConfig table used by ConfigRepository (key-value store)
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS AppConfig (
                    Key             TEXT PRIMARY KEY NOT NULL,
                    Value           TEXT NOT NULL,
                    LastModifiedUtc TEXT NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();

            _log.LogInformation("AppStorage initialised at {DbPath}", _dbPath);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "AppStorage initialisation failed");
            throw;
        }
    }

    private static void MigratePluConfig(SqliteConnection conn)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(PluConfig);";
            using var r = pragma.ExecuteReader();
            while (r.Read()) columns.Add(r["name"].ToString()!);
        }

        if (!columns.Contains("ProductName"))
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "ALTER TABLE PluConfig ADD COLUMN ProductName TEXT NOT NULL DEFAULT '';";
            cmd.ExecuteNonQuery();
        }

        if (!columns.Contains("IGLProductId"))
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "ALTER TABLE PluConfig ADD COLUMN IGLProductId TEXT NOT NULL DEFAULT '';";
            cmd.ExecuteNonQuery();

            if (columns.Contains("ProductType"))
            {
                using var copy = conn.CreateCommand();
                copy.CommandText = "UPDATE PluConfig SET IGLProductId = ProductType;";
                copy.ExecuteNonQuery();
            }
        }
    }

    private static void ApplyPragmas(SqliteConnection conn)
    {
        using var wal = conn.CreateCommand();
        wal.CommandText = "PRAGMA journal_mode=WAL;";
        wal.ExecuteNonQuery();

        // Retry writes for up to 5 s when another process holds a lock
        using var timeout = conn.CreateCommand();
        timeout.CommandText = "PRAGMA busy_timeout=5000;";
        timeout.ExecuteNonQuery();

        using var fk = conn.CreateCommand();
        fk.CommandText = "PRAGMA foreign_keys=ON;";
        fk.ExecuteNonQuery();
    }

    // ── connection management ─────────────────────────────────────────────────

    /// <summary>Returns the long-lived shared connection, reopening it if it was closed.</summary>
    public SqliteConnection Connection()
    {
        lock (_connLock)
        {
            if (_conn == null || _conn.State != ConnectionState.Open)
            {
                _conn?.Dispose();
                var cs = new SqliteConnectionStringBuilder
                {
                    DataSource = _dbPath,
                    Mode       = SqliteOpenMode.ReadWriteCreate,
                    Cache      = SqliteCacheMode.Shared
                }.ToString();
                _conn = new SqliteConnection(cs);
                _conn.Open();
            }
            return _conn;
        }
    }

    /// <summary>Backward-compatible alias for <see cref="Connection"/>.</summary>
    public SqliteConnection connection() => Connection();

    // ── schema helpers ────────────────────────────────────────────────────────

    public void CreateTable(IAppStorageORM obj)
    {
        var sql = new StringBuilder($"CREATE TABLE IF NOT EXISTS {obj.TableName()} (");
        var fields = obj.Fields();
        int i = 0;
        foreach (var (col, def) in fields)
        {
            sql.Append($"{col} {def}");
            sql.Append(++i < fields.Count ? ", " : ")");
        }

        try
        {
            using var cmd = Connection().CreateCommand();
            cmd.CommandText = sql.ToString();
            cmd.ExecuteNonQuery();
        }
        catch (SqliteException ex)
        {
            _log.LogError(ex, "CreateTable failed for {Table}", obj.TableName());
        }
    }

    // ── data helpers ──────────────────────────────────────────────────────────

    /// <summary>Inserts a row. Keys in <paramref name="data"/> must match column names in <see cref="IAppStorageORM.Fields"/>.</summary>
    public void InsertQuery(IAppStorageORM obj, Dictionary<string, string> data)
    {
        var cols   = string.Join(", ", data.Keys);
        var parms  = string.Join(", ", data.Keys.Select(k => "@" + k));

        try
        {
            using var cmd = Connection().CreateCommand();
            cmd.CommandText = $"INSERT INTO {obj.TableName()} ({cols}) VALUES ({parms})";

            var fields = obj.Fields();
            foreach (var (col, val) in data)
            {
                if (fields.TryGetValue(col, out var typeDef))
                {
                    var typeName = typeDef.Split(' ')[0];
                    if (typeName.Equals("integer", StringComparison.OrdinalIgnoreCase))
                    {
                        cmd.Parameters.AddWithValue("@" + col, Convert.ToInt64(val));
                        continue;
                    }
                    if (typeName.Equals("real", StringComparison.OrdinalIgnoreCase))
                    {
                        cmd.Parameters.AddWithValue("@" + col, Convert.ToDouble(val));
                        continue;
                    }
                }
                cmd.Parameters.AddWithValue("@" + col, val);
            }

            cmd.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "InsertQuery failed for {Table}", obj.TableName());
        }
    }

    /// <summary>Backward-compatible alias for <see cref="InsertQuery"/>.</summary>
    public void insertQuery(IAppStorageORM obj, Dictionary<string, string> data) => InsertQuery(obj, data);

    public void EmptyTable(IAppStorageORM obj)
    {
        try
        {
            using var cmd = Connection().CreateCommand();
            cmd.CommandText = $"DELETE FROM {obj.TableName()}";
            cmd.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "EmptyTable failed for {Table}", obj.TableName());
        }
    }

    /// <summary>
    /// Executes a raw SQL query and returns a reader.
    /// The caller is responsible for disposing the returned <see cref="SqliteDataReader"/>.
    /// </summary>
    public SqliteDataReader? RawQuery(string query)
    {
        try
        {
            // Command is intentionally not disposed here so the reader stays usable.
            var cmd = Connection().CreateCommand();
            cmd.CommandText = query;
            return cmd.ExecuteReader();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "RawQuery failed");
            return null;
        }
    }

    /// <summary>
    /// Executes a parameterised raw query and returns a reader.
    /// The caller is responsible for disposing the returned <see cref="SqliteDataReader"/>.
    /// </summary>
    public SqliteDataReader? RawQueryWithParams(string query, Dictionary<string, string> queryParams)
    {
        try
        {
            var cmd = Connection().CreateCommand();
            cmd.CommandText = query;
            foreach (var (key, val) in queryParams)
                cmd.Parameters.AddWithValue(key, val);
            return cmd.ExecuteReader();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "RawQueryWithParams failed");
            return null;
        }
    }

    public string TableExistsQuery(string tableName) =>
        $"SELECT name FROM sqlite_master WHERE type='table' AND name='{tableName}';";

    public string DbPath => _dbPath;
}