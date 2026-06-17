namespace GoPos.Data;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class MerchantSettings : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<MerchantSettings>();

    private const string TableNameConst   = "MerchantSettings";
    private const string C_ID             = "ID";
    private const string C_MERCHANT_ID    = "MerchantID";
    private const string C_TERMINAL_ID    = "TerminalID";
    private const string C_TERMINAL_NAME  = "TerminalName";
    private const string C_TERMINAL_PASS  = "TerminalPassword";

    public MerchantSettings()                    => _appStorage = AppStorage.Instance;
    public MerchantSettings(AppStorage instance) => _appStorage = instance;

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,            "integer PRIMARY KEY" },
        { C_MERCHANT_ID,   "text NOT NULL" },
        { C_TERMINAL_ID,   "text NOT NULL" },
        { C_TERMINAL_NAME, "text NULL" },
        { C_TERMINAL_PASS, "text NOT NULL" },
    };

    public override void SaveSettings()
    {
        if (MerchantID == null || TerminalID == null || TerminalPassword == null)
            return;

        var protectedPassword = DataSecurity.ProtectData(TerminalPassword);
        if (protectedPassword == null)
        {
            Log.LogError("[MerchantSettings] Failed to encrypt TerminalPassword — save aborted");
            return;
        }

        var data = new Dictionary<string, string>
        {
            { C_MERCHANT_ID,   MerchantID },
            { C_TERMINAL_ID,   TerminalID },
            { C_TERMINAL_NAME, TerminalName ?? string.Empty },
            { C_TERMINAL_PASS, protectedPassword },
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
                MerchantID       = reader[C_MERCHANT_ID].ToString();
                TerminalID       = reader[C_TERMINAL_ID].ToString();
                TerminalName     = reader[C_TERMINAL_NAME].ToString();
                TerminalPassword = DataSecurity.UnprotectData(reader[C_TERMINAL_PASS].ToString() ?? string.Empty);
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[MerchantSettings] LoadSettings failed");
        }
    }

    public string? MerchantID       { get; set; }
    public string? TerminalID       { get; set; }
    public string? TerminalName     { get; set; }
    public string? TerminalPassword { get; set; }
}