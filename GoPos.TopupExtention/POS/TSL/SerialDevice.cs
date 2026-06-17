using System;
using System.CodeDom;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading;

namespace PinPad
{
  public abstract class SerialDevice : IPinPad
  {
    private readonly static int THREAD_SLEEP = 300; //300ms
    private static SerialPort serialPort = new SerialPort();
    private static string PORT_DATA = String.Empty;
    protected static StringBuilder Packet = new StringBuilder();

    protected static readonly char ACK = '\x0006';
    protected static readonly char NAK = '\x0015';
    protected static readonly char STX = '\x0002';
    protected static readonly char ETX = '\x0003';
    protected static readonly char EOT = '\x0004';
    protected static readonly char SI = '\x000F';
    protected static readonly char SO = '\x000E';
    protected static readonly char SUB = '\x001A';
    protected static readonly char FS = '\x001C';
    protected static readonly char NUL = '\x0000';

    public SerialDevice()
    {
      PinPadSerialPort = new SerialPort();
    }

    public abstract uint ProductID { get; }
    public abstract uint VendorID { get; }
    public abstract string ProductName { get; }
    public abstract SerialPort SerialPort(string comPort);
    public abstract string GetUserPhoneInput(int? timeOut = null);
    public abstract bool GetUserPhoneConfirmation(int timeOut, string phoneNumber, string amount);
    public abstract bool IsCommunicationGood();
    public abstract bool WaitOnResponse(long timeOutSecs = 0);
    public abstract char CalculateChecksum(string data);
    public abstract void DevicePortReceivedData(object sender, SerialDataReceivedEventArgs e);

    public override string ToString()
    {
      return String.Format(@"
  [SerialDevice]
  Product ID: {0}
  Vendor ID: {1}
  Product Name: {2}
", UInt2HexStr(ProductID), UInt2HexStr(VendorID), ProductName);
    }

    public void OpenPort(ref SerialPort serialPort)
    {
      try
      {
        ClosePort();
        PinPadSerialPort = serialPort;
        PinPadSerialPort.DataReceived += new SerialDataReceivedEventHandler(DevicePortReceivedData);
        PinPadSerialPort.Handshake = Handshake.None;
        PinPadSerialPort.Open();
      }
      catch (Exception ex)
      {
        Console.WriteLine(ex.Message);
      }
    }

    public void ClosePort()
    {
      if (PinPadSerialPort.IsOpen)
      {
        PinPadSerialPort.Close();
      }
    }

    protected void PortWrite(string data)
    {
      Delay();
      PinPadSerialPort.Write(data);
    }

    protected void PortWrite(char[] data)
    {
      Delay();
      PinPadSerialPort.Write(data, 0, data.Length);
    }

    protected void PortWrite(char data)
    {
      string buff = String.Empty;
      char[] dataArr;

      buff += data;
      dataArr = buff.ToCharArray();
      Delay();
      PinPadSerialPort.Write(dataArr, 0, dataArr.Length);
    }

    protected void ClearPacketBuffer()
    {
      Packet.Clear();
      Packet.Length = 0;
    }

    protected void ClearPortData()
    {
      PortDataRecv = String.Empty;
    }

    protected uint Str2Uint(string data)
    {
      return uint.Parse(data, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }

    protected string UInt2HexStr(uint data)
    {
      return data.ToString("X4");
    }

    protected string Char2Hex(char data)
    {
      return string.Format("{0:x2}", Convert.ToUInt32(data));
    }

    public void SetSerialPort(SerialPort serialPort)
    {
      PinPadSerialPort = serialPort;
    }

    protected string PortDataRecv
    {
      set { PORT_DATA = value; }
      get { return PORT_DATA; }
    }

    public SerialPort PinPadSerialPort
    {
      get { return serialPort; }
      private set { serialPort = value; }
    }

    protected void Delay(int secs = 0, int pointSeconds = 0)
    {
      int ms = THREAD_SLEEP;
      int milliPoints = pointSeconds * 100;

      if (secs != 0 || pointSeconds != 0)
      {
        ms = (secs * 1000) + milliPoints;
      }
      Thread.Sleep(ms);
    }

    protected string Ascii2Hex(string data)
    {
      byte[] _bytes = Encoding.Default.GetBytes(data);
      string Hex = String.Empty;

      Hex = BitConverter.ToString(_bytes).ToLower();
      Hex = Hex.Replace("-", "");

      return Hex;
    }

    protected byte[] Hex2Byte(string hex)
    {
      hex = hex.Replace("-", "");
      byte[] raw = new byte[hex.Length / 2];
      for (int i = 0; i < raw.Length; i++)
      {
        raw[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
      }
      return raw;
    }
  }
}
