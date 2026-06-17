using System.Diagnostics;
using System.IO.Ports;
using PinPad;
using USBClassLibrary;

namespace GoPos.TopupAddon.POS.TSL
{
  public class PinPad
  {
    /// <summary>
    /// --------------------------------
    /// List of supported PinPad Devices
    /// --------------------------------
    /// 
    /// The System would automatically iterate through these devices
    /// to see which one is connected to the system if any.
    /// 
    /// NOTE: 1st come 1st use in the list!
    /// Eg: If multiple PinPads are connected, 
    /// then the 1st matched connected PinPad in the list is used!
    /// </summary>
    private List<SerialDevice> _devices = new List<SerialDevice>()
    {
      new V3P3(),
      new PP1000()
    };

    private SerialDevice _device = null;
    private USBClassLibrary.USBClass.DeviceProperties USBDeviceProperties;

    private static PinPad Instance = null;
    private static readonly object InstanceLock = new object();

    public static PinPad GetInstance()
    {
      if (Instance == null)
      {
        lock (InstanceLock)
        {
          if (Instance == null)
          {
            Instance = new PinPad();
          }
        }
      }
      return Instance;
    }

    private PinPad()
    {
      CheckPinPadConnection();
    }

    public void CheckPinPadConnection()
    {
      // check cache first
      if (_device != null)
      {
        if (!USBClass.GetUSBDevice(_device.VendorID, _device.ProductID,
                                  ref USBDeviceProperties, true, null))
        {
          checkDeviceListForActiveDevice();
        }
      }
      else
      {
        checkDeviceListForActiveDevice();
      }
    }

    // NOTE: This only set once SerialDevice is NOT null!!!
    public string ComPort
    {
      private set;
      get;
    }

    private void checkDeviceListForActiveDevice()
    {
      foreach (SerialDevice dev in _devices)
      {
        if (USBClass.GetUSBDevice(dev.VendorID, dev.ProductID,
                                  ref USBDeviceProperties, true, null))
        {
          _device = dev;
          ComPort = USBDeviceProperties.COMPort;
          break;
        }
      }
    }

    public SerialDevice SerialDevice
    {
      get
      {
        if (_device == null)
        {
          CheckPinPadConnection(); // try to set device if active
        }
        return _device;
      }
    }

    public bool AutoConfigPinPad(ref SerialPort serialPort, string comPort)
    {
      bool IsConfigured = false;

      if (comPort == null)
      {
        throw new System.Exception(String.Format("{0}: COM Port Not Set!", _device.ProductName));
      }
      else
      {
        Console.WriteLine($"\nSet Port {comPort}");
        serialPort = _device.SerialPort(comPort);

        try
        {
          Console.WriteLine("\nTesting BaudRate: " + serialPort.BaudRate);
          _device.OpenPort(ref serialPort);
          if (IsPortWorking())
          {
            IsConfigured = true;
          }
        }
        catch (System.Exception ex)
        {
          Console.WriteLine(ex.ToString());
        }
        finally
        {
          Console.WriteLine($"\nClosing Port {comPort}");
          _device.ClosePort();
        }
      }

      if (IsConfigured) { return true; }

      serialPort = new SerialPort();
      return false;
    }

    public bool IsPortOpened()
    {
      return _device.PinPadSerialPort.IsOpen;
    }

    public bool IsPortWorking()
    {
      return _device.IsCommunicationGood();
    }

    public string RequestUserPhoneNumber(int? timeOut = null)
    {
      return _device.GetUserPhoneInput(timeOut);
    }

    public bool RequestUserPhoneNumberConfirmation(int timeOut, string phoneNumber, string amount)
    {
      return _device.GetUserPhoneConfirmation(timeOut, phoneNumber, amount);
    }
  }
}