using System;
using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using GoPos.Data;
using GoPos.Data.Services;
using GoPos.Networking.Dto;
using GoPos.Networking.GoApi;
using GoPos.TopupExtention;
using GoPos.TopupExtention.Services;
using GoPos.TopupExtention.POS.TSL;
using Serilog;
using USBClassLibrary;
using PinPad = GoPos.TopupAddon.POS.TSL.PinPad;
using Uri = System.Uri;

namespace GoPos.TopupAddon
{
    public partial class MainWindow : Window
    {
        private string Carrier { get; set; }
        private string IglPID { get; set; }
        private string PhoneNumber { get; set; }
        private readonly App.TopUpArgs _topUpArgs;
        private readonly IGoApiService _goApiService;
        private readonly IConfigRepository _config;
        private readonly POS.TSL.PinPad _pinPad;

        private readonly UpdateService     _updateService;
        private readonly BackgroundWorker  _pinPadWorker;
        private readonly BackgroundWorker  _topUpWorker;

        private USBClass USBPort;
        private USBClass.DeviceProperties USBDeviceProperties;
        private volatile bool USBPinpadConnected = false;

        public MainWindow(App.TopUpArgs topUpArgs, IGoApiService goApiService, IConfigRepository config, UpdateService updateService)
        {
            Log.Debug("MainWindow initializing — UID: {Uid}, Amount: {Amount}, SKU: {Sku}",
                topUpArgs.uid, topUpArgs.amt, topUpArgs.sku);

            _topUpArgs     = topUpArgs;
            _goApiService  = goApiService;
            _config        = config;
            _updateService = updateService;

            InitializeComponent();
            PopulateFieldsFromCliInput();
            AddLogoImage();

            _pinPad = POS.TSL.PinPad.GetInstance();
            Log.Debug("PIN pad singleton acquired — device present: {Present}", _pinPad.SerialDevice != null);

            if (_pinPad.SerialDevice == null)
            {
                Log.Error("PIN pad serial device is null on MainWindow init — shutting down");
                MessageBox.Show($"Pin pad not connected, please connect and retry",
                    "Device Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
                return;
            }

            _pinPadWorker = new BackgroundWorker();
            _pinPadWorker.DoWork             += PinPadWorker_DoWork;
            _pinPadWorker.RunWorkerCompleted  += PinPadWorker_RunWorkerCompleted;

            _topUpWorker = new BackgroundWorker();
            _topUpWorker.DoWork             += TopUpWorker_DoWork;
            _topUpWorker.RunWorkerCompleted  += TopUpWorker_RunWorkerCompleted;

            Log.Debug("BackgroundWorkers initialized — initializing USB detection");
            InitializeUsbDetection();
            Log.Information("MainWindow initialized");
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            Log.Debug("OnSourceInitialized — registering for WM_DEVICECHANGE");
            base.OnSourceInitialized(e);
            var windowInteropHelper = new WindowInteropHelper(this);
            var handle = windowInteropHelper.Handle;
            var source = HwndSource.FromHwnd(handle);
            source.AddHook(WndProc);
            USBPort.RegisterForDeviceChange(true, handle);
        }

        private void InitializeUsbDetection()
        {
            Log.Verbose("Setting up USBClass event handlers");
            USBPort = new USBClass();
            USBDeviceProperties = new USBClass.DeviceProperties();
            USBPort.USBDeviceAttached += USBPort_USBDeviceAttached;
            USBPort.USBDeviceRemoved  += USBPort_USBDeviceRemoved;
            CheckPinPadConnection();
        }

        private void PopulateFieldsFromCliInput()
        {
            string sku = _topUpArgs.sku;
            Log.Debug("Populating fields from CLI — SKU: {Sku}", sku);

            if (string.IsNullOrEmpty(sku))
            {
                Log.Warning("SKU is empty — cannot populate product fields");
                return;
            }

            var pluConfig = new GoPos.Data.PluConfig();
            pluConfig.LoadSettings();
            var match = pluConfig.ConfigData.FirstOrDefault(
                p => string.Equals(p.PluCode, sku, StringComparison.OrdinalIgnoreCase));

            if (match != null)
            {
                Carrier = match.CarrierName  ?? "(-)";
                IglPID  = match.IGLProductId ?? "(-)";
                Log.Information("Product resolved — SKU: {Sku}, Carrier: {Carrier}, IglPid: {IglPid}, IsDtu: {IsDtu}",
                    sku, Carrier, IglPID, match.IsDtu);
                CarrierTextBox.Text = Carrier;
                // DTU products use the amount the POS passes on the CLI; fixed-amount products use the stored value
                AmountTextBox.Text  = match.IsDtu
                    ? _topUpArgs.amt
                    : match.Amount?.ToString("F2") ?? _topUpArgs.amt;
            }
            else
            {
                Log.Warning("SKU {Sku} not found in PluConfig table — shutting down", sku);
                ErrorLog.Write("Application Error", $"SKU {sku} not found in PluConfig table");
                MessageBox.Show($"SKU {sku} not found in configuration.",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                Application.Current.Shutdown();
            }
        }

        private void AddLogoImage()
        {
            var logo = new Image { Width = 120, Height = 120, Stretch = Stretch.Uniform };
            logo.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/massy_logo.png", UriKind.Absolute));
            LogoPanel.Children.Insert(0, logo);
        }

        private void EnterPhoneButton_Click(object sender, RoutedEventArgs e)
        {
            Log.Information("Phone entry requested — launching PIN pad worker");
            ShowModal("Awaiting Phone Number Input...");
            TopUpButton.Visibility = Visibility.Collapsed;
            if (!_pinPadWorker.IsBusy)
            {
                _pinPadWorker.RunWorkerAsync();
            }
            else
            {
                Log.Warning("PIN pad worker already busy — ignoring request");
            }
        }

        private void TopUpButton_Click(object sender, RoutedEventArgs e)
        {
            var phoneNumber = PhoneTextBox.Text;

            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                Log.Warning("Top-up attempted with empty phone number");
                MessageBox.Show("Phone number is empty!", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Enforce configured min/max amount limits
            if (decimal.TryParse(_topUpArgs.amt, out var amount))
            {
                var minStr = _config.GetValue("MinAmount");
                var maxStr = _config.GetValue("MaxAmount");

                if (decimal.TryParse(minStr, out var min) && amount < min)
                {
                    Log.Warning("Amount {Amount} is below configured minimum {Min}", amount, min);
                    MessageBox.Show($"Amount ${amount:F2} is below the minimum of ${min:F2}.",
                        "Amount Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                if (decimal.TryParse(maxStr, out var max) && amount > max)
                {
                    Log.Warning("Amount {Amount} exceeds configured maximum {Max}", amount, max);
                    MessageBox.Show($"Amount ${amount:F2} exceeds the maximum of ${max:F2}.",
                        "Amount Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Log.Debug("Amount {Amount} validated — min: {Min}, max: {Max}",
                    amount, minStr ?? "none", maxStr ?? "none");
            }
            else
            {
                Log.Warning("Could not parse amount '{Amount}' for min/max validation", _topUpArgs.amt);
            }

            // Mask phone number in non-verbose logs to avoid PII in log files
            Log.Information("Top-up initiated — Phone: {Phone}, Amount: {Amount}, SKU: {Sku}",
                new string('*', phoneNumber.Length), _topUpArgs.amt, _topUpArgs.sku);
            Log.Verbose("Top-up full details — Phone: {Phone}, UID: {Uid}, ProductId: {ProductId}",
                phoneNumber, _topUpArgs.uid, IglPID);

            ShowModal("Processing Transaction...");
            if (!_topUpWorker.IsBusy)
            {
                var smsTopupRequest = new SMSTopupRequest
                {
                    ProductId     = IglPID,
                    UserId        = _topUpArgs.uid,
                    AccountNumber = phoneNumber,
                    Amount        = _topUpArgs.amt,
                };
                _topUpWorker.RunWorkerAsync(smsTopupRequest);
            }
            else
            {
                Log.Warning("Top-up worker already busy — ignoring request");
            }
        }

        private void PinPadWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            Log.Debug("PIN pad worker started");
            try
            {
                var savedPort  = _config.GetValue("PinPadComPort");
                var activePort = !string.IsNullOrEmpty(savedPort) && savedPort != "Auto"
                                 ? savedPort
                                 : _pinPad.ComPort;
                if (!string.IsNullOrEmpty(activePort))
                {
                    AppRoutines.SyncComPort(activePort);
                    _config.SetValue("ActiveComPort", activePort);
                }

                string phoneNumber = AppRoutines.GetUsersPhoneNumber();
                Log.Debug("Phone number received from PIN pad — length: {Length}", phoneNumber?.Length ?? 0);

                if (string.IsNullOrEmpty(phoneNumber) || phoneNumber.Length < 7)
                {
                    Log.Warning("Invalid phone number from PIN pad — '{Phone}' (length {Len})",
                        string.IsNullOrEmpty(phoneNumber) ? "<empty>" : "***", phoneNumber?.Length ?? 0);
                    e.Result = new PinPadResult { Success = false,
                        Message = "Invalid phone number received from PIN pad." };
                    return;
                }

                Log.Verbose("Requesting phone confirmation — Phone: {Phone}, Amount: {Amount}",
                    phoneNumber, _topUpArgs.amt);
                bool isConfirmed = AppRoutines
                    .GetUserPhoneConfirmation(30, phoneNumber, _topUpArgs.amt);
                Log.Debug("Phone confirmation result: {Confirmed}", isConfirmed);

                e.Result = isConfirmed
                    ? new PinPadResult { Success = true, PhoneNumber = phoneNumber }
                    : new PinPadResult { Success = false,
                        Message = "Phone number not confirmed by user." };
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "PIN pad worker encountered an error");
                ErrorLog.Write("Extension Error", $"PIN pad communication error: {ex.GetType().Name}: {ex.Message}");
                e.Result = new PinPadResult { Success = false,
                    Message = "A communication error occurred with the PIN pad." };
            }
        }

        private void PinPadWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            HideModal();
            if (e.Result is PinPadResult result)
            {
                Log.Information("PIN pad worker completed — Success: {Success}", result.Success);
                if (result.Success)
                {
                    PhoneTextBox.Text      = PhoneNumber = result.PhoneNumber;
                    PhoneTextBox.IsReadOnly = true;
                    TopUpButton.Visibility  = Visibility.Visible;
                    Log.Debug("Phone number accepted and top-up button revealed");
                }
                else
                {
                    Log.Warning("PIN pad rejected — {Message}", result.Message);
                    MessageBox.Show(result.Message, "PIN Pad Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    PhoneTextBox.Text = PhoneNumber = "";
                }
            }
            else
            {
                Log.Error("PIN pad worker returned unexpected result type: {Type}",
                    e.Result?.GetType().Name ?? "null");
            }
        }

        private void TopUpWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            Log.Debug("Top-up worker started");
            try
            {
                var request = (SMSTopupRequest)e.Argument;
                Log.Verbose("Sending top-up request — ProductId: {ProductId}, Amount: {Amount}",
                    request.ProductId, request.Amount);

                var result = _goApiService.SendTopUp(request).GetAwaiter().GetResult();
                Log.Debug("SendTopUp completed — Success: {Success}, Code: {Code}",
                    result.Success, result.Data?.ResponseCode);
                e.Result = result;
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Top-up worker encountered an error");
                e.Result = null;
            }
        }

        private void TopUpWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            HideModal();
            if (e.Result is ApiResult<VoucherTopDto> result && result.Success
                && result.Data?.ResponseCode == "00")
            {
                Log.Information("Top-up successful — TransactionId: {TxId}, Carrier: {Carrier}, Amount: {Amount}",
                    result.Data.TransactionId, Carrier, _topUpArgs.amt);
                string details = $"Trans ID: {result.Data.TransactionId}\nCarrier: {Carrier}\nAmount: ${_topUpArgs.amt}";
                ShowResultModal(true, "Top-up Successful!", details);
            }
            else
            {
                var errorResult = e.Result as ApiResult<VoucherTopDto>;
                string error = errorResult?.Data?.ResponseMessage
                    ?? errorResult?.Error
                    ?? "An unknown error occurred during the transaction.";
                string code  = errorResult?.Data?.ResponseCode ?? "N/A";
                Log.Warning("Top-up failed — Code: {Code}, Message: {Message}", code, error);
                ErrorLog.Write("API Error", $"Top-up failed — Code: {code}, Message: {error}");
                ShowResultModal(false, "Transaction Failed", $"{error} (Code: {code})");
            }
        }

        private void ShowResultModal(bool isSuccess, string title, string message)
        {
            ResultTitleTb.Text   = title;
            ResultMessageTb.Text = message;
            ResultIconCircle.Fill = isSuccess
                ? new SolidColorBrush(Color.FromRgb(40, 167, 69))
                : new SolidColorBrush(Color.FromRgb(220, 53, 69));
            ResultModalOverlay.Visibility = Visibility.Visible;
        }

        private void CloseResultModal_Click(object sender, RoutedEventArgs e)
        {
            ResultModalOverlay.Visibility = Visibility.Collapsed;
            if (!ResultTitleTb.Text.Contains("Successful"))
                return;

            Log.Information("Transaction acknowledged — checking for pending update");

            if (_updateService.IsUpdateReady)
            {
                var answer = MessageBox.Show(
                    $"GoPos v{_updateService.PendingVersion} is ready to install.\n\nApply update and close?",
                    "Update Available",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (answer == MessageBoxResult.Yes)
                {
                    Log.Information("User approved update to v{Version}", _updateService.PendingVersion);
                    _updateService.ApplyAndExit();
                    return;
                }

                Log.Information("User deferred update — closing normally");
            }

            Application.Current.Shutdown();
        }

        private void PhoneTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Regex.IsMatch(e.Text, @"^[0-9]+$");
        }

        private void ShowModal(string message = "Awaiting Input...")
        {
            PhoneNumberModalOverlayTb.Text       = message;
            PhoneNumberModalOverlay.Visibility   = Visibility.Visible;
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
            PhoneNumberModalOverlay.BeginAnimation(OpacityProperty, fadeIn);
        }

        private void HideModal()
        {
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
            fadeOut.Completed += (s, a) => PhoneNumberModalOverlay.Visibility = Visibility.Collapsed;
            PhoneNumberModalOverlay.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void PhoneTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                EnterPhoneButton_Click(EnterPhoneButton, null);
                e.Handled = true;
            }
        }

        private void PhoneTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            // This method is intentionally left empty.
        }

