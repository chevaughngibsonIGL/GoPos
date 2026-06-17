using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using System.Threading.Tasks;

namespace PinPad
{
  /**
   * Castle's PinPad - Model V3P3 (Vega3000 platform)
   */

  public class V3P3 : SerialDevice
  {
    private long TIME_OUT;
    private long CURRENT_TIME;
    private readonly int THREAD_SLEEP = 300; //300ms
    private readonly long DEFAULT_TIMEOUT = 30000; //30 secs
    private const int TRUTHY = 1;

    private enum MsgType
    { PROMPT, CONFIRM, RESPONSE, DISPLAY };

    public V3P3()
    { }

    #region V3P3 internals

    // Flushes PortDataRecv and Packet Buffer
    private void FlushRx()
    {
      ClearPacketBuffer();
      ClearPortData();
    }

    private void DebugPacketBuffer(string customMsg = "")
    {
      Console.WriteLine(@"
---------------------
 Debug Packet Buffer
---------------------
");

      if (!string.IsNullOrEmpty(customMsg))
      {
        Console.WriteLine(" @{0}", customMsg);
      }

      Console.WriteLine(" [Packet Buffer]\n  # Length -> {0}\n  # Data -> {1}", Packet.Length, Packet.ToString());
      Console.WriteLine(" [Port Recv Data Buffer]\n  # Length -> {0}\n  # Data -> {1}", PortDataRecv.Length, PortDataRecv);
      Console.WriteLine("---------------------");
    }

    private void SendMsg2PinPad(MsgType msgType, string msg, int length = 0)
    {
      const int COMMAND_DATA_WIDTH = 8;
      const int BYTE_SIZE = 2;
      const char NULL_CHAR = '0';
      string tempPacket = string.Empty; // placeholder for crc calculation
      int crc = 0; // placeholder for crc calculation
      StringBuilder packet = new StringBuilder();

      packet.Append(Char2Hex(STX));

      string command = Ascii2Hex(msgType.ToString().ToLower());
      int commandSize = command.Length / BYTE_SIZE;

      if (commandSize != COMMAND_DATA_WIDTH && commandSize < COMMAND_DATA_WIDTH)
      {
        int padSize = COMMAND_DATA_WIDTH - commandSize;
        string padding = new String(NULL_CHAR, padSize * BYTE_SIZE);
        command += padding;
      }

      packet.Append(command);
      packet.Append(Char2Hex(FS));

      string subCommand = Ascii2Hex(msg);
      if (msgType == MsgType.PROMPT)
      {
        int msgSize = msg.Length / BYTE_SIZE;
        if (msgSize != COMMAND_DATA_WIDTH && msgSize < COMMAND_DATA_WIDTH)
        {
          int padSize = COMMAND_DATA_WIDTH - msgSize;
          string padding = new String(NULL_CHAR, padSize * BYTE_SIZE);
          subCommand += padding;
        }
        packet.Append(subCommand);
      }
      else
      {
        packet.Append(Ascii2Hex(msg));
      }

      packet.Append(Char2Hex(FS));

      if (length == 0)
      {
        // get length from msg
        packet.Append(msg.Length.ToString(String.Format("x{0}", BYTE_SIZE)));
      }
      else
      {
        // used length specified; Eg: phone number prompt
        packet.Append(length.ToString(String.Format("x{0}", BYTE_SIZE)));
      }
      packet.Append(Char2Hex(ETX));

      tempPacket = packet.ToString() + crc.ToString(String.Format("x{0}", BYTE_SIZE)); // placeholder for CRC calculation
      crc = CalculateChecksum(tempPacket);
      packet.Append(crc.ToString(String.Format("x{0}", BYTE_SIZE)));

      Console.WriteLine("[{0}] Request Packet -> {1}", ProductName, packet.ToString());
      PortWrite(packet.ToString());
    }

    #endregion V3P3 internals

    #region interface implementation

    public override uint ProductID
    {
      get
      {
        const string PID = "A050";
        return Str2Uint(PID);
      }
    }

    public override uint VendorID
    {
      get
      {
        const string VID = "0CA6";
        return Str2Uint(VID);
      }
    }

    public override string ProductName
    {
      get { return "V3P3"; }
    }

    public override SerialPort SerialPort(string comPort)
    {
      SerialPort port = new SerialPort
      {
        PortName = comPort,
        BaudRate = 9600,
        DataBits = 7,
        StopBits = StopBits.One,
        Parity = Parity.Even
      };
      return port;
    }

    public override void DevicePortReceivedData(object sender, SerialDataReceivedEventArgs e)
    {
      SerialPort sPort = (SerialPort)sender;
      string data = sPort.ReadExisting();
      PortDataRecv += data;

      Console.WriteLine("[{0}] Data Recv -> {1}", ProductName, PortDataRecv);
    }

    public override bool WaitOnResponse(long timeOutSecs = 0)
    {
      if (timeOutSecs == 0) { timeOutSecs = DEFAULT_TIMEOUT; }
      bool ret = false;

      TIME_OUT = Environment.TickCount + ((timeOutSecs) * 1000); //Initialized
      CURRENT_TIME = Environment.TickCount; //Set Initial Current Time

      while (CURRENT_TIME < TIME_OUT)
      {
        Delay();
        CURRENT_TIME = Environment.TickCount; //Update Current Time

        if (PortDataRecv != null)
        {
          Packet.Append(PortDataRecv);

          if (PortDataRecv.Contains(Char2Hex(ETX)))
          {
            Console.WriteLine("Got data with ETX: {0}", Char2Hex(ETX));
            ret = true;
            break;
          }

          ClearPortData();
        }
      }//while

      if (CURRENT_TIME >= TIME_OUT)
      {
        Console.WriteLine("Operation timed out; user took too long to respond!");
        ret = false;
      }

      if (ret == false)
      {
        ClearPacketBuffer();
        ClearPortData();
        throw new Exception("PinPad Timed Out!");
      }

      return ret;
    }

    public override char CalculateChecksum(string data)
    {
      TopUpMsgSpec msgSpec = new TopUpMsgSpec();
      return (char)msgSpec.CalculateChecksum(data);
    }

    public override bool GetUserPhoneConfirmation(int timeOut, string phoneNumber, string amount)
    {
      bool userResponse = false;
      string tmpPacket = String.Empty;

      StringBuilder msg = new StringBuilder();
      msg.AppendLine("Phone#: " + phoneNumber);
      msg.AppendLine("Amount: $" + amount);

      DebugPacketBuffer("before flush, before sending device msg");
      FlushRx();
      DebugPacketBuffer("after flush, before sending device msg");

      SendMsg2PinPad(MsgType.CONFIRM, msg.ToString(), msg.Length);
      Delay(0, 5); //wait 0.5 sec
      Task<bool> task = Task.Run(() =>
      {
        return WaitOnResponse(); //read full packet
      });

      bool resp = task.Result;
      if (resp)
      {
        tmpPacket = Packet.ToString();
        Console.WriteLine("[{0}] response -> {1}", ProductName, tmpPacket);
        TopUpMsgSpec msgSpec = new TopUpMsgSpec(tmpPacket);
        if (msgSpec.msg != null)
        {
          userResponse = (msgSpec.HexStr2IntBase10(msgSpec.msg) == TRUTHY) ? true : false;
        }
      }
      else
      {
        throw new Exception("Error: unable to retrieve user response!");
      }

      DebugPacketBuffer("before flush, after sending device msg");
      FlushRx();
      DebugPacketBuffer("after flush, after sending device msg");
      return userResponse;
    }

    public override string GetUserPhoneInput(int? timeOut)
    {
      string userInput = String.Empty;
      string tmpPacket = String.Empty;

      DebugPacketBuffer("before flush, before sending device msg");
      FlushRx();
      DebugPacketBuffer("after flush, before sending device msg");

      SendMsg2PinPad(MsgType.PROMPT, "number", 7);
      Delay(0, 5); //wait 0.5 sec
      Task<bool> task = Task.Run(() =>
      {
        return WaitOnResponse(); //read full packet
      });

      bool resp = task.Result;
      if (resp)
      {
        tmpPacket = Packet.ToString();
        Console.WriteLine("[{0}] response -> {1}", ProductName, tmpPacket);
        TopUpMsgSpec msgSpec = new TopUpMsgSpec(tmpPacket);
        if (msgSpec.msg != null)
        {
          userInput = msgSpec.HexStr2IntBase10(msgSpec.msg).ToString();
        }
      }
      else
      {
        throw new Exception("Error: unable to retrieve user response!");
      }

      DebugPacketBuffer("before flush, after sending device msg");
      FlushRx();
      DebugPacketBuffer("after flush, after sending device msg");
      return userInput;
    }

    public override bool IsCommunicationGood()
    {
      bool ret = false;
      string tmpPacket = String.Empty;
      const string msg = "Initializing PinPad ..";
      FlushRx();
      SendMsg2PinPad(MsgType.DISPLAY, msg);
      Delay();
      Task<bool> task = Task.Run(() =>
      {
        Console.WriteLine("packet request sent, waiting on response from [{0}] ...", ProductName);
        return WaitOnResponse(); //read full packet
      });
      task.Wait();
      bool resp = task.Result;

      if (resp)
      {
          tmpPacket = Packet.ToString();
        Console.WriteLine("[{0}] response -> {1}", ProductName, tmpPacket);
        TopUpMsgSpec msgSpec = new TopUpMsgSpec(tmpPacket);
        if (msgSpec.msg != null)
        {
          ret = (msgSpec.HexStr2IntBase10(msgSpec.msg) == TRUTHY) ? true : false;
          Console.WriteLine("pausing thread for 2 secs before clearing device [{0}] screen ...", ProductName);
          Delay(2, 0); //wait 2 secs
          SendMsg2PinPad(MsgType.DISPLAY, ""); // clear PinPad screen
          task = Task.Run(() =>
          {
            Console.WriteLine("packet request sent, waiting on response from [{0}] ...", ProductName);
            return WaitOnResponse(); //read full packet
          });
          task.Wait();
          resp = task.Result;

          Console.WriteLine("[{0}] screen should be cleared now!", ProductName);
        }
      }
      else
      {
        Console.WriteLine("something went seriously wrong, unable to receive response from [{0}]!", ProductName);
        throw new Exception("Error: unable to retrieve user response!");
      }

      FlushRx();
      return ret;
    }

    #endregion interface implementation
  }
}