namespace GoPos.Settings.Views;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using GoPos.Data;
using GoPos.Logger;
using GoPos.Settings.Services;
using Serilog.Events;

public partial class 
    DeveloperView : UserControl
{
    private readonly Action _onLock;

    public DeveloperView(Action onLock)
    {
        _onLock = onLock;
        InitializeComponent();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        DbPathLabel.Text  = AppStorage.Instance.DbPath;
        AppDirLabel.Text  = AppDomain.CurrentDomain.BaseDirectory;
        RuntimeLabel.Text = $".NET {Environment.Version}  |  {Environment.OSVersion}";
        LogPathLabel.Text  = GoLogger.LogFolder;

        // Restore logging toggle + timeout state
        LogToggle.IsChecked       = GoLogger.IsEnabled;
        LogLevelBox.IsEnabled     = GoLogger.IsEnabled;
        LogTimeoutInput.IsEnabled = GoLogger.IsEnabled;
        SyncLevelBox();
        var savedDays = App.Config.GetValue("LogTimeoutDays");
        LogTimeoutInput.Text = string.IsNullOrEmpty(savedDays) ? "1" : savedDays;
        UpdateExpiryLabel();

        // Restore saved network settings
        var savedTimeout = App.Config.GetValue("HttpTimeoutSeconds");
        HttpTimeoutInput.Text = string.IsNullOrEmpty(savedTimeout) ? "120" : savedTimeout;

        var savedUrl = App.Config.GetValue("ApiBaseUrl");
        ApiBaseUrlInput.Text = string.IsNullOrEmpty(savedUrl)
            ? "https://goapi.interlincgroup.com/"
            : savedUrl;

        await LoadRawConfigAsync();
        await LoadNetworkLogsAsync();
        await LoadPinPadDevicesAsync();
    }

    // ── Lock ─────────────────────────────────────────────────────────────────

    private void Lock_Click(object sender, RoutedEventArgs e) => _onLock();

    // ── Logging controls ──────────────────────────────────────────────────────

    private void LogToggle_Changed(object sender, RoutedEventArgs e)
    {
        bool enable = LogToggle.IsChecked == true;
        LogLevelBox.IsEnabled     = enable;
        LogTimeoutInput.IsEnabled = enable;

        if (enable)
        {
            if (!int.TryParse(LogTimeoutInput.Text, out int days) || days < 1 || days > 31)
            {
                days = 1;
                LogTimeoutInput.Text = "1";
            }
            var level = SelectedLevel();
            GoLogger.Enable(level, days);
            AppStorage.Configure(loggerFactory: GoLogger.Factory);
            App.Config.SetValue("LogEnabled",     "true");
            App.Config.SetValue("LogLevel",        level.ToString());
            App.Config.SetValue("LogTimeoutDays",  days.ToString());
            UpdateExpiryLabel();
            ShowStatus($"Logging enabled at {level} level for {days} day(s).");
        }
        else
        {
            GoLogger.Disable();
            App.Config.SetValue("LogEnabled", "false");
            UpdateExpiryLabel();
            ShowStatus("Logging disabled.");
        }
    }

    private void LogLevel_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LogToggle.IsChecked != true) return;
        var level = SelectedLevel();
        GoLogger.ChangeLevel(level);
        App.Config.SetValue("LogLevel", level.ToString());
        ShowStatus($"Log level changed to {level}.");
    }

    private void UpdateExpiryLabel()
    {
        if (GoLogger.ExpiryUtc.HasValue)
        {
            var local = GoLogger.ExpiryUtc.Value.ToLocalTime();
            LogExpiryLabel.Text = $"Active session expires: {local:ddd d MMM yyyy, h:mm tt}";
        }
        else
        {
            LogExpiryLabel.Text = GoLogger.IsEnabled
                ? "No expiry set."
                : "Logging is currently off.";
        }
    }

    private LogEventLevel SelectedLevel()
    {
        return (LogLevelBox.SelectedItem as ComboBoxItem)?.Content?.ToString() switch
        {
            "Verbose"     => LogEventLevel.Verbose,
            "Debug"       => LogEventLevel.Debug,
            "Information" => LogEventLevel.Information,
            "Warning"     => LogEventLevel.Warning,
            "Error"       => LogEventLevel.Error,
            _             => LogEventLevel.Debug,
        };
    }

    private void SyncLevelBox()
    {
        var current = GoLogger.CurrentLevel.ToString();
        foreach (ComboBoxItem item in LogLevelBox.Items)
        {
            if (item.Content?.ToString() == current)
            {
                LogLevelBox.SelectedItem = item;
                return;
            }
        }
    }

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = GoLogger.LogFolder;
        if (!Directory.Exists(folder))
        {
            ShowStatus("Log folder does not exist yet. Enable logging to create it.", isError: true);
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
    }

    // ── Network settings ──────────────────────────────────────────────────────

    private async void SaveNetworkSettings_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(HttpTimeoutInput.Text, out int seconds) || seconds < 10)
        {
            ShowStatus("Timeout must be a whole number and at least 10 seconds.", isError: true);
            return;
        }

        var url = ApiBaseUrlInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(url) || (!url.StartsWith("http://") && !url.StartsWith("https://")))
        {
            ShowStatus("Base URL must start with http:// or https://", isError: true);
            return;
        }

        if (!url.EndsWith("/")) url += "/";

        await Task.Run(() =>
        {
            App.Config.SetValue("HttpTimeoutSeconds", seconds.ToString());
            App.Config.SetValue("ApiBaseUrl", url);
        });

        ApiBaseUrlInput.Text = url;
        ShowStatus($"Saved — URL: {url}  Timeout: {seconds}s. Takes effect on next network call.");
    }

    // ── Raw config grid ───────────────────────────────────────────────────────

    private async Task LoadRawConfigAsync()
    {
        var rows = await Task.Run(() => App.Config.GetAll());
        RawConfigGrid.ItemsSource = rows;
    }

    private async void RefreshRawConfig_Click(object sender, RoutedEventArgs e)
        => await LoadRawConfigAsync();

    // ── Network Logs ──────────────────────────────────────────────────────────

    private async Task LoadNetworkLogsAsync()
    {
        var logs = await Task.Run(() => ErrorLog.GetAll());
        LogsGrid.ItemsSource = logs;
        LogCountText.Text    = logs.Count == 0
            ? "No errors logged."
            : $"{logs.Count} entr{(logs.Count == 1 ? "y" : "ies")} — most recent first";
        LogDetailPane.Visibility = Visibility.Collapsed;
    }

    private async void RefreshLogs_Click(object sender, RoutedEventArgs e)
        => await LoadNetworkLogsAsync();

    private async void ExportLogs_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title    = "Export Error Logs",
            Filter   = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = $"GoPos-ErrorLogs-{DateTime.Now:yyyy-MM-dd}.csv",
        };

        if (dialog.ShowDialog() != true) return;

        try
        {
            var path = dialog.FileName;
            await Task.Run(() => ErrorLog.ExportToCsv(path));
            ShowStatus($"Exported {Path.GetFileName(path)} successfully.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Export failed: {ex.Message}", isError: true);
        }
    }

    private async void ClearLogs_Click(object sender, RoutedEventArgs e)
    {
        var confirm = MessageBox.Show(
            "Clear all error log entries? This cannot be undone.",
            "Confirm Clear",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        await Task.Run(ErrorLog.Clear);
        await LoadNetworkLogsAsync();
        ShowStatus("Error log cleared.");
    }

    private void LogsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LogsGrid.SelectedItem is not ErrorLogEntry entry)
        {
            LogDetailPane.Visibility = Visibility.Collapsed;
            return;
        }

        LogDetailText.Text       = entry.Message;
        LogDetailPane.Visibility = Visibility.Visible;
    }

    // ── PIN Pad Devices ───────────────────────────────────────────────────────

    private async Task LoadPinPadDevicesAsync()
    {
        var devices = await Task.Run(() => PinPadStore.GetDevices());
        PinPadDevicesGrid.ItemsSource = devices;
    }

    private void PinPadDevicesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PinPadDevicesGrid.SelectedItem is not PinPadDeviceEntry selected) return;
        PinPadNameInput.Text   = selected.Name;
        PinPadVidPidInput.Text = selected.VidPid;
    }

    private async void AddPinPadDevice_Click(object sender, RoutedEventArgs e)
    {
        var name   = PinPadNameInput.Text.Trim();
        var vidPid = PinPadVidPidInput.Text.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(vidPid))
        {
            ShowStatus("Device name and VID/PID are required.", isError: true);
            return;
        }

        await Task.Run(() =>
        {
            var devices  = PinPadStore.GetDevices();
            var existing = devices.FirstOrDefault(
                d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
                existing.VidPid = vidPid;
            else
                devices.Add(new PinPadDeviceEntry { Name = name, VidPid = vidPid });

            PinPadStore.SaveDevices(devices);
        });

        PinPadNameInput.Text   = string.Empty;
        PinPadVidPidInput.Text = string.Empty;
        await LoadPinPadDevicesAsync();
        ShowStatus($"Device '{name}' saved.");
    }

    private async void RemovePinPadDevice_Click(object sender, RoutedEventArgs e)
    {
        if (PinPadDevicesGrid.SelectedItem is not PinPadDeviceEntry selected) return;

        var confirm = MessageBox.Show(
            $"Remove '{selected.Name}' from the supported device list?",
            "Confirm Remove",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        await Task.Run(() =>
        {
            var devices = PinPadStore.GetDevices();
            devices.RemoveAll(d => d.Name == selected.Name);
            PinPadStore.SaveDevices(devices);
        });

        await LoadPinPadDevicesAsync();
        ShowStatus($"Device '{selected.Name}' removed.");
    }

    // ── Status ────────────────────────────────────────────────────────────────

    private async void ShowStatus(string message, bool isError = false)
    {
        StatusText.Text = message;
        StatusBanner.Background = isError
            ? (Brush)FindResource("ErrorBrush")
            : (Brush)FindResource("SuccessBrush");
        StatusBanner.Visibility = Visibility.Visible;
        await Task.Delay(3500);
        StatusBanner.Visibility = Visibility.Collapsed;
    }
}
