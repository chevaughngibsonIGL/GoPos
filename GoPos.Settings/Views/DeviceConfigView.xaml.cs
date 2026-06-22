namespace GoPos.Settings.Views;

using System;
using System.Collections.Generic;
using System.IO.Ports;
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
        var (devices, selected, savedPort, activePort) = await Task.Run(() =>
            (PinPadStore.GetDevices(), PinPadStore.GetSelected(),
             App.Config.GetValue("PinPadComPort") ?? "Auto",
             App.Config.GetValue("ActiveComPort") ?? "Not connected"));

        _pinPadDevices = devices;
        PinPadSelector.ItemsSource  = devices.Select(d => d.Name).ToList();
        PinPadSelector.SelectedItem = selected;

        var device = devices.FirstOrDefault(d => d.Name == selected);
        PinPadVidPidText.Text = device?.VidPid ?? string.Empty;

        var ports = SerialPort.GetPortNames().OrderBy(p => p).ToList();
        PinPadComPortSelector.Items.Clear();
        PinPadComPortSelector.Items.Add("Auto");
        foreach (var port in ports)
            PinPadComPortSelector.Items.Add(port);
        PinPadComPortSelector.SelectedItem = ports.Contains(savedPort) ? savedPort : "Auto";

        ActiveComPortText.Text = activePort;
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

        if (!int.TryParse(PinPadTimeout.Text, out int timeout))
        {
            ShowStatus("PIN Pad Timeout must be a number.", isError: true);
            return;
        }

        var comPort = PinPadComPortSelector.SelectedItem as string ?? "Auto";

        await Task.Run(() =>
        {
            PinPadStore.SaveSelected(name);

            var s = new StoreConfig();
            s.LoadSettings();
            s.PinPadTimeOut = timeout;
            s.SaveSettings();

            App.Config.SetValue("PinPadComPort", comPort);
        });

        ShowStatus("PIN pad settings saved.");
    }

    private async Task LoadMerchantAsync()
    {
        var ms = await Task.Run(() =>
        {
            var s = new MerchantSettings();
            s.LoadSettings();
            return s;
        });

        /*MerchantId.Text       = ms.MerchantID     ?? string.Empty;*/
        TerminalId.Text       = ms.TerminalID      ?? string.Empty;
        /*TerminalName.Text     = ms.TerminalName    ?? string.Empty;*/
        _clearPassword        = ms.TerminalPassword ?? string.Empty;
        /*TerminalPassword.Text = new string('•', _clearPassword.Length);*/
    }

    private async Task LoadStoreAsync()
    {
        var (sc, lanes, minAmt, maxAmt) = await Task.Run(() =>
        {
            var s = new StoreConfig();
            s.LoadSettings();
            var raw = App.Config.GetValue("AvailableLanes") ?? string.Empty;
            var laneList = string.IsNullOrEmpty(raw)
                ? new List<string>()
                : new List<string>(raw.Split(','));
            var min = App.Config.GetValue("MinAmount") ?? "0";
            var max = App.Config.GetValue("MaxAmount") ?? "9999";
            return (s, laneList, min, max);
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
        MinAmount.Text                = minAmt;
        MaxAmount.Text                = maxAmt;
    }
    

    // ── Save ────────────────────────────────────────────────────────────────

    private async void SaveStore_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var minAmt = MinAmount.Text.Trim();
            var maxAmt = MaxAmount.Text.Trim();
            if (!decimal.TryParse(minAmt, out _) || !decimal.TryParse(maxAmt, out _))
            {
                ShowStatus("Min and Max amounts must be numeric.", isError: true);
                return;
            }

            var branchId   = BranchId.Text.Trim();
            var branchName = BranchName.Text.Trim();
            var lane       = LaneNo.SelectedItem as string ?? string.Empty;
            var confirm    = PinPadConfirmPrompt.IsChecked == true;

            await Task.Run(() =>
            {
                // Load first to preserve ApiKey and PinPadTimeOut (managed in PIN Pad Settings)
                var s = new StoreConfig();
                s.LoadSettings();

                s.BranchID            = branchId;
                s.BranchName          = branchName;
                s.LaneNo              = lane;
                s.PinPadConfirmPrompt = confirm;

                s.SaveSettings();

                App.Config.SetValue("MinAmount", minAmt);
                App.Config.SetValue("MaxAmount", maxAmt);
            });

            ShowStatus("Store settings saved.");
        }
        catch (Exception ex)
        {
            ShowStatus($"Save failed: {ex.Message}", isError: true);
        }
    }
    

    // ── Password show/hide ───────────────────────────────────────────────────

    /*private void ShowPass_Click(object sender, RoutedEventArgs e)
    {
        _showingPass        = !_showingPass;
        ShowPassBtn.Content = _showingPass ? "Hide" : "Show";
        TerminalPassword.Text = _showingPass
            ? _clearPassword
            : new string('•', _clearPassword.Length);
    }*/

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
