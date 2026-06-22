using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Reflection;
using EzTopup.Ecr.Client.API;
using EzTopup.Ecr.Client.Objects;
using Serilog;
//using System.ServiceModel.Configuration;
//using System.Windows.Forms;


namespace GoPos.TopupExtention.POS.TSL
{
    class AppRoutines
    {
        private const string BMOBILE = "Bmobile";

        private const string DIGICEL = "Digicel";
        /*public static EzStorageORM.StoreConfig STORE_SETTINGS = null;
        public static MerchantSettings MERCHANT_SETTINGS = null;*/
        private static ConfigObject CONFIG = null;

        private static string CONFIG_PATH = null;
        public static string ServiceUrl { get; set; } = null;
        private static string _comPort = null;
        private static int? _baudRate = null;
        private static int? _dataBits = null;
        private static StopBits? _stopBits = null;

        private static Parity? _parity = null;

        private static readonly Serializer serializer = new Serializer();
        private static string _terminalPwd = null;
        private static string _terminalId = null;

        private static string _terminalName = null;

        //    private static EzTopupServiceClient PROXY = null;
        public static string EndpointName = null;
        private static string _branchName = null;

        private static string _guid = null;
        private static bool _isLoggedIn = false;

        private static string _branchID = null;
        private static string _laneNumber = null;
        private static string _apiKey = null;
        private static int? _pinPadTimeOut;

        private static bool _hasConfirmationPrompt;

        //private static PluConfiguration CarrierSection;
        private static string BMOBILE_STORE_PLU = null;
        private static string DIGICEL_STORE_PLU = null;
        private static string IGL_DIGICEL_CODE = null;
        private static string IGL_BMOBILE_CODE = null;
        public static decimal TOPUP_MIN_LIMIT = -1;
        public static decimal TOPUP_MAX_LIMIT = -1;
        public static uint DEVICE_VID = 0;
        public static uint DEVICE_PID = 0;
        public static string STORE_CONFIG_SECTION = "StoreSettings";
        public static bool DEV_MODE = true;
        
        
        private static GoPos.TopupAddon.POS.TSL.PinPad _pinPad= GoPos.TopupAddon.POS.TSL.PinPad.GetInstance();

        //    private static readonly ILog Log = LogManager.GetLogger(typeof(AppRoutines));
        internal enum ConfigType
        {
            PinPad,
            User,
            System
        };

