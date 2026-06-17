namespace GoPos.Data;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class Denoms : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<Denoms>();

    private const string TableNameConst      = "Denoms";
    private const string C_ID               = "ID";
    private const string C_DENOM_ID         = "DenomID";
    private const string C_CARRIER_ID       = "CarrierID";
    private const string C_CARRIER_NAME     = "CarrierName";   // used for Carriers JOIN queries only
    private const string C_AMOUNT           = "Amount";
    private const string C_PRODUCT_ID       = "ProductID";
    private const string C_TAX_INCLUDED     = "TaxIncluded";
    private const string C_STATUS           = "Status";
    private const string C_DESCRIPTION      = "Description";
    private const string C_ACTIVATION_PERIOD = "ActivationPeriod";

    public Denoms()                    => _appStorage = AppStorage.Instance;
    public Denoms(AppStorage instance) => _appStorage = instance;

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,               "integer PRIMARY KEY" },
        { C_DENOM_ID,         "text NOT NULL UNIQUE" },
        { C_CARRIER_ID,       "text NOT NULL" },
        { C_AMOUNT,           "real" },
        { C_PRODUCT_ID,       "text NOT NULL" },
        { C_TAX_INCLUDED,     "text NOT NULL" },
        { C_STATUS,           "text NOT NULL" },
        { C_DESCRIPTION,      "text" },
        { C_ACTIVATION_PERIOD,"integer" },
        // Foreign key — must be last in the dict
        { $"FOREIGN KEY ({C_CARRIER_ID})", $"REFERENCES {Carriers.DbTableName} ({C_CARRIER_ID})" },
    };

    public override void SaveSettings()
    {
        if (DenomID == null || Amount == null || CarrierID == null) return;

        var data = new Dictionary<string, string>
        {
            { C_DENOM_ID,          DenomID },
            { C_CARRIER_ID,        CarrierID },
            { C_AMOUNT,            Amount.ToString()! },
            { C_PRODUCT_ID,        ProductID ?? string.Empty },
            { C_TAX_INCLUDED,      TaxIncluded ?? string.Empty },
            { C_STATUS,            Status ?? string.Empty },
            { C_DESCRIPTION,       Description ?? string.Empty },
            { C_ACTIVATION_PERIOD, ActivationPeriod.ToString() },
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
                ReadRow(reader);
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Denoms] LoadSettings failed");
        }
    }

    // ── query helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Finds the first active denomination matching the given carrier (by name via JOIN),
    /// product ID, and amount, and populates the current instance's properties.
    /// </summary>
    public void FindByCarrierAndProduct(string carrierName, string productId, decimal amount)
    {
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText =
                $"SELECT d.* FROM {TableName()} d " +
                $"INNER JOIN {Carriers.DbTableName} c ON c.{C_CARRIER_ID} = d.{C_CARRIER_ID} " +
                $"WHERE d.{C_STATUS} = @status AND c.{C_CARRIER_NAME} = @carrier " +
                $"  AND d.{C_PRODUCT_ID} = @product AND d.{C_AMOUNT} = @amount " +
                $"ORDER BY d.{C_ID} ASC LIMIT 1";

            cmd.Parameters.AddWithValue("@status",  "A");
            cmd.Parameters.AddWithValue("@carrier", carrierName);
            cmd.Parameters.AddWithValue("@product", productId);
            cmd.Parameters.AddWithValue("@amount",  (double)amount);

            using var reader = cmd.ExecuteReader();
            if (reader.Read()) ReadRow(reader);
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Denoms] FindByCarrierAndProduct failed");
        }
    }

    /// <summary>
    /// Returns all active denomination amounts for the given carrier ID and product ID,
    /// sorted ascending. Pass the IDs from your configuration or from the Carriers table.
    /// </summary>
    public List<string> GetDenomsByCarrierAndProduct(string carrierId, string productId)
    {
        var results = new List<string>();
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText =
                $"SELECT {C_AMOUNT} FROM {TableName()} " +
                $"WHERE {C_STATUS} = @status AND {C_PRODUCT_ID} = @pid AND {C_CARRIER_ID} = @cid " +
                $"ORDER BY {C_AMOUNT} ASC";
            cmd.Parameters.AddWithValue("@status", "A");
            cmd.Parameters.AddWithValue("@pid",    productId);
            cmd.Parameters.AddWithValue("@cid",    carrierId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                results.Add(decimal.Parse(reader[C_AMOUNT].ToString()!).ToString("####.00"));
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Denoms] GetDenomsByCarrierAndProduct failed");
        }
        return results;
    }

    /// <summary>
    /// Upserts carrier and denomination rows from a list of sync objects.
    /// Each <see cref="DenomSyncItem"/> must supply all required fields.
    /// </summary>
    public void SyncDenoms(IEnumerable<DenomSyncItem> items)
    {
        try
        {
            using var trn = _appStorage.Connection().BeginTransaction();
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.Transaction = trn;

            foreach (var item in items)
            {
                // Upsert into Carriers first
                cmd.CommandText =
                    $"INSERT INTO {Carriers.DbTableName} ({C_CARRIER_ID}, {C_CARRIER_NAME}) VALUES (@cid, @cname) " +
                    $"ON CONFLICT({C_CARRIER_ID}) DO UPDATE SET {C_CARRIER_NAME} = @cname";
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@cid",   item.CarrierId);
                cmd.Parameters.AddWithValue("@cname", item.CarrierName);
                cmd.ExecuteNonQuery();

                // Upsert into Denoms
                cmd.CommandText =
                    $"INSERT INTO {TableName()} ({C_DENOM_ID},{C_CARRIER_ID},{C_PRODUCT_ID},{C_AMOUNT}," +
                    $"{C_TAX_INCLUDED},{C_STATUS},{C_DESCRIPTION},{C_ACTIVATION_PERIOD}) " +
                    "VALUES (@did,@cid,@pid,@amount,@tax,@status,@desc,@act) " +
                    $"ON CONFLICT({C_DENOM_ID}) DO UPDATE SET " +
                    $"{C_CARRIER_ID}=@cid, {C_PRODUCT_ID}=@pid, {C_AMOUNT}=@amount, " +
                    $"{C_TAX_INCLUDED}=@tax, {C_STATUS}=@status, {C_DESCRIPTION}=@desc, {C_ACTIVATION_PERIOD}=@act";
                cmd.Parameters.Clear();
                cmd.Parameters.AddWithValue("@did",    item.DenomId);
                cmd.Parameters.AddWithValue("@cid",    item.CarrierId);
                cmd.Parameters.AddWithValue("@pid",    item.ProductId);
                cmd.Parameters.AddWithValue("@amount", (double)item.Amount);
                cmd.Parameters.AddWithValue("@tax",    item.TaxIncluded);
                cmd.Parameters.AddWithValue("@status", item.Status);
                cmd.Parameters.AddWithValue("@desc",   item.Description ?? string.Empty);
                cmd.Parameters.AddWithValue("@act",    item.ActivationPeriod);
                cmd.ExecuteNonQuery();
            }

            trn.Commit();
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[Denoms] SyncDenoms failed");
        }
    }

    // ── private helpers ───────────────────────────────────────────────────────

    private void ReadRow(SqliteDataReader reader)
    {
        DenomID          = reader[C_DENOM_ID].ToString();
        CarrierID        = reader[C_CARRIER_ID].ToString();
        ProductID        = reader[C_PRODUCT_ID].ToString();
        TaxIncluded      = reader[C_TAX_INCLUDED].ToString();
        Status           = reader[C_STATUS].ToString();
        Description      = reader[C_DESCRIPTION].ToString();
        Amount           = decimal.TryParse(reader[C_AMOUNT].ToString(), out var a) ? a : null;
        ActivationPeriod = int.TryParse(reader[C_ACTIVATION_PERIOD].ToString(), out var ap) ? ap : 0;
    }

    // ── properties ────────────────────────────────────────────────────────────

    public string?  DenomID          { get; set; }
    public string?  CarrierID        { get; set; }
    public decimal? Amount           { get; set; }
    public string?  ProductID        { get; set; }
    public string?  TaxIncluded      { get; set; }
    public string?  Status           { get; set; }
    public string?  Description      { get; set; }
    public int      ActivationPeriod { get; set; }
}

/// <summary>Data transfer object used when syncing denominations from an external source.</summary>
public class DenomSyncItem
{
    public string  DenomId          { get; init; } = string.Empty;
    public string  CarrierId        { get; init; } = string.Empty;
    public string  CarrierName      { get; init; } = string.Empty;
    public string  ProductId        { get; init; } = string.Empty;
    public decimal Amount           { get; init; }
    public string  TaxIncluded      { get; init; } = string.Empty;
    public string  Status           { get; init; } = string.Empty;
    public string? Description      { get; init; }
    public int     ActivationPeriod { get; init; }
}
