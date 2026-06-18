namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;
using GoPos.Data.Models;
using GoPos.Networking;
using GoPos.Networking.CredentialManager;
using GoPos.Networking.Dto;
using GoPos.Networking.GoApi;
using GoPos.Networking.Http;
using Microsoft.Extensions.Logging.Abstractions;

public partial class NetworkingView : UserControl
{
    private string _clearToken = string.Empty;
    private bool   _showToken;

    public NetworkingView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
        => await LoadAllAsync();

    // ── Load ────────────────────────────────────────────────────────────────

    private async Task LoadAllAsync()
    {
        await LoadTokenAsync();
        await LoadConfigGridAsync();
    }

    private async Task LoadTokenAsync()
    {
        var token = await Task.Run(() =>
        {
            var sc = new StoreConfig();
            sc.LoadSettings();
            return sc.ApiKey ?? string.Empty;
        });

        _clearToken        = token;
        ApiKey.Password    = token;
        ApiKeyVisible.Text = token;
    }

    private async Task LoadConfigGridAsync()
    {
        var rows = await Task.Run(() => App.Config.GetAll());
        //ConfigGrid.ItemsSource = rows;
    }

    // ── Retrieve Details ─────────────────────────────────────────────────────

    private async void RetrieveDetails_Click(object sender, RoutedEventArgs e)
    {
        var token = _clearToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            ShowStatus("Device token is required.", isError: true);
            return;
        }
        RetrieveBtn.IsEnabled    = false;
        RetrievingText.Visibility = Visibility.Visible;

