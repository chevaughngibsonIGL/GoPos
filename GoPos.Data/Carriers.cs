namespace GoPos.Data;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class Carriers : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<Carriers>();

    private const string TableNameConst = "Carriers";
    private const string C_ID           = "ID";
    private const string C_CARRIER_ID   = "CarrierID";
    private const string C_CARRIER_NAME = "CarrierName";

    public static string DbTableName => TableNameConst;

    public Carriers()                    => _appStorage = AppStorage.Instance;
    public Carriers(AppStorage instance) => _appStorage = instance;

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,           "integer PRIMARY KEY" },
        { C_CARRIER_ID,   "text NOT NULL UNIQUE" },
        { C_CARRIER_NAME, "text NOT NULL UNIQUE" },
    };

    public override void SaveSettings()
    {
        if (CarrierID == null || CarrierName == null) return;

        var data = new Dictionary<string, string>
        {
            { C_CARRIER_ID,   CarrierID },
            { C_CARRIER_NAME, CarrierName },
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
            {
                CarrierID   = reader[C_CARRIER_ID].ToString();
                CarrierName = reader[C_CARRIER_NAME].ToString();
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Carriers] LoadSettings failed");
        }
    }

    /// <summary>Returns all carriers stored in the database.</summary>
    public List<(string CarrierId, string CarrierName)> GetAll()
    {
        var results = new List<(string, string)>();
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText = $"SELECT {C_CARRIER_ID}, {C_CARRIER_NAME} FROM {TableName()} ORDER BY {C_CARRIER_NAME};";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                results.Add((reader[C_CARRIER_ID].ToString()!, reader[C_CARRIER_NAME].ToString()!));
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Carriers] GetAll failed");
        }
        return results;
    }

    public string? CarrierID   { get; set; }
    public string? CarrierName { get; set; }
}
