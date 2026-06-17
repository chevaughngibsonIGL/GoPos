namespace GoPos.Data;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class UserSession : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<UserSession>();

    private const string TableNameConst   = "UserSession";
    private const string C_ID            = "ID";
    private const string C_USERNAME      = "Username";
    private const string C_IS_LOGGED_IN  = "IsLoggedIn";
    private const string C_DATE_CREATED  = "DateCreated";
    private const string C_DATE_MODIFIED = "DateModified";

    private const int SessionTimeoutMinutes = 30;

    public UserSession()                    => _appStorage = AppStorage.Instance;
    public UserSession(AppStorage instance) => _appStorage = instance;

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,            "integer PRIMARY KEY" },
        { C_USERNAME,      "text NOT NULL UNIQUE" },
        { C_IS_LOGGED_IN,  "integer" },
        { C_DATE_CREATED,  "text NOT NULL" },
        { C_DATE_MODIFIED, "text NOT NULL" },
    };

    public override void SaveSettings()
    {
        if (Username == null || DateCreated == null || DateModified == null)
            return;

        var data = new Dictionary<string, string>
        {
            { C_USERNAME,      Username },
            { C_IS_LOGGED_IN,  IsLoggedIn.ToString() },
            { C_DATE_CREATED,  DateCreated },
            { C_DATE_MODIFIED, DateModified },
        };

        _appStorage.EmptyTable(this);
        _appStorage.InsertQuery(this, data);
    }

    public override void LoadSettings()
    {
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText = _appStorage.TableExistsQuery(TableName());
            if (cmd.ExecuteScalar() == null) return;

            cmd.CommandText = $"SELECT * FROM {TableName()} ORDER BY {C_ID} DESC LIMIT 1;";
            using var reader = cmd.ExecuteReader();
            if (reader.Read())
                Username = reader[C_USERNAME].ToString();
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[UserSession] LoadSettings failed");
        }
    }

    // ── session management ────────────────────────────────────────────────────

    public bool IsSessionValid(string username)
    {
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText = $"SELECT * FROM {TableName()} WHERE {C_USERNAME} = @user";
            cmd.Parameters.AddWithValue("@user", username);

            using var reader = cmd.ExecuteReader();
            if (!reader.HasRows) return false;

            while (reader.Read())
            {
                bool isLoggedIn   = Convert.ToBoolean(reader[C_IS_LOGGED_IN]);
                var  dateModified = DateTime.Parse(reader[C_DATE_MODIFIED].ToString()!);
                var  sessionAge   = DateTime.UtcNow - dateModified;
                int  ageMinutes   = (int)sessionAge.TotalMinutes;

                if (!isLoggedIn || ageMinutes >= SessionTimeoutMinutes)
                {
                    // Session expired — purge it
                    using var del = _appStorage.Connection().CreateCommand();
                    del.CommandText = $"DELETE FROM {TableName()} WHERE {C_USERNAME} = @user";
                    del.Parameters.AddWithValue("@user", username);
                    del.ExecuteNonQuery();
                    return false;
                }

                return true;
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[UserSession] IsSessionValid failed for {User}", username);
        }

        return false;
    }

    public string? GetLoggedInUser()
    {
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText =
                $"SELECT {C_USERNAME} FROM {TableName()} " +
                $"WHERE {C_IS_LOGGED_IN} = 1 ORDER BY {C_DATE_MODIFIED} DESC LIMIT 1";
            return cmd.ExecuteScalar()?.ToString();
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[UserSession] GetLoggedInUser failed");
            return null;
        }
    }

    public void UpdateSession(string username, bool isLoggedIn)
    {
        var now = DateTime.UtcNow.ToString("o");

        if (IsSessionValid(username))
        {
            try
            {
                using var cmd = _appStorage.Connection().CreateCommand();
                cmd.CommandText =
                    $"UPDATE {TableName()} SET {C_DATE_MODIFIED} = @now, {C_IS_LOGGED_IN} = @status " +
                    $"WHERE {C_USERNAME} = @user";
                cmd.Parameters.AddWithValue("@now",    now);
                cmd.Parameters.AddWithValue("@status", Convert.ToInt32(isLoggedIn));
                cmd.Parameters.AddWithValue("@user",   username);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Log.LogError(ex, "[UserSession] UpdateSession (update) failed for {User}", username);
            }
        }
        else
        {
            try
            {
                using var cmd = _appStorage.Connection().CreateCommand();
                cmd.CommandText =
                    $"INSERT INTO {TableName()} ({C_USERNAME}, {C_IS_LOGGED_IN}, {C_DATE_CREATED}, {C_DATE_MODIFIED}) " +
                    "VALUES (@user, @status, @created, @modified)";
                cmd.Parameters.AddWithValue("@user",     username);
                cmd.Parameters.AddWithValue("@status",   Convert.ToInt32(isLoggedIn));
                cmd.Parameters.AddWithValue("@created",  now);
                cmd.Parameters.AddWithValue("@modified", now);
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Log.LogError(ex, "[UserSession] UpdateSession (insert) failed for {User}", username);
            }
        }
    }

    // ── properties ────────────────────────────────────────────────────────────

    public int     ID           { get; set; }
    public string? Username     { get; set; }
    public int     IsLoggedIn   { get; set; }
    public string? DateCreated  { get; set; }
    public string? DateModified { get; set; }
}
