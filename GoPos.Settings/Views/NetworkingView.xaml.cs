namespace GoPos.Settings.Views;

using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;
using GoPos.Data.Models;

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
        await LoadApiSettingsAsync();
        await LoadConfigGridAsync();
    }

    private async Task LoadApiSettingsAsync()
    {
        var (country, apiKey) = await Task.Run(() =>
        {
            var cfg     = App.Config.GetValue("Country") ?? string.Empty;
            var sc      = new StoreConfig();
            sc.LoadSettings();
            return (cfg, sc.ApiKey ?? string.Empty);
        });

        Country.Text         = country;
        _clearApiKey         = apiKey;
        ApiKey.Password      = apiKey;
    }

    private async Task LoadConfigGridAsync()
    {
        var rows = await Task.Run(() => App.Config.GetAll());
        ConfigGrid.ItemsSource = rows;
    }

    // ── Save ────────────────────────────────────────────────────────────────

    private async void SaveApi_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var country = Country.Text.Trim();
            var key     = ApiKey.Password;

            await Task.Run(() =>
            {
                App.Config.SetValue("Country", country);

                // Preserve existing StoreConfig fields; only update ApiKey
                var sc = new StoreConfig();
                sc.LoadSettings();
                sc.ApiKey = key;
                sc.SaveSettings();
            });

            _clearApiKey = key;
            ShowStatus("API settings saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", isError: true);
        }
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
            $"Delete key '{selected.Key}'?",
            "Confirm Delete",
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
        ApiKey.Password = _clearApiKey; // re-set to refresh display
    }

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
}