        private void ConfirmButton_OnClick(object sender, RoutedEventArgs e)
        {
            // This method is intentionally left empty.
        }

        private void CheckPinPadConnection()
        {
            Log.Debug("Checking PIN pad connection — VID: {Vid}, PID: {Pid}",
                _pinPad.SerialDevice.VendorID, _pinPad.SerialDevice.ProductID);

            while (!USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID,
                       _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
            {
                USBPinpadConnected = false;
                Log.Warning("PIN pad not found during connection check — prompting user");
                MessageBoxResult result = MessageBox.Show(
                    "PinPad not found, please connect PinPad and try again.",
                    "PinPad State", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Cancel)
                {
                    Log.Information("User cancelled PIN pad connection — shutting down");
                    Application.Current.Shutdown();
                    return;
                }
            }

            USBPinpadConnected = true;
            var detectedPort = USBDeviceProperties.COMPort;
            var overridePort = _config.GetValue("PinPadComPort");
            var activePort   = !string.IsNullOrEmpty(overridePort) && overridePort != "Auto"
                               ? overridePort : detectedPort;
            Log.Information("PIN pad connected — COM port: {ComPort} (override: {Override})",
                detectedPort, overridePort ?? "none");
            AppRoutines.SyncComPort(activePort);
            _config.SetValue("ActiveComPort", activePort);
        }

        private void USBPort_USBDeviceAttached(object sender, USBClass.USBDeviceEventArgs e)
        {
            Log.Debug("USB device attached event");
            if (!USBPinpadConnected)
            {
                try
                {
                    if (USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID,
                            _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
                    {
                        USBPinpadConnected = true;
                        var detectedPortR = USBDeviceProperties.COMPort;
                        var overridePortR = _config.GetValue("PinPadComPort");
                        var activePortR   = !string.IsNullOrEmpty(overridePortR) && overridePortR != "Auto"
                                            ? overridePortR : detectedPortR;
                        Log.Information("PIN pad reconnected — COM port: {ComPort} (override: {Override})",
                            detectedPortR, overridePortR ?? "none");
                        AppRoutines.SyncComPort(activePortR);
                        _config.SetValue("ActiveComPort", activePortR);
                        MessageBox.Show("PinPad Connected.", "PinPad Status",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        Log.Debug("USB attach event but target PIN pad not matched");
                    }
                }
                catch (System.Exception ex)
                {
                    Log.Error(ex, "Error processing USB device attachment");
                    MessageBox.Show("Unable to connect PinPad!", "PinPad Exception",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void USBPort_USBDeviceRemoved(object sender, USBClass.USBDeviceEventArgs e)
        {
            Log.Debug("USB device removed event");
            try
            {
                if (USBPinpadConnected)
                {
                    if (!USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID,
                            _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
                    {
                        USBPinpadConnected = false;
                        Log.Warning("PIN pad disconnected");
                        MessageBox.Show("PinPad is disconnected, please re-connect PinPad!",
                            "PinPad State", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Error processing USB device removal");
                MessageBox.Show("Unknown Error, PinPad Disconnected Event!", "PinPad Exception",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            USBPort.ProcessWindowsMessage(msg, wParam, lParam, ref handled);
            return IntPtr.Zero;
        }
    }

    public class PinPadResult
    {
        public bool   Success     { get; set; }
        public string PhoneNumber { get; set; }
        public string Message     { get; set; }
    }
}
