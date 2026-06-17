namespace GoPos.Settings.Views;

using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;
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
        LogPathLabel.Text  = AppLogger.LogFolder;

        // Restore logging toggle state
        LogToggle.IsChecked = AppLogger.IsEnabled;
        LogLevelBox.IsEnabled = AppLogger.IsEnabled;
        SyncLevelBox();

        await LoadRawConfigAsync();
    }

    // ── Lock ─────────────────────────────────────────────────────────────────

    private void Lock_Click(object sender, RoutedEventArgs e) => _onLock();

    // ── Logging controls ──────────────────────────────────────────────────────

    private void LogToggle_Changed(object sender, RoutedEventArgs e)
    {
        bool enable = LogToggle.IsChecked == true;
        LogLevelBox.IsEnabled = enable;

        if (enable)
        {
            var level = SelectedLevel();
            AppLogger.Enable(level);
            AppStorage.Configure(loggerFactory: AppLogger.Factory);
            ShowStatus($"Logging enabled at {level} level. Writing to Logs folder.");
        }
        else
        {
            AppLogger.Disable();
            ShowStatus("Logging disabled.");
        }
    }

    private void LogLevel_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LogToggle.IsChecked != true) return;
        var level = SelectedLevel();
        AppLogger.Enable(level);
        ShowStatus($"Log level changed to {level}.");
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
        var current = AppLogger.CurrentLevel.ToString();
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
        var folder = AppLogger.LogFolder;
        if (!Directory.Exists(folder))
        {
            ShowStatus("Log folder does not exist yet. Enable logging to create it.", isError: true);
            return;
        }
        Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
    }

    // ── Raw config grid ───────────────────────────────────────────────────────

    private async Task LoadRawConfigAsync()
    {
        var rows = await Task.Run(() => App.Config.GetAll());
        RawConfigGrid.ItemsSource = rows;
    }

    private async void RefreshRawConfig_Click(object sender, RoutedEventArgs e)
        => await LoadRawConfigAsync();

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
