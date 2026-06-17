namespace GoPos.Data;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CsvHelper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

public class PluConfig : IAppStorageORM
{
    private readonly AppStorage _appStorage;
    private ILogger Log => AppStorage.LoggerFactory.CreateLogger<PluConfig>();

    private const string TableNameConst  = "PluConfig";
    private const string C_ID           = "ID";
    private const string C_CARRIER_ID   = "CarrierID";
    private const string C_CARRIER_NAME = "CarrierName";
    private const string C_MERCHANT_ID  = "MerchantID";
    private const string C_PLU_CODE     = "PluCode";
    private const string C_AMOUNT       = "Amount";
    private const string C_PRODUCT_TYPE = "ProductType";

    private List<PluConfigProperties> _configs = new();

    public PluConfig()                    => _appStorage = AppStorage.Instance;
    public PluConfig(AppStorage instance) => _appStorage = instance;

    public PluConfig(PluConfigProperties config)
    {
        _appStorage = AppStorage.Instance;
        ID          = config.ID;
        CarrierID   = config.CarrierID;
        CarrierName = config.CarrierName;
        MerchantID  = config.MerchantID;
        PluCode     = config.PluCode;
        Amount      = config.Amount;
        ProductType = config.ProductType;
    }

    public override void Init() => _appStorage.CreateTable(this);

    public override string TableName() => TableNameConst;

    public override Dictionary<string, string> Fields() => new()
    {
        { C_ID,           "integer PRIMARY KEY" },
        { C_CARRIER_ID,   "text NOT NULL" },
        { C_CARRIER_NAME, "text NOT NULL" },
        { C_MERCHANT_ID,  "text NOT NULL" },
        { C_PLU_CODE,     "text NOT NULL" },
        { C_AMOUNT,       "real" },
        { C_PRODUCT_TYPE, "text NULL" },
    };

    public override void SaveSettings()
    {
        if (CarrierID == null || CarrierName == null || MerchantID == null || PluCode == null)
            return;

        var data = new Dictionary<string, string>
        {
            { C_CARRIER_ID,   CarrierID },
            { C_CARRIER_NAME, CarrierName },
            { C_MERCHANT_ID,  MerchantID },
            { C_PLU_CODE,     PluCode },
            { C_AMOUNT,       Amount?.ToString() ?? "0" },
            { C_PRODUCT_TYPE, ProductType ?? string.Empty },
        };

        _appStorage.InsertQuery(this, data);
    }

    public override void LoadSettings()
    {
        try
        {
            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText = _appStorage.TableExistsQuery(TableName());
            if (cmd.ExecuteScalar() == null) return;

            cmd.CommandText = $"SELECT * FROM {TableName()} ORDER BY {C_ID};";
            using var reader = cmd.ExecuteReader();

            if (reader.HasRows) _configs.Clear();

            while (reader.Read())
            {
                var raw = reader[C_AMOUNT].ToString();
                decimal? amt = string.IsNullOrEmpty(raw) ? null : decimal.Parse(raw);

                _configs.Add(new PluConfigProperties
                {
                    ID          = int.Parse(reader[C_ID].ToString() ?? "0"),
                    CarrierID   = reader[C_CARRIER_ID].ToString(),
                    CarrierName = reader[C_CARRIER_NAME].ToString(),
                    MerchantID  = reader[C_MERCHANT_ID].ToString(),
                    PluCode     = reader[C_PLU_CODE].ToString(),
                    Amount      = amt,
                    ProductType = reader[C_PRODUCT_TYPE].ToString(),
                });
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[PluConfig] LoadSettings failed");
        }
    }

    // ── CSV import / export ───────────────────────────────────────────────────

    public void ExportToCsv(string filename)
    {
        using var writer = new StreamWriter(filename);
        using var csv    = new CsvWriter(writer, CultureInfo.InvariantCulture);
        csv.WriteRecords(ConfigData);
    }

    public void ImportFromCsv(string filename, string merchantId)
    {
        using var reader = new StreamReader(filename);
        using var csv    = new CsvReader(reader, CultureInfo.InvariantCulture);

        // Materialise the lazy IEnumerable before the reader is disposed
        var records = csv.GetRecords<PluConfigProperties>().ToList();
        if (records.Count == 0)
            throw new ApplicationException("No records found in CSV file.");

        using var trn = _appStorage.Connection().BeginTransaction();
        try
        {
            _appStorage.EmptyTable(this);

            foreach (var r in records)
            {
                var data = new Dictionary<string, string>
                {
                    { C_ID,           r.ID.ToString() },
                    { C_CARRIER_ID,   r.CarrierID   ?? string.Empty },
                    { C_CARRIER_NAME, r.CarrierName ?? string.Empty },
                    { C_MERCHANT_ID,  merchantId },
                    { C_PLU_CODE,     r.PluCode     ?? string.Empty },
                    { C_AMOUNT,       r.Amount?.ToString() ?? "0" },
                    { C_PRODUCT_TYPE, r.ProductType ?? string.Empty },
                };
                _appStorage.InsertQuery(this, data);
            }

            trn.Commit();
        }
        catch (Exception ex)
        {
            trn.Rollback();
            throw new ApplicationException($"CSV import failed: {ex.Message}", ex);
        }
    }

    // ── query helpers ─────────────────────────────────────────────────────────

    /// <summary>
    /// Finds the first PLU entry for the given merchant, carrier name, and amount
    /// and populates the current instance's properties.
    /// </summary>
    public void FindByCarrierAmount(string carrierName, decimal amount)
    {
        try
        {
            var merchant = new MerchantSettings(_appStorage);
            merchant.LoadSettings();

            using var cmd = _appStorage.Connection().CreateCommand();
            cmd.CommandText =
                $"SELECT * FROM {TableName()} " +
                $"WHERE {C_MERCHANT_ID} = @merchant AND {C_CARRIER_NAME} = @carrier AND {C_AMOUNT} = @amount " +
                $"ORDER BY {C_ID} ASC LIMIT 1";

            cmd.Parameters.AddWithValue("@merchant", merchant.MerchantID ?? string.Empty);
            cmd.Parameters.AddWithValue("@carrier",  carrierName);
            cmd.Parameters.AddWithValue("@amount",   (double)amount);

            using var reader = cmd.ExecuteReader();
            if (reader.Read())
            {
                CarrierID   = reader[C_CARRIER_ID].ToString();
                CarrierName = reader[C_CARRIER_NAME].ToString();
                MerchantID  = reader[C_MERCHANT_ID].ToString();
                PluCode     = reader[C_PLU_CODE].ToString();
                ProductType = reader[C_PRODUCT_TYPE].ToString();
                var raw = reader[C_AMOUNT].ToString();
                Amount = string.IsNullOrEmpty(raw) ? null : decimal.Parse(raw);
            }
        }
        catch (Exception ex)
        {
            Log.LogError(ex, "[PluConfig] FindByCarrierAmount failed");
        }
    }

    // ── properties ────────────────────────────────────────────────────────────

    public List<PluConfigProperties> ConfigData
    {
        get => _configs;
        private set => _configs = value;
    }

    public int      ID          { get; set; }
    public string?  CarrierID   { get; set; }
    public string?  CarrierName { get; set; }
    public string?  MerchantID  { get; set; }
    public string?  PluCode     { get; set; }
    public decimal? Amount      { get; set; }
    public string?  ProductType { get; set; }
}
