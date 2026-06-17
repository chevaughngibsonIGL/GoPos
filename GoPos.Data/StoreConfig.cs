namespace GoPos.Data;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class StoreConfig : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<StoreConfig>();

    private const string TableNameConst          = "StoreConfig";
    private const string C_ID                    = "ID";
    private const string C_BRANCH_ID             = "BranchID";
    private const string C_BRANCH_NAME           = "BranchName";
    private const string C_LANE_NO               = "LaneNo";
    private const string C_PIN_PAD_TIMEOUT       = "PinPadTimeOut";
    private const string C_PIN_PAD_CONFIRM_PROMPT = "PinPadConfirmPrompt";
    private const string C_API_KEY               = "ApiKey";

    public StoreConfig()                    => _appStorage = AppStorage.Instance;
    public StoreConfig(AppStorage instance) => _appStorage = instance;

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,                     "integer PRIMARY KEY" },
        { C_BRANCH_ID,              "text NOT NULL" },
        { C_BRANCH_NAME,            "text NOT NULL" },
        { C_LANE_NO,                "text NOT NULL" },
        { C_PIN_PAD_TIMEOUT,        "integer NOT NULL" },
        { C_PIN_PAD_CONFIRM_PROMPT, "text NOT NULL" },
        { C_API_KEY,                "text NULL" },
    };

    public override void SaveSettings()
    {
        if (BranchID == null || BranchName == null || LaneNo == null)
            return;

        string? protectedApiKey = null;
        if (!string.IsNullOrEmpty(ApiKey))
        {
            protectedApiKey = DataSecurity.ProtectData(ApiKey);
            if (protectedApiKey == null)
            {
                Log.LogError("[StoreConfig] Failed to encrypt ApiKey — save aborted");
                return;
            }
        }

        var data = new Dictionary<string, string>
        {
            { C_BRANCH_ID,              BranchID },
            { C_BRANCH_NAME,            BranchName },
            { C_LANE_NO,                LaneNo },
            { C_PIN_PAD_TIMEOUT,        PinPadTimeOut.ToString() },
            { C_PIN_PAD_CONFIRM_PROMPT, PinPadConfirmPrompt.ToString() },
            { C_API_KEY,                protectedApiKey ?? string.Empty },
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
            while (reader.Read())
            {
                BranchID            = reader[C_BRANCH_ID].ToString();
                BranchName          = reader[C_BRANCH_NAME].ToString();
                LaneNo              = reader[C_LANE_NO].ToString();
                PinPadTimeOut       = int.Parse(reader[C_PIN_PAD_TIMEOUT].ToString() ?? "120");
                PinPadConfirmPrompt = bool.Parse(reader[C_PIN_PAD_CONFIRM_PROMPT].ToString() ?? "false");

                var rawApiKey = reader[C_API_KEY].ToString() ?? string.Empty;
                ApiKey = string.IsNullOrEmpty(rawApiKey)
                    ? string.Empty
                    : DataSecurity.UnprotectData(rawApiKey) ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[StoreConfig] LoadSettings failed");
        }
    }

    public string? BranchID            { get; set; }
    public string? BranchName          { get; set; }
    public string? LaneNo              { get; set; }
    public int     PinPadTimeOut       { get; set; } = 120;
    public bool    PinPadConfirmPrompt { get; set; } = true;
    public string? ApiKey              { get; set; }
}