        static AppRoutines()
        {
            string company = ((AssemblyCompanyAttribute)Attribute.GetCustomAttribute(Assembly.GetEntryAssembly(), typeof(AssemblyCompanyAttribute), false)).Company;
            string product = ((AssemblyProductAttribute)Attribute.GetCustomAttribute(Assembly.GetEntryAssembly(), typeof(AssemblyProductAttribute), false)).Product;
            string appdata = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), company, product));
            Directory.CreateDirectory(appdata); // creates directory if it does not exist

            CONFIG_PATH = Path.Combine(appdata, "config.dat");

            if (ConfigExists())
            {
                try
                {
                    CONFIG = serializer.DeSerializeConfig(CONFIG_PATH);
                    RefreshObjects();
                }
                catch (Exception ex)
                {
                    Debug.Print(ex.Message);
                    File.Delete(CONFIG_PATH);
                    CONFIG = new ConfigObject();
                }
            }
            else
            {
                CONFIG = new ConfigObject();
            }
        }


        #region Public Methods - Exposed API Functions


        private static ConfigObject AutoConfigurePinPad(string ComPort)
        {
            SerialPort sPort = null;
            try
            {
                Log.Debug($"Attempting to auto-configure PIN Pad on {ComPort}...");
                if (_pinPad.AutoConfigPinPad(ref sPort, ComPort))
                {
                    Log.Information($"PIN Pad configured successfully on {sPort.PortName}.");
                    return new ConfigObject
                    {
                        ComPort = sPort.PortName,
                        BaudRate = sPort.BaudRate,
                        DataBits = sPort.DataBits,
                        StopBit = sPort.StopBits,
                        ParityFlag = sPort.Parity
                    };
                }
                else
                {
                    Log.Warning($"Failed to auto-configure PIN Pad on {ComPort}.");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"An exception occurred during PIN Pad auto-configuration on {ComPort}.");
                return null;
            }
        }
        

        public static string GetUsersPhoneNumber()
        {
            string phoneNumber = null;

            try
            {
                if (!IsPinPadConfigured())
                {
                    Log.Error("GetUsersPhoneNumber API: PinPad is not configured.");
                    return null;
                }

                Log.Debug("GetUsersPhoneNumber API: Checking if Port is Opened...");

                if (!_pinPad.IsPortOpened())
                {
                    Log.Debug("GetUsersPhoneNumber API: Port is Closed.");
                    Log.Debug("GetUsersPhoneNumber API: Opening Port...");
                    //Console.WriteLine("opening port");
                    OpenPort();
                    //Console.WriteLine("Ran OpenPort()");
                }

                Log.Debug("GetUsersPhoneNumber API: Port is Opened.");
                phoneNumber = _pinPad.RequestUserPhoneNumber(PinPadTimeOut);
            }
            finally
            {
                ClosePort();
            }

            return phoneNumber;
        }

        public static bool GetUserPhoneConfirmation(int timeOut, string phone, string amount)
        {
            bool userConfirmation = false;

            try
            {
                if (!IsPinPadConfigured())
                {
                    Log.Error("GetUserPhoneConfirmation API: PinPad is not configured.");
                    return false;
                }

                if (!_pinPad.IsPortOpened())
                {
                    OpenPort();
                }

                userConfirmation = _pinPad.RequestUserPhoneNumberConfirmation(timeOut, phone, amount);
            }
            finally
            {
                ClosePort();
            }

            return userConfirmation;
        }

        public static void RefreshObjects()
        {
            if (ConfigExists())
            {
                try
                {
                    CONFIG = serializer.DeSerializeConfig(CONFIG_PATH);
                    ComPort = CONFIG.ComPort;
                    BaudRate = CONFIG.BaudRate;
                    DataBits = CONFIG.DataBits;
                    StopBit = CONFIG.StopBit;
                    ParityFlag = CONFIG.ParityFlag;

                    if (ComPort != null && BaudRate != null && DataBits != null && StopBit != null && ParityFlag != null)
                    {
                        SerialPort _sPort = new SerialPort()
                        {
                            PortName = ComPort,
                            BaudRate = (int)BaudRate,
                            DataBits = (int)DataBits,
                            Parity = (Parity)ParityFlag,
                            StopBits = (StopBits)StopBit
                        };
                        _pinPad.SerialDevice.SetSerialPort(_sPort);
                    }
                }
                catch (Exception ex)
                {
                    Debug.Print(ex.Message);
                }
            }
        }

        public static bool IsPinPadConfigured()
        {
            RefreshObjects();

            if (ComPort == null || BaudRate == null || DataBits == null || StopBit == null || ParityFlag == null)
            {
                return false;
            }

            return true;
        }

        #endregion


        #region Private Methods


        private static bool ConfigExists()
        {
            if (!File.Exists(CONFIG_PATH))
            {
                return false;
            }
            return true;
        }

        internal static void SyncComPort(string _comPort)
        {
            Log.Debug($"SyncComPort called for {_comPort}. Current COM Port is {ComPort}.");
            if (string.IsNullOrEmpty(ComPort) || ComPort.Trim().ToLower() != _comPort.Trim().ToLower())
            {
                Log.Information($"New PIN Pad COM Port detected: {_comPort}. Re-configuring...");
                var newConfig = AutoConfigurePinPad(_comPort);
                if (newConfig != null)
                {
                    UpdateConfig(newConfig, ConfigType.PinPad);
                }
            }
            else
            {
                Log.Debug("SyncComPort API: Ports are in-sync.");
            }
        }

      

        internal static void UpdateConfig(ConfigObject obj, ConfigType type)
        {
            ConfigObject newConfig = CONFIG ?? new ConfigObject();

            switch (type)
            {
                case ConfigType.PinPad:
                    newConfig.ComPort = obj.ComPort;
                    newConfig.BaudRate = obj.BaudRate;
                    newConfig.DataBits = obj.DataBits;
                    newConfig.StopBit = obj.StopBit;
                    newConfig.ParityFlag = obj.ParityFlag;
                    break;
                default:
                    break;
            }

            serializer.SerializeConfig(CONFIG_PATH, newConfig);
            CONFIG = newConfig;
            RefreshObjects();
        }

        #endregion

        #region Config Attributes

        public static string ComPort
        {
            private set { _comPort = value; }
            get { return _comPort; }
        }

        public static int? BaudRate
        {
            private set { _baudRate = value; }
            get { return _baudRate; }
        }

        public static int? DataBits
        {
            private set { _dataBits = value; }
            get { return _dataBits; }
        }

        public static StopBits? StopBit
        {
            private set { _stopBits = value; }
            get { return _stopBits; }
        }

        public static Parity? ParityFlag
        {
            private set { _parity = value; }
            get { return _parity; }
        }

        public static int? PinPadTimeOut
        {
            get { return _pinPadTimeOut; }
            set { _pinPadTimeOut = value; }
        }

        #endregion
   
        internal static void SetPinPadTimeout(int timeout)
        {
            PinPadTimeOut = timeout;
        }
        
        internal static void OpenPort()
        {

            if (true)
            {
                Log.Debug(string.Format("OpenPort API ==> ComPort: {0}, BaudRate: {1}, DataBits: {2}", ComPort, (int)BaudRate, (int)DataBits));
            }

            SerialPort port = new SerialPort()
            {
                PortName = ComPort,
                BaudRate = (int)BaudRate,
                DataBits = (int)DataBits,
                Parity = (Parity)ParityFlag,
                StopBits = (StopBits)StopBit
            };

           _pinPad.SerialDevice.OpenPort(ref port);
        }

        internal static void ClosePort()
        {
           _pinPad.SerialDevice.ClosePort();
        }
    }

}