        try
        {
            var result = await CreateApiService().RetrieveSetup(token);

            if (!result.Success || result.Data == null)
            {
                ErrorLog.Write("Network Failure", $"RetrieveSetup: {result.Error ?? "empty response"}");
                ShowStatus(result.Error ?? "Retrieval failed.", isError: true);
                return;
            }

            await PopulateFromSetupResponse(result.Data, token);
            await LoadConfigGridAsync();
            ShowStatus("Configuration retrieved and saved successfully.");
        }
        catch (Exception ex)
        {
            ErrorLog.Write("Application Error", $"NetworkingView.RetrieveDetails: {ex.GetType().Name}: {ex.Message}");
            ShowStatus($"Unexpected error: {ex.Message}", isError: true);
        }
        finally
        {
            RetrieveBtn.IsEnabled     = true;
            RetrievingText.Visibility = Visibility.Collapsed;
        }
    }

    // ── DB population ────────────────────────────────────────────────────────

    private async Task PopulateFromSetupResponse(SetupResponse data, string token)
    {
        await Task.Run(() =>
        {
            var conn = AppStorage.Instance.Connection();

            // ⓪ MerchantSettings — populated from server; read-only in the UI
            if (!string.IsNullOrEmpty(data.MerchantId))
            {
                var ms = new MerchantSettings
                {
                    MerchantID       = data.MerchantId,
                    TerminalID       = data.TerminalId   ?? string.Empty,
                    TerminalName     = data.TerminalName ?? string.Empty,
                    TerminalPassword = data.TerminalPass ?? string.Empty,
                };
                ms.SaveSettings();
            }

            // ① StoreConfig — BranchId, BranchName, token
            var sc = new StoreConfig();
            sc.LoadSettings();
            sc.BranchID   = data.BranchId   ?? sc.BranchID   ?? string.Empty;
            sc.BranchName = data.BranchName ?? sc.BranchName ?? string.Empty;
            sc.ApiKey     = token;

            if (string.IsNullOrEmpty(sc.BranchID))   sc.BranchID   = "0";
            if (string.IsNullOrEmpty(sc.BranchName))  sc.BranchName = "Branch";
            if (string.IsNullOrEmpty(sc.LaneNo))
                sc.LaneNo = data.Lanes?.FirstOrDefault() ?? string.Empty;

            sc.SaveSettings();

            // ② Available lanes → AppConfig["AvailableLanes"]
            if (data.Lanes?.Count > 0)
                App.Config.SetValue("AvailableLanes", string.Join(",", data.Lanes));

            // ③ USB identifiers → individual AppConfig keys (CastleNo, VerifoneNo, etc.)
            if (data.UsbIdentifiers != null)
            {
                foreach (var usb in data.UsbIdentifiers)
                {
                    if (!string.IsNullOrEmpty(usb.DeviceType) && !string.IsNullOrEmpty(usb.VidPid))
                        App.Config.SetValue(usb.DeviceType, usb.VidPid);
                }
            }

            // ④ Carriers — replace all
            if (data.Carriers?.Count > 0)
            {
                using var del = conn.CreateCommand();
                del.CommandText = "DELETE FROM Carriers;";
                del.ExecuteNonQuery();

                foreach (var c in data.Carriers)
                {
                    using var ins = conn.CreateCommand();
                    ins.CommandText =
                        "INSERT OR IGNORE INTO Carriers (CarrierID, CarrierName) VALUES (@id, @name);";
                    ins.Parameters.AddWithValue("@id",   c.CarrierId.ToString());
                    ins.Parameters.AddWithValue("@name", c.CarrierName);
                    ins.ExecuteNonQuery();
                }
            }

            // ⑤ Products — replace all
            // PluCode      = productName from API (the PLU barcode the POS scanner sends as SKU)
            // ProductName  = carrierName (human-readable display; API does not return a separate display name)
            // IGLProductId = productId from API (identifier sent in transaction requests)
            // Amount       omitted → NULL → treated as DTU (variable-amount product)
            if (data.Products?.Count > 0)
            {
                var ms = new MerchantSettings();
                ms.LoadSettings();
                var merchantId = ms.MerchantID ?? string.Empty;

                var carrierLookup = data.Carriers?
                    .ToDictionary(c => c.CarrierId, c => c.CarrierName)
                    ?? new Dictionary<int, string>();

                using var del = conn.CreateCommand();
                del.CommandText = "DELETE FROM PluConfig;";
                del.ExecuteNonQuery();

                foreach (var p in data.Products)
                {
                    carrierLookup.TryGetValue(p.CarrierId, out var carrierName);
                    using var ins = conn.CreateCommand();
                    ins.CommandText =
                        "INSERT INTO PluConfig (CarrierID, CarrierName, MerchantID, PluCode, ProductName, IGLProductId) " +
                        "VALUES (@cid, @cname, @mid, @plu, @pname, @iglpid);";
                    ins.Parameters.AddWithValue("@cid",    p.CarrierId.ToString());
                    ins.Parameters.AddWithValue("@cname",  carrierName ?? string.Empty);
                    ins.Parameters.AddWithValue("@mid",    merchantId);
                    ins.Parameters.AddWithValue("@plu",    p.ProductName);
                    ins.Parameters.AddWithValue("@pname",  carrierName ?? string.Empty);
                    ins.Parameters.AddWithValue("@iglpid", p.ProductId.ToString());
                    ins.ExecuteNonQuery();
                }
            }
        });
    }

    // ── App Config CRUD ──────────────────────────────────────────────────────

    /*private async void AddConfig_Click(object sender, RoutedEventArgs e)
    {
        var k = NewKey.Text.Trim();
        var v = NewValue.Text.Trim();

        if (string.IsNullOrWhiteSpace(k))
        {
            ShowStatus("Key is required.", isError: true);
            return;
        }

        try
        {
            await Task.Run(() => App.Config.SetValue(k, v));
            NewKey.Text   = string.Empty;
            NewValue.Text = string.Empty;
            await LoadConfigGridAsync();
            ShowStatus($"Key '{k}' saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed: {ex.Message}", isError: true);
        }
    }*/

    /*private async void DeleteConfig_Click(object sender, RoutedEventArgs e)
    {
        if (ConfigGrid.SelectedItem is not AppConfig selected) return;

        var confirm = MessageBox.Show(
            $"Clear value for key '{selected.Key}'?",
            "Confirm Clear",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await Task.Run(() => App.Config.SetValue(selected.Key, string.Empty));
            await LoadConfigGridAsync();
            ShowStatus($"Value for '{selected.Key}' cleared.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Failed: {ex.Message}", isError: true);
        }
    }*/

    /*private async void RefreshConfig_Click(object sender, RoutedEventArgs e)
        => await LoadConfigGridAsync();*/

    // ── Show / hide token ────────────────────────────────────────────────────

    private void ApiKey_PasswordChanged(object sender, RoutedEventArgs e)
        => _clearToken = ApiKey.Password;

    private void ShowApiKey_Click(object sender, RoutedEventArgs e)
    {
        _showToken = !_showToken;
        ShowApiKeyBtn.Content    = _showToken ? "Hide" : "Show";
        ApiKeyVisible.Text       = _clearToken;
        ApiKey.Visibility        = _showToken ? Visibility.Collapsed : Visibility.Visible;
        ApiKeyVisible.Visibility = _showToken ? Visibility.Visible   : Visibility.Collapsed;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GoApiService CreateApiService()
    {
        var rawTimeout = App.Config.GetValue("HttpTimeoutSeconds");
        var timeout    = int.TryParse(rawTimeout, out var t) && t >= 10
            ? TimeSpan.FromSeconds(t)
            : TimeSpan.FromMinutes(2);

        var savedUrl = App.Config.GetValue("ApiBaseUrl");
        var baseUrl  = string.IsNullOrWhiteSpace(savedUrl)
            ? "https://goapi.interlincgroup.com/"
            : savedUrl;

        var options = new GoNetworkingOptions { HttpTimeout = timeout, BaseUrl = baseUrl };
        return new GoApiService(
            new GoHttpClient(options),
            new CredentialManagerService(),
            options,
            NullLogger<GoApiService>.Instance);
    }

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
}
