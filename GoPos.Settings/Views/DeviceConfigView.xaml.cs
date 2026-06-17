namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GoPos.Data;
using GoPos.Settings.Services;

public partial class DeviceConfigView : UserControl
{
    // Holds clear-text password retrieved on load so Show/Hide works without re-decrypting
    private string _clearPassword = string.Empty;
    private bool   _showingPass;

    // Cached device list — populated on load, used by SelectionChanged without a DB round-trip
    private List<PinPadDeviceEntry> _pinPadDevices = [];

    public DeviceConfigView() => InitializeComponent();

    private async void OnLoaded(object sender, RoutedEventArgs e)
        => await LoadAllAsync();

    // ── Load ────────────────────────────────────────────────────────────────

    private async Task LoadAllAsync()
    {
        await LoadMerchantAsync();
        await LoadStoreAsync();
        await LoadPinPadAsync();
    }

    private async Task LoadPinPadAsync()
    {
        var (devices, selected) = await Task.Run(() =>
            (PinPadStore.GetDevices(), PinPadStore.GetSelected()));

        _pinPadDevices = devices;
        PinPadSelector.ItemsSource  = devices.Select(d => d.Name).ToList();
        PinPadSelector.SelectedItem = selected;

        var device = devices.FirstOrDefault(d => d.Name == selected);
        PinPadVidPidText.Text = device?.VidPid ?? string.Empty;
    }

    private void PinPadSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var name   = PinPadSelector.SelectedItem as string;
        var device = _pinPadDevices.FirstOrDefault(d => d.Name == name);
        PinPadVidPidText.Text = device?.VidPid ?? string.Empty;
    }

    private async void SavePinPad_Click(object sender, RoutedEventArgs e)
    {
        var name = PinPadSelector.SelectedItem as string;
        if (string.IsNullOrEmpty(name))
        {
            ShowStatus("Please select a PIN pad device.", isError: true);
            return;
        }

        await Task.Run(() => PinPadStore.SaveSelected(name));
        ShowStatus("PIN pad device saved.");
    }

    private async Task LoadMerchantAsync()
    {
        var ms = await Task.Run(() =>
        {
            var s = new MerchantSettings();
            s.LoadSettings();
            return s;
        });

        MerchantId.Text       = ms.MerchantID     ?? string.Empty;
        TerminalId.Text       = ms.TerminalID      ?? string.Empty;
        TerminalName.Text     = ms.TerminalName    ?? string.Empty;
        _clearPassword        = ms.TerminalPassword ?? string.Empty;
        TerminalPassword.Password = _clearPassword;
    }

    private async Task LoadStoreAsync()
    {
        var (sc, lanes) = await Task.Run(() =>
        {
            var s = new StoreConfig();
            s.LoadSettings();
            var raw = App.Config.GetValue("AvailableLanes") ?? string.Empty;
            var laneList = string.IsNullOrEmpty(raw)
                ? new List<string>()
                : new List<string>(raw.Split(','));
            return (s, laneList);
        });

        BranchId.Text   = sc.BranchID   ?? string.Empty;
        BranchName.Text = sc.BranchName ?? string.Empty;

        LaneNo.Items.Clear();
        foreach (var lane in lanes)
            LaneNo.Items.Add(lane);

        LaneNo.SelectedItem = sc.LaneNo;
        if (LaneNo.SelectedItem == null && LaneNo.Items.Count > 0)
            LaneNo.SelectedIndex = 0;

        PinPadTimeout.Text            = sc.PinPadTimeOut.ToString();
        PinPadConfirmPrompt.IsChecked = sc.PinPadConfirmPrompt;
    }
    

    // ── Save ────────────────────────────────────────────────────────────────

    private async void SaveMerchant_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var id       = MerchantId.Text.Trim();
            var termId   = TerminalId.Text.Trim();
            var termName = TerminalName.Text.Trim();
            var pass     = TerminalPassword.Password;

            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(termId))
            {
                ShowStatus("Merchant ID and Terminal ID are required.", isError: true);
                return;
            }

            await Task.Run(() =>
            {
                var s = new MerchantSettings
                {
                    MerchantID       = id,
                    TerminalID       = termId,
                    TerminalName     = termName,
                    TerminalPassword = pass,
                };
                s.SaveSettings();
            });

            _clearPassword = pass;
            ShowStatus("Merchant settings saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", isError: true);
        }
    }

    private async void SaveStore_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!int.TryParse(PinPadTimeout.Text, out int timeout))
            {
                ShowStatus("PIN Pad Timeout must be a number.", isError: true);
                return;
            }

            var branchId   = BranchId.Text.Trim();
            var branchName = BranchName.Text.Trim();
            var lane       = LaneNo.SelectedItem as string ?? string.Empty;
            var confirm = PinPadConfirmPrompt.IsChecked == true;

            await Task.Run(() =>
            {
                // Load first to preserve ApiKey (it's encrypted; don't overwrite with blank)
                var s = new StoreConfig();
                s.LoadSettings();

                s.BranchID            = branchId;
                s.BranchName          = branchName;
                s.LaneNo              = lane;
                s.PinPadTimeOut       = timeout;
                s.PinPadConfirmPrompt = confirm;

                s.SaveSettings();
            });

            ShowStatus("Store settings saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", isError: true);
        }
    }
    

    // ── Password show/hide ───────────────────────────────────────────────────

    private void ShowPass_Click(object sender, RoutedEventArgs e)
    {
        _showingPass = !_showingPass;
        ShowPassBtn.Content = _showingPass ? "Hide" : "Show";

        if (_showingPass)
        {
            // Replace PasswordBox with a plain TextBox overlay
            TerminalPassword.Visibility = Visibility.Collapsed;
            TerminalPassword.Password   = _clearPassword;
            // We surface the clear text via the PasswordBox itself (still readable)
            // A simpler approach: just set PasswordChar to space
            TerminalPassword.FontSize = _showingPass ? 13 : 20;
        }
        else
        {
            TerminalPassword.Visibility = Visibility.Visible;
        }

        // Toggle PasswordChar to show/hide (workaround: re-set password)
        var current = TerminalPassword.Password;
        TerminalPassword.Password = current;
    }

    // ── Status banner ────────────────────────────────────────────────────────

    private async void ShowStatus(string message, bool isError = false)
    {
        StatusText.Text    = message;
        StatusBanner.Background = isError
            ? (Brush)FindResource("ErrorBrush")
            : (Brush)FindResource("SuccessBrush");
        StatusBanner.Visibility = Visibility.Visible;

        await Task.Delay(3000);
        StatusBanner.Visibility = Visibility.Collapsed;
    }
}
