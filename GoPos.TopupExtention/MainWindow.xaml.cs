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
using GoPos.Networking.Dto;
using GoPos.Networking.GoApi;
using GoPos.TopupAddon.HelperServices;
using Microsoft.Extensions.Configuration;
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
        private readonly POS.TSL.PinPad _pinPad;

        private readonly BackgroundWorker _pinPadWorker;
        private readonly BackgroundWorker _topUpWorker;

        private USBClass USBPort;
        private USBClass.DeviceProperties USBDeviceProperties;
        private volatile bool USBPinpadConnected = false;

        public MainWindow(App.TopUpArgs topUpArgs, IGoApiService goApiService)
        {
            _topUpArgs = topUpArgs;
            _goApiService = goApiService;

            InitializeComponent();
            PopulateFieldsFromCliInput();
            AddLogoImage();
            _pinPad = POS.TSL.PinPad.GetInstance();
            
            //If Pin Pad is not connected during initialization, the system would keep prompting user to connect Pin Pad until it's connected or user cancels the operation which would exit the application.
            if (_pinPad.SerialDevice == null)
            {
                
                MessageBox.Show($"Pin pad not connected, please connect and retry", "Device Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Application.Current.Shutdown();
                return;

            }

            _pinPadWorker = new BackgroundWorker();
            _pinPadWorker.DoWork += PinPadWorker_DoWork;
            _pinPadWorker.RunWorkerCompleted += PinPadWorker_RunWorkerCompleted;

            _topUpWorker = new BackgroundWorker();
            _topUpWorker.DoWork += TopUpWorker_DoWork;
            _topUpWorker.RunWorkerCompleted += TopUpWorker_RunWorkerCompleted;

            InitializeUsbDetection();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var windowInteropHelper = new WindowInteropHelper(this);
            var handle = windowInteropHelper.Handle;
            var source = HwndSource.FromHwnd(handle);
            source.AddHook(WndProc);
            USBPort.RegisterForDeviceChange(true, handle);
            CheckPinPadConnection();
        }

        private void InitializeUsbDetection()
        {
            USBPort = new USBClass();
            USBDeviceProperties = new USBClass.DeviceProperties();
            USBPort.USBDeviceAttached += USBPort_USBDeviceAttached;
            USBPort.USBDeviceRemoved += USBPort_USBDeviceRemoved;
            CheckPinPadConnection();
        }

        private void PopulateFieldsFromCliInput()
        {
            string sku = _topUpArgs.sku;
            if (string.IsNullOrEmpty(sku)) return;

            var builder = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("config.json", optional: true);

            var configuration = builder.Build();
            var productEntry = configuration.GetSection($"ProductMap:{sku}").Get<ProductEntry>();

            if (productEntry != null)
            {
                Carrier = productEntry.CarrierName ?? "(-)";
                IglPID = productEntry.IglPid ?? "(-)";
                CarrierTextBox.Text = Carrier;
                AmountTextBox.Text = _topUpArgs.amt;
            }
            else
            {
                MessageBox.Show($"SKU {sku} not found in configuration.", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            ShowModal("Awaiting Phone Number Input...");
            TopUpButton.Visibility = Visibility.Collapsed;
            if (!_pinPadWorker.IsBusy)
            {
                _pinPadWorker.RunWorkerAsync();
            }
        }

        private void TopUpButton_Click(object sender, RoutedEventArgs e)
        {
            var phoneNumber = PhoneTextBox.Text;
            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                MessageBox.Show("Phone number is empty!", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ShowModal("Processing Transaction...");
            if (!_topUpWorker.IsBusy)
            {
                var smsTopupRequest = new SMSTopupRequest
                {
                    ProductId = IglPID,
                    UserId = _topUpArgs.uid,
                    AccountNumber = phoneNumber,
                    Amount = _topUpArgs.amt,
                };
                _topUpWorker.RunWorkerAsync(smsTopupRequest);
            }
        }

        private void PinPadWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            try
            {
                string phoneNumber = EzTopup.Ecr.Client.API.AppRoutines.GetUsersPhoneNumber();
                if (string.IsNullOrEmpty(phoneNumber) || phoneNumber.Length < 7)
                {
                    e.Result = new PinPadResult { Success = false, Message = "Invalid phone number received from PIN pad." };
                    return;
                }

                bool isConfirmed = EzTopup.Ecr.Client.API.AppRoutines.GetUserPhoneConfirmation(30, phoneNumber, _topUpArgs.amt);
                if (isConfirmed)
                {
                    e.Result = new PinPadResult { Success = true, PhoneNumber = phoneNumber };
                }
                else
                {
                    e.Result = new PinPadResult { Success = false, Message = "Phone number not confirmed by user." };
                }
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "An error occurred in the PIN pad worker thread.");
                e.Result = new PinPadResult { Success = false, Message = "A communication error occurred with the PIN pad." };
            }
        }

        private void PinPadWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            HideModal();
            if (e.Result is PinPadResult result)
            {
                if (result.Success)
                {
                    PhoneTextBox.Text = PhoneNumber = result.PhoneNumber;
                    PhoneTextBox.IsReadOnly = true;
                    TopUpButton.Visibility = Visibility.Visible;
                }
                else
                {
                    MessageBox.Show(result.Message, "PIN Pad Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    PhoneTextBox.Text = PhoneNumber = "";
                }
            }
        }

        private void TopUpWorker_DoWork(object sender, DoWorkEventArgs e)
        {
            try
            {
                var request = (SMSTopupRequest)e.Argument;
                var result = _goApiService.SendTopUp(request).GetAwaiter().GetResult();
                e.Result = result;
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "An error occurred in the top-up worker thread.");
                e.Result = null;
            }
        }

        private void TopUpWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            HideModal();
            if (e.Result is ApiResult<VoucherTopDto> result && result.Success && result.Data?.ResponseCode == "00")
            {
                string details = $"Trans ID: {result.Data.TransactionId}\nCarrier: {Carrier}\nAmount: ${_topUpArgs.amt}";
                ShowResultModal(true, "Top-up Successful!", details);
            }
            else
            {
                var errorResult = e.Result as ApiResult<VoucherTopDto>;
                string error = errorResult?.Data?.ResponseMessage ?? errorResult?.Error ?? "An unknown error occurred during the transaction.";
                string code  = errorResult?.Data?.ResponseCode ?? "N/A";
                ShowResultModal(false, "Transaction Failed", $"{error} (Code: {code})");
            }
        }

        private void ShowResultModal(bool isSuccess, string title, string message)
        {
            ResultTitleTb.Text = title;
            ResultMessageTb.Text = message;
            ResultIconCircle.Fill = isSuccess
                ? new SolidColorBrush(Color.FromRgb(40, 167, 69))
                : new SolidColorBrush(Color.FromRgb(220, 53, 69));
            ResultModalOverlay.Visibility = Visibility.Visible;
        }

        private void CloseResultModal_Click(object sender, RoutedEventArgs e)
        {
            ResultModalOverlay.Visibility = Visibility.Collapsed;
            if (ResultTitleTb.Text.Contains("Successful")) Application.Current.Shutdown();
        }

        private void PhoneTextBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Regex.IsMatch(e.Text, @"^[0-9]+$");
        }

        private void ShowModal(string message = "Awaiting Input...")
        {
            PhoneNumberModalOverlayTb.Text = message;
            PhoneNumberModalOverlay.Visibility = Visibility.Visible;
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
            while (!USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID, _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
            {
                USBPinpadConnected = false;
                Log.Debug("Initialization... CheckPinPadConnection: PinPad not found!");
                MessageBoxResult result = MessageBox.Show("PinPad not found, please connect PinPad and try again.", "PinPad State", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Cancel)
                {
                    Application.Current.Shutdown();
                    return;
                }
            }

            USBPinpadConnected = true;
            EzTopup.Ecr.Client.API.AppRoutines.SyncComPort(USBDeviceProperties.COMPort);
            Log.Debug("Initialization... CheckPinPadConnection: PinPad is connected!");
        }

        private void USBPort_USBDeviceAttached(object sender, USBClass.USBDeviceEventArgs e)
        {
            if (!USBPinpadConnected)
            {
                try
                {
                    if (USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID, _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
                    {
                        USBPinpadConnected = true;
                        Log.Debug($"PinPad now connected; COM Port: {USBDeviceProperties.COMPort}");
                        EzTopup.Ecr.Client.API.AppRoutines.SyncComPort(USBDeviceProperties.COMPort);
                        MessageBox.Show("PinPad Connected.", "PinPad Status", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                catch (System.Exception ex)
                {
                    Log.Error(ex, "Error during USB device attachment.");
                    MessageBox.Show("Unable to connect PinPad!", "PinPad Exception", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void USBPort_USBDeviceRemoved(object sender, USBClass.USBDeviceEventArgs e)
        {
            try
            {
                if (USBPinpadConnected)
                {
                    if (!USBClass.GetUSBDevice(_pinPad.SerialDevice.VendorID, _pinPad.SerialDevice.ProductID, ref USBDeviceProperties, true, null))
                    {
                        USBPinpadConnected = false;
                        Log.Debug("PinPad is disconnected!");
                        MessageBox.Show("PinPad is disconnected, please re-connect PinPad!", "PinPad State", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Error during USB device removal.");
                MessageBox.Show("Unknown Error, PinPad Disconnected Event!", "PinPad Exception", MessageBoxButton.OK, MessageBoxImage.Error);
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
        public bool Success { get; set; }
        public string PhoneNumber { get; set; }
        public string Message { get; set; }
    }
}