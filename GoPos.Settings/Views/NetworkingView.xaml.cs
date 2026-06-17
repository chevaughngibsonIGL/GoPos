namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
    private string _clearApiKey = string.Empty;
    private bool   _showApiKey;

    public NetworkingView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
        => await LoadAllAsync();

    // ── Load ────────────────────────────────────────────────────────────────

    private async Task LoadAllAsync()
    {
        await LoadApiKeyAsync();
        await LoadConfigGridAsync();
    }

    private async Task LoadApiKeyAsync()
    {
        var apiKey = await Task.Run(() =>
        {
            var sc = new StoreConfig();
            sc.LoadSettings();
            return sc.ApiKey ?? string.Empty;
        });

        _clearApiKey    = apiKey;
        ApiKey.Password = apiKey;
    }

    private async Task LoadConfigGridAsync()
    {
        var rows = await Task.Run(() => App.Config.GetAll());
        ConfigGrid.ItemsSource = rows;
    }

    // ── Retrieve Details flow ────────────────────────────────────────────────

    private void RetrieveDetails_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ApiKey.Password))
        {
            ShowStatus("API Key is required before retrieving details.", isError: true);
            return;
        }

        // Persist API key so it survives if user cancels
        _clearApiKey = ApiKey.Password;

        DeviceTokenInput.Clear();
        DeviceTokenError.Visibility   = Visibility.Collapsed;
        SetupProgress.Visibility      = Visibility.Collapsed;
        DeviceTokenConfirmBtn.IsEnabled = true;
        DeviceTokenCancelBtn.IsEnabled  = true;
        DeviceTokenOverlay.Visibility = Visibility.Visible;
        DeviceTokenInput.Focus();
    }

    private void DeviceTokenCancel_Click(object sender, RoutedEventArgs e)
    {
        DeviceTokenOverlay.Visibility = Visibility.Collapsed;
        DeviceTokenInput.Clear();
    }

    private void DeviceTokenInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)  DeviceTokenConfirm_Click(sender, e);
        if (e.Key == Key.Escape) DeviceTokenCancel_Click(sender, e);
    }

    private async void DeviceTokenConfirm_Click(object sender, RoutedEventArgs e)
    {
        var token = DeviceTokenInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            DeviceTokenError.Text       = "Device token is required.";
            DeviceTokenError.Visibility = Visibility.Visible;
            return;
        }

        DeviceTokenError.Visibility     = Visibility.Collapsed;
        SetupProgress.Visibility        = Visibility.Visible;
        DeviceTokenConfirmBtn.IsEnabled = false;
        DeviceTokenCancelBtn.IsEnabled  = false;

        try
        {
            var apiKey = _clearApiKey;
            var svc    = CreateApiService();
            var result = await svc.RetrieveSetup(apiKey, token);

            if (!result.Success || result.Data == null)
            {
                DeviceTokenError.Text       = result.Error ?? "Retrieval failed.";
                DeviceTokenError.Visibility = Visibility.Visible;
                DeviceTokenConfirmBtn.IsEnabled = true;
                DeviceTokenCancelBtn.IsEnabled  = true;
                SetupProgress.Visibility = Visibility.Collapsed;
                return;
            }

            await PopulateFromSetupResponse(result.Data, apiKey);

            DeviceTokenOverlay.Visibility = Visibility.Collapsed;
            DeviceTokenInput.Clear();
            await LoadConfigGridAsync();
            ShowStatus("Configuration retrieved and saved successfully.");
        }
        catch (Exception ex)
        {
            DeviceTokenError.Text       = $"Unexpected error: {ex.Message}";
            DeviceTokenError.Visibility = Visibility.Visible;
            DeviceTokenConfirmBtn.IsEnabled = true;
            DeviceTokenCancelBtn.IsEnabled  = true;
            SetupProgress.Visibility = Visibility.Collapsed;
        }
    }

    // ── DB population ────────────────────────────────────────────────────────

    private async Task PopulateFromSetupResponse(SetupResponse data, string apiKey)
    {
        await Task.Run(() =>
        {
            var conn = AppStorage.Instance.Connection();

            // ① StoreConfig — BranchId, BranchName, ApiKey
            var sc = new StoreConfig();
            sc.LoadSettings();
            sc.BranchID   = data.BranchId   ?? sc.BranchID   ?? string.Empty;
            sc.BranchName = data.BranchName ?? sc.BranchName ?? string.Empty;
            sc.ApiKey     = apiKey;

            if (string.IsNullOrEmpty(sc.BranchID))   sc.BranchID   = "0";
            if (string.IsNullOrEmpty(sc.BranchName))  sc.BranchName = "Branch";
            if (string.IsNullOrEmpty(sc.LaneNo))
                sc.LaneNo = data.Lanes?.FirstOrDefault() ?? string.Empty;

            sc.SaveSettings();

            // ② Available lanes → AppConfig["AvailableLanes"]
            if (data.Lanes?.Count > 0)
                App.Config.SetValue("AvailableLanes", string.Join(",", data.Lanes));

            // ③ USB identifiers → individual AppConfig keys (e.g. "CastleNo", "VerifoneNo")
            if (data.UsbIdentifiers != null)
            {
                foreach (var usb in data.UsbIdentifiers)
                {
                    if (!string.IsNullOrEmpty(usb.DeviceType) && !string.IsNullOrEmpty(usb.VidPid))
                        App.Config.SetValue(usb.DeviceType, usb.VidPid);
                }
            }

            // ④ Carriers — clear and re-insert
            if (data.Carriers?.Count > 0)
            {
                using var delCarriers = conn.CreateCommand();
                delCarriers.CommandText = "DELETE FROM Carriers;";
                delCarriers.ExecuteNonQuery();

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

            // ⑤ Products — clear and re-insert
            // PluCode stores ProductName (display identifier)
            // ProductType stores ProductId (IglPid used in transaction requests)
            if (data.Products?.Count > 0)
            {
                var ms = new MerchantSettings();
                ms.LoadSettings();
                var merchantId = ms.MerchantID ?? string.Empty;

                var carrierLookup = data.Carriers?
                    .ToDictionary(c => c.CarrierId, c => c.CarrierName)
                    ?? new Dictionary<int, string>();

                using var delProducts = conn.CreateCommand();
                delProducts.CommandText = "DELETE FROM PluConfig;";
                delProducts.ExecuteNonQuery();

                foreach (var p in data.Products)
                {
                    carrierLookup.TryGetValue(p.CarrierId, out var carrierName);
                    using var ins = conn.CreateCommand();
                    ins.CommandText =
                        "INSERT INTO PluConfig (CarrierID, CarrierName, MerchantID, PluCode, Amount, ProductType) " +
                        "VALUES (@cid, @cname, @mid, @plu, 0, @pid);";
                    ins.Parameters.AddWithValue("@cid",   p.CarrierId.ToString());
                    ins.Parameters.AddWithValue("@cname", carrierName ?? string.Empty);
                    ins.Parameters.AddWithValue("@mid",   merchantId);
                    ins.Parameters.AddWithValue("@plu",   p.ProductName);
                    ins.Parameters.AddWithValue("@pid",   p.ProductId.ToString());
                    ins.ExecuteNonQuery();
                }
            }
        });
    }

    // ── App Config CRUD ──────────────────────────────────────────────────────

    private async void AddConfig_Click(object sender, RoutedEventArgs e)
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
    }

    private async void DeleteConfig_Click(object sender, RoutedEventArgs e)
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
    }

    private async void RefreshConfig_Click(object sender, RoutedEventArgs e)
        => await LoadConfigGridAsync();

    // ── Show / hide API key ──────────────────────────────────────────────────

    private void ShowApiKey_Click(object sender, RoutedEventArgs e)
    {
        _showApiKey = !_showApiKey;
        ShowApiKeyBtn.Content = _showApiKey ? "Hide" : "Show";
        ApiKey.Password = _clearApiKey;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static GoApiService CreateApiService()
    {
        var options = new GoNetworkingOptions();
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
