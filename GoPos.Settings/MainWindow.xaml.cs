namespace GoPos.Settings;

using System;
using System.Windows;
using System.Windows.Input;
using GoPos.Data;
using GoPos.Settings.Views;

public partial class MainWindow : Window
{
    private const string DeveloperPin = "5678";

    private readonly DeviceConfigView       _deviceView   = new();
    private readonly NetworkingView         _networkView  = new();
    private readonly UserView               _userView     = new();
    private readonly ProductCarrierView     _productView  = new();
    private DeveloperView?                  _devView;

    private bool _devUnlocked;
    private int  _versionClickCount;
    private DateTime _firstClickAt;

    public MainWindow()
    {
        InitializeComponent();

        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        VersionLabel.Text = v != null ? $"v{v.Major}.{v.Minor}.{v.Build}" : "v1.0.0";

        // Auto-navigate to Networking on first run (no merchant ID configured yet)
        if (IsFirstRun())
        {
            NavNetwork.IsChecked = true;
            ContentArea.Content  = _networkView;
        }
        else
        {
            NavDevice.IsChecked = true;
            ContentArea.Content = _deviceView;
        }
    }

    private static bool IsFirstRun()
    {
        try
        {
            var ms = new MerchantSettings();
            ms.LoadSettings();
            return string.IsNullOrEmpty(ms.MerchantID);
        }
        catch { return false; }
    }

    // ── Nav ─────────────────────────────────────────────────────────────────

    private void NavDevice_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentArea == null) return;
        ContentArea.Content = _deviceView;
    }

    private void NavNetwork_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentArea == null) return;
        ContentArea.Content = _networkView;
    }

    private void NavUser_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentArea == null) return;
        _userView.Refresh();
        ContentArea.Content = _userView;
    }

    private void NavProducts_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentArea == null) return;
        _productView.SetDeveloperMode(_devUnlocked);
        ContentArea.Content = _productView;
    }

    private void NavDeveloper_Checked(object sender, RoutedEventArgs e)
    {
        if (ContentArea == null) return;
        ContentArea.Content = _devView;
    }

    // ── Developer mode unlock ────────────────────────────────────────────────

    private void VersionLabel_Click(object sender, MouseButtonEventArgs e)
    {
        if (_devUnlocked) return;

        var now = DateTime.UtcNow;
        if (_versionClickCount == 0 || (now - _firstClickAt).TotalSeconds > 5)
        {
            _versionClickCount = 1;
            _firstClickAt      = now;
            return;
        }

        _versionClickCount++;
        if (_versionClickCount >= 5)
        {
            _versionClickCount = 0;
            ShowPinOverlay();
        }
    }

    private void ShowPinOverlay()
    {
        PinInput.Clear();
        PinError.Visibility = Visibility.Collapsed;
        PinOverlay.Visibility = Visibility.Visible;
        PinInput.Focus();
    }

    private void PinCancel_Click(object sender, RoutedEventArgs e)
    {
        PinOverlay.Visibility = Visibility.Collapsed;
        PinInput.Clear();
    }

    private void PinUnlock_Click(object sender, RoutedEventArgs e)
        => TryUnlock();

    private void PinInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryUnlock();
        if (e.Key == Key.Escape) PinCancel_Click(sender, e);
    }

    private void TryUnlock()
    {
        if (PinInput.Password != DeveloperPin)
        {
            PinError.Visibility = Visibility.Visible;
            PinInput.Clear();
            PinInput.Focus();
            return;
        }

        PinOverlay.Visibility = Visibility.Collapsed;
        PinInput.Clear();

        _devUnlocked = true;
        _devView ??= new DeveloperView(OnLockDeveloper);

        NavDeveloper.Visibility  = Visibility.Visible;
        DevSeparator.Visibility  = Visibility.Visible;
        DevModeIndicator.Visibility = Visibility.Visible;

        NavDeveloper.IsChecked = true;
        ContentArea.Content    = _devView;
    }

    private void OnLockDeveloper()
    {
        _devUnlocked = false;
        NavDeveloper.Visibility  = Visibility.Collapsed;
        DevSeparator.Visibility  = Visibility.Collapsed;
        DevModeIndicator.Visibility = Visibility.Collapsed;
        NavDevice.IsChecked = true;
        ContentArea.Content = _deviceView;
    }
}
