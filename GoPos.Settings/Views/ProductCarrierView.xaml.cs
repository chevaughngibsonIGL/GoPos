namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;

public partial class ProductCarrierView : UserControl
{
    public ProductCarrierView() => InitializeComponent();

    public void SetDeveloperMode(bool isDeveloper)
    {
        var vis = isDeveloper ? Visibility.Visible : Visibility.Collapsed;
        CarrierAddPanel.Visibility    = vis;
        CarrierDeletePanel.Visibility = vis;
        ProductAddPanel.Visibility    = vis;
        DeleteProductMapBtn.Visibility = vis;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
        => await LoadAllAsync();

    // ── Load ────────────────────────────────────────────────────────────────

    private async Task LoadAllAsync()
    {
        await LoadCarriersAsync();
        await LoadProductMapAsync();
    }
    

    private async Task LoadCarriersAsync()
    {
        var rows = await Task.Run(() =>
        {
            var list   = new List<CarrierRow>();
            var conn   = AppStorage.Instance.Connection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT CarrierID, CarrierName FROM Carriers ORDER BY CarrierName;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                list.Add(new CarrierRow
                {
                    CarrierId   = reader["CarrierID"].ToString()   ?? string.Empty,
                    CarrierName = reader["CarrierName"].ToString() ?? string.Empty,
                });
            return list;
        });

        CarrierGrid.ItemsSource = rows;
        RefreshCarrierDropdown(rows);
    }

    private async Task LoadProductMapAsync()
    {
        var rows = await Task.Run(() =>
        {
            var list = new List<ProductMapRow>();
            var conn = AppStorage.Instance.Connection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "SELECT PluCode, ProductName, CarrierName, IGLProductId, Amount " +
                "FROM PluConfig ORDER BY CarrierName, PluCode;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var rawAmt = reader["Amount"].ToString();
                list.Add(new ProductMapRow
                {
                    PluCode      = reader["PluCode"].ToString()      ?? string.Empty,
                    ProductName  = reader["ProductName"].ToString()  ?? string.Empty,
                    CarrierName  = reader["CarrierName"].ToString()  ?? string.Empty,
                    IGLProductId = reader["IGLProductId"].ToString() ?? string.Empty,
                    AmountDisplay = string.IsNullOrEmpty(rawAmt) ? "DTU" : rawAmt,
                });
            }
            return list;
        });

        ProductMapGrid.ItemsSource = rows;
    }

    private void RefreshCarrierDropdown(List<CarrierRow> carriers)
    {
        NewPluCarrier.Items.Clear();
        foreach (var c in carriers)
            NewPluCarrier.Items.Add(new ComboBoxItem { Content = c.CarrierName, Tag = c.CarrierId });

        if (NewPluCarrier.Items.Count > 0)
            NewPluCarrier.SelectedIndex = 0;
    }

    // ── USB Save ────────────────────────────────────────────────────────────

  

    // ── Carrier CRUD ─────────────────────────────────────────────────────────

    private async void AddCarrier_Click(object sender, RoutedEventArgs e)
    {
        var id   = NewCarrierId.Text.Trim();
        var name = NewCarrierName.Text.Trim();

        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            ShowStatus("Carrier ID and Name are required.", isError: true);
            return;
        }

        try
        {
            await Task.Run(() =>
            {
                var conn = AppStorage.Instance.Connection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    "INSERT INTO Carriers (CarrierID, CarrierName) VALUES (@id, @name) " +
                    "ON CONFLICT(CarrierName) DO UPDATE SET CarrierID = @id;";
                cmd.Parameters.AddWithValue("@id",   id);
                cmd.Parameters.AddWithValue("@name", name);
                cmd.ExecuteNonQuery();
            });

            NewCarrierId.Clear();
            NewCarrierName.Clear();
            await LoadCarriersAsync();
            ShowStatus($"Carrier '{name}' saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed: {ex.Message}", isError: true);
        }
    }

    private async void DeleteCarrier_Click(object sender, RoutedEventArgs e)
    {
        if (CarrierGrid.SelectedItem is not CarrierRow selected) return;

        var confirm = MessageBox.Show(
            $"Delete carrier '{selected.CarrierName}'?\n\nThis will also delete any product mappings for this carrier.",
            "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await Task.Run(() =>
            {
                var conn = AppStorage.Instance.Connection();
                using var trn = conn.BeginTransaction();
                try
                {
                    using var delPlu = conn.CreateCommand();
                    delPlu.CommandText = "DELETE FROM PluConfig WHERE CarrierName = @name;";
                    delPlu.Parameters.AddWithValue("@name", selected.CarrierName);
                    delPlu.ExecuteNonQuery();

                    using var delCarrier = conn.CreateCommand();
                    delCarrier.CommandText = "DELETE FROM Carriers WHERE CarrierName = @name;";
                    delCarrier.Parameters.AddWithValue("@name", selected.CarrierName);
                    delCarrier.ExecuteNonQuery();

                    trn.Commit();
                }
                catch
                {
                    trn.Rollback();
                    throw;
                }
            });

            await LoadCarriersAsync();
            await LoadProductMapAsync();
            ShowStatus($"Carrier '{selected.CarrierName}' deleted.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Delete failed: {ex.Message}", isError: true);
        }
    }

    // ── Product Map CRUD ──────────────────────────────────────────────────────

    private async void AddProductMap_Click(object sender, RoutedEventArgs e)
    {
        var plu         = NewPluCode.Text.Trim();
        var productName = NewProductName.Text.Trim();
        var iglPid      = NewIglPid.Text.Trim();
        var amtText     = NewAmount.Text.Trim();

        if (string.IsNullOrWhiteSpace(plu) || string.IsNullOrWhiteSpace(iglPid))
        {
            ShowStatus("PLU Code and IGL Product ID are required.", isError: true);
            return;
        }

        if (NewPluCarrier.SelectedItem is not ComboBoxItem selected)
        {
            ShowStatus("Select a carrier first. Add carriers in the Carriers section.", isError: true);
            return;
        }

        decimal? amount = null;
        if (!string.IsNullOrWhiteSpace(amtText))
        {
            if (!decimal.TryParse(amtText, out var parsed))
            {
                ShowStatus("Amount must be a valid number, or leave blank for DTU.", isError: true);
                return;
            }
            amount = parsed;
        }

        var carrierName = selected.Content?.ToString() ?? string.Empty;
        var carrierId   = selected.Tag?.ToString()     ?? string.Empty;

        try
        {
            var merchantId = await Task.Run(() =>
            {
                var ms = new MerchantSettings();
                ms.LoadSettings();
                return ms.MerchantID ?? string.Empty;
            });

            await Task.Run(() =>
            {
                var conn = AppStorage.Instance.Connection();
                using var trn = conn.BeginTransaction();
                try
                {
                    using var del = conn.CreateCommand();
                    del.CommandText = "DELETE FROM PluConfig WHERE PluCode = @plu;";
                    del.Parameters.AddWithValue("@plu", plu);
                    del.ExecuteNonQuery();

                    var sql = amount.HasValue
                        ? "INSERT INTO PluConfig (CarrierID, CarrierName, MerchantID, PluCode, ProductName, IGLProductId, Amount) " +
                          "VALUES (@cid, @cname, @mid, @plu, @pname, @iglpid, @amt);"
                        : "INSERT INTO PluConfig (CarrierID, CarrierName, MerchantID, PluCode, ProductName, IGLProductId) " +
                          "VALUES (@cid, @cname, @mid, @plu, @pname, @iglpid);";

                    using var ins = conn.CreateCommand();
                    ins.CommandText = sql;
                    ins.Parameters.AddWithValue("@cid",    carrierId);
                    ins.Parameters.AddWithValue("@cname",  carrierName);
                    ins.Parameters.AddWithValue("@mid",    merchantId);
                    ins.Parameters.AddWithValue("@plu",    plu);
                    ins.Parameters.AddWithValue("@pname",  productName.Length > 0 ? productName : carrierName);
                    ins.Parameters.AddWithValue("@iglpid", iglPid);
                    if (amount.HasValue)
                        ins.Parameters.AddWithValue("@amt", (double)amount.Value);
                    ins.ExecuteNonQuery();

                    trn.Commit();
                }
                catch
                {
                    trn.Rollback();
                    throw;
                }
            });

            NewPluCode.Clear();
            NewProductName.Clear();
            NewIglPid.Clear();
            NewAmount.Clear();
            await LoadProductMapAsync();
            var label = amount.HasValue ? $"${amount:F2}" : "DTU";
            ShowStatus($"Mapping '{plu}' → {carrierName} ({label}) saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed: {ex.Message}", isError: true);
        }
    }

    private async void DeleteProductMap_Click(object sender, RoutedEventArgs e)
    {
        if (ProductMapGrid.SelectedItem is not ProductMapRow selected) return;

        var confirm = MessageBox.Show(
            $"Delete mapping for PLU '{selected.PluCode}'?",
            "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await Task.Run(() =>
            {
                var conn = AppStorage.Instance.Connection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "DELETE FROM PluConfig WHERE PluCode = @plu;";
                cmd.Parameters.AddWithValue("@plu", selected.PluCode);
                cmd.ExecuteNonQuery();
            });

            await LoadProductMapAsync();
            ShowStatus($"Mapping '{selected.PluCode}' deleted.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Delete failed: {ex.Message}", isError: true);
        }
    }

    private async void RefreshAll_Click(object sender, RoutedEventArgs e)
        => await LoadAllAsync();

    // ── Status ───────────────────────────────────────────────────────────────

    private async void ShowStatus(string message, bool isError = false)
    {
        StatusText.Text = message;
        StatusBanner.Background = isError
            ? (Brush)FindResource("ErrorBrush")
            : (Brush)FindResource("SuccessBrush");
        StatusBanner.Visibility = Visibility.Visible;
        await Task.Delay(3000);
        StatusBanner.Visibility = Visibility.Collapsed;
    }

    // ── Row models ────────────────────────────────────────────────────────────

    private sealed class CarrierRow
    {
        public string CarrierId   { get; init; } = string.Empty;
        public string CarrierName { get; init; } = string.Empty;
    }

    private sealed class ProductMapRow
    {
        public string PluCode        { get; init; } = string.Empty;
        public string ProductName    { get; init; } = string.Empty;
        public string CarrierName    { get; init; } = string.Empty;
        public string IGLProductId   { get; init; } = string.Empty;
        public string AmountDisplay  { get; init; } = string.Empty;
    }
}
