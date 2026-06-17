using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.IO.Ports;

namespace PinPad
{
  /**
   * Verifone PinPad - Model PP1000
   */

  public class PP1000 : SerialDevice
  {
    private static long TIME_OUT;
    private static long CURRENT_TIME;
    private static bool HasOperationTimedOut = false;
    internal static readonly string MASTER_KEY = "6AC292FAA1315B4D8234B3A3D7D5933A6AC292FAA1315B4D";
    internal static readonly string ACKh = "06";
    internal static readonly string NAKh = "15";
    internal static readonly string STXh = "02";
    internal static readonly string ETXh = "03";
    internal static readonly string EOTh = "04";
    internal static readonly string SIh = "0F";
    internal static readonly string SOh = "0E";
    internal static readonly string SUBh = "1A";
    internal static readonly string FSh = "1C";
    internal static readonly string NULh = "00";
    internal static readonly string TIME_OUT_CHARh = "3F";
    internal static readonly string Z20 = "5A3230";
    internal static readonly string Z41 = "5A3431";
    internal static readonly string Z51 = "5A3531";
    internal static readonly string CONFIRMATION_MSG = "Green Key to Confirm";

    public PP1000()
    { }

    #region PP1000 internals

    private void SendACK()
    {
      PortWrite(ACK);
    }

    private void SendEOT()
    {
      PortWrite(EOT);
    }

    private void GotoIdleMode()
    {
      string szBuff = String.Empty;
      string szLRC = String.Empty;
      char chLRC = '\0';

      szBuff += STX;
      szLRC += "Z1";
      szLRC += ETX;
      szBuff += szLRC;
      chLRC += CalculateChecksum(szLRC);
      szBuff += chLRC;

      char[] chBuff = szBuff.ToCharArray();
      PortWrite(chBuff);

      Console.WriteLine("IdlePromptMsg: " + szBuff);
    }

    private void SendMultiMsg2PinPad(List<string> msgAscii)
    {
      char checkSum = '\0';
      int listSize = msgAscii.Count;
      StringBuilder msg = new StringBuilder();
      StringBuilder checkSumMsg = new StringBuilder();
      string data = String.Empty;
      const string msgCodeAscii = "Z3";

      checkSumMsg.Append(msgCodeAscii);
      checkSumMsg.Append(SUB);

      for (int i = 0; i < listSize; i++)
      {
        checkSumMsg.Append(msgAscii[i]);
        checkSumMsg.Append(FS);
      }

      checkSumMsg.Append(ETX);
      checkSum = CalculateChecksum(checkSumMsg.ToString());

      msg.Append(STX);
      msg.Append(msgCodeAscii);
      msg.Append(SUB);

      for (int x = 0; x < listSize; x++)
      {
        msg.Append(msgAscii[x]);
        msg.Append(FS);
      }

      msg.Append(ETX);
      msg.Append(checkSum);

      data = msg.ToString();
      PortWrite(data);
    }

    private void SendMacMsg2PinPad(string msg)
    {
      string szMsgToMAC = String.Empty;
      string szMAC = String.Empty;
      string szLRC = String.Empty;
      string szBuff = String.Empty;
      char chLRC = '\0';

      szMsgToMAC += SUB;
      szMsgToMAC += msg.ToUpper(); //PinPad Only Recognizes UpperCase Letters!

      szMAC = szMACEncrypt(szMsgToMAC, MASTER_KEY);
      szMAC = szMAC.Substring(0, 8);

      szBuff += STX;
      szLRC += "Z2";
      szLRC += FS;
      szLRC += "04";
      szLRC += FS;
      szLRC += szMAC;         //mac key
      szLRC += szMsgToMAC;    //message
      szLRC += ETX;
      szBuff += szLRC;
      chLRC += CalculateChecksum(szLRC);
      szBuff += chLRC;

      PortWrite(szBuff);

      Console.WriteLine("MacMsg: " + szBuff);
    }

    private void SendMsg2PinPad(string msgCodeAscii, string msgAscii)
    {
      StringBuilder msg = new StringBuilder();
      char checkSum = '\0';
      string data = String.Empty;
      checkSum = CalculateChecksum(msgCodeAscii + msgAscii + ETX);

      msg.Append(STX);
      msg.Append(msgCodeAscii);
      msg.Append(msgAscii);
      msg.Append(ETX);
      msg.Append(checkSum);

      data = msg.ToString();
      PortWrite(data);
    }

    private string ExtractPhoneNumber(string hexPacket)
    {
      string number = String.Empty;
      int offset = 2; //caters for stx
      int numberLen = 7 * 2; //7 digit number, 2 hex chars per digit

      if (hexPacket.Contains(Z51))
      {
        //valid packet
        offset += Z51.Length;
        number = hexPacket.Substring(offset, numberLen);
        byte[] inputBytes = Hex2Byte(number);
        number = Encoding.ASCII.GetString(inputBytes);
      }

      return number;
    }

    /**
         * @brief ToggleInputMode returns the UserInput from
         * the PP-1000 Verifone PinPad
         * @param void
         * @return string UserInput
         */

    private string ToggleInputMode(int? timeOut = null)
    {
      const string msgCode = "Z5";
      const string msg = "0101807";
      const int DEFAULT_TIME_OUT = 60; //secs
      string userInput = String.Empty;
      string tmpPacket = String.Empty;
      string data = String.Empty;
      char LRC = CalculateChecksum(msgCode + msg + ETX);

      data += STX;
      data += msgCode;
      data += msg;
      data += ETX;
      data += LRC;

      PortWrite(data);
      Delay();

      WaitOnResponse(); //Read for ACK
      tmpPacket = Packet.ToString();

      if (tmpPacket.Contains(ACKh))
      {
        ClearPacketBuffer();
        ClearPortData();

        timeOut = timeOut ?? DEFAULT_TIME_OUT;

        //Wait for user Key Press; Returns ETX if SEND or EOT is CANCEL
        WaitOnResponse((int)timeOut);
        tmpPacket = Packet.ToString();

        //User pressed Cancel Key
        if (tmpPacket.Contains(EOTh))
        {
          userInput = String.Empty;
        }
        else
        {
          //User pressed Send Key
          if (tmpPacket.Contains(ETXh))
          {
            userInput = ExtractPhoneNumber(tmpPacket);
          }
        }
        ClearPacketBuffer();
        ClearPortData();
        SendACK();
        SendEOT();
      }

      return userInput;
    }

    private bool ToggleSingleInputMode(int timeOut)
    {
      bool userResponse = false;
      string tmpPacket = String.Empty;
      const string msgCode = "Z40";
      int offset = 2; //cater for STX
      int dataLen = 2 * 2; //2 digits w/hex chars = 2 per digit
      int responseCode = 13; //cancel by default

      SendMsg2PinPad(msgCode, String.Format("{0}", timeOut));
      WaitOnResponse(); //read ACK
      tmpPacket = Packet.ToString();

      if (tmpPacket.Contains(ACKh))
      {
        ClearPacketBuffer();
        ClearPortData();
        WaitOnResponse(timeOut); //wait on user input
        tmpPacket = Packet.ToString();

        if (tmpPacket.Contains(Z41))
        {
          //user pressed a key; decode packet
          offset += Z41.Length;
          responseCode = Convert.ToInt32(Encoding.ASCII.GetString(Hex2Byte(tmpPacket.Substring(offset, dataLen))));

          if (responseCode == 15) //user approved
          {
            userResponse = true;
          }
        }
      }

      ClearPacketBuffer();
      ClearPortData();
      SendEOT();

      return userResponse;
    }

    private string szMACEncrypt(string szInText, string szInKey)
    {
      string szResult;
      byte[] byMsgBlock = new byte[8];
      byte[] byXORBlock = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };

      string szSubTxt = String.Empty;

      //szInText = szInText.Replace(" ", ""); // must removes all spaces first
      szInText = RemoveNonAlphanumeric(szInText); // must removes all spaces & non-alpha chars first

      int inTxtLen = szInText.Length;
      int inSubLen = 0;

      for (int i = 0; i < inTxtLen; i += 8) // checking blocks of 8
      {
        inSubLen = ((inTxtLen - i) < 8) ? (inTxtLen - i) : 8;
        szSubTxt = szInText.Substring(i, inSubLen);
        szSubTxt = szSubTxt.PadRight(8, '0');
        byMsgBlock = Encoding.ASCII.GetBytes(szSubTxt);

        for (int j = 0; j < byMsgBlock.Length; j++)
        {
          byXORBlock[j] ^= byMsgBlock[j];
        }

        byXORBlock = szTDESEncrypt(byXORBlock, szInKey);
      }

      szResult = BitConverter.ToString(byXORBlock).Replace("-", string.Empty);
      return szResult;
    }

    private byte[] szTDESEncrypt(byte[] byInMsg, string szInKey)
    {
      byte[] byKey = new byte[szInKey.Length / 2];
      byte[] byResult = new byte[8];

      TripleDES tripleDes = TripleDES.Create();
      byKey = byHexStrToByteArray(szInKey);

      tripleDes.Key = byKey;
      tripleDes.Mode = CipherMode.ECB;
      tripleDes.Padding = PaddingMode.Zeros;
      ICryptoTransform cTransform = tripleDes.CreateEncryptor();

      byResult = cTransform.TransformFinalBlock(byInMsg, 0, byInMsg.Length);
      tripleDes.Clear();

      return byResult;
    }

    private byte[] byHexStrToByteArray(String szHexStr)
    {
      /* Converts Hex string to character byte array */
      // 2DO: check str len to make sure it is proper 3part key

      byte[] byArray = new byte[szHexStr.Length / 2];

      for (var i = 0; i < (szHexStr.Length) / 2; i++)
        byArray[i] = (byte)Convert.ToInt32(szHexStr.Substring(i * 2, 2), 16);

      return byArray;
    }

    private string RemoveNonAlphanumeric(string text)
    {
      string szRetString = String.Empty;
      szRetString += '\x001A';

      StringBuilder sb = new StringBuilder(text.Length);

      for (int i = 0; i < text.Length; i++)
      {
        char c = text[i];
        if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z')
          sb.Append(text[i]);
      }

      if (text[0].Equals(szRetString[0]))
        szRetString += sb.ToString();
      else
        szRetString = sb.ToString();

      return szRetString;
    }

    #endregion PP1000 internals

    #region interface implementation

    public override uint ProductID
    {
      get
      {
        const string PID = "1000";
        return Str2Uint(PID);
      }
    }

    public override uint VendorID
    {
      get
      {
        const string VID = "193A";
        return Str2Uint(VID);
      }
    }

    public override string ProductName
    {
      get { return "PP1000"; }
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
      PortDataRecv += Ascii2Hex(data);

      Console.WriteLine("[{0}] Data Recv -> {1}", ProductName, PortDataRecv);
    }

    public override char CalculateChecksum(string data)
    {
      byte LRC = 0;
      byte[] bytes = new byte[data.Length];

      for (int i = 0; i < data.Length; i++)
      {
        bytes[i] = Convert.ToByte(data[i]);
      }

      for (int i = 0; i < bytes.Length; i++)
      {
        LRC ^= bytes[i];
      }

      return Convert.ToChar((byte)LRC);
    }

    public override bool GetUserPhoneConfirmation(int timeOut, string phoneNumber, string amount)
    {
      bool HasUserConfirmed = false;
      string tmpPacket = String.Empty;
      List<string> confirmMsg = new List<string>();

      ClearPortData();
      ClearPacketBuffer();

      if (phoneNumber.Length == 7)
      {
        string p1 = phoneNumber.Substring(0, 3);
        string p2 = phoneNumber.Substring(3);
        phoneNumber = string.Format("{0}-{1}", p1, p2);
      }

      confirmMsg.Add(CONFIRMATION_MSG);
      confirmMsg.Add("Phone#: " + phoneNumber);
      confirmMsg.Add("Amount: $" + amount);

      SendEOT();
      SendMultiMsg2PinPad(confirmMsg);
      Delay();
      WaitOnResponse(); //read ack
      tmpPacket = Packet.ToString();

      if (tmpPacket.Contains(ACKh))
      {
        ClearPacketBuffer();
        ClearPortData();
        SendEOT();
        HasUserConfirmed = ToggleSingleInputMode((int)timeOut);
      }

      ClearPacketBuffer();
      ClearPortData();

      return HasUserConfirmed;
    }

    public override string GetUserPhoneInput(int? timeOut)
    {
      string userInput = String.Empty;
      string tmpPacket = String.Empty;
      SendEOT();
      SendMacMsg2PinPad("Enter Phone Number");

      Delay(0, 5); //wait 0.5 sec
      WaitOnResponse(); //read full packet

      tmpPacket = Packet.ToString();

      if (tmpPacket.Contains(ACKh) && tmpPacket.Contains(Z20))
      {
        ClearPacketBuffer();
        ClearPortData();
        SendACK();
        Delay();
        WaitOnResponse(); //wait for eot

        tmpPacket = Packet.ToString();

        if (tmpPacket.Contains(EOTh))
        {
          ClearPacketBuffer();
          ClearPortData();
          userInput = ToggleInputMode(timeOut);
        }
      }
      ClearPacketBuffer();

      return userInput;
    }

    public override bool IsCommunicationGood()
    {
      bool ret = false;
      StringBuilder msg = new StringBuilder();

      char chLRC = '\0';
      chLRC = CalculateChecksum("11" + SO);

      msg.Append(SI);
      msg.Append("11");
      msg.Append(SO);
      msg.Append(chLRC);

      Console.WriteLine("Sending Test Data: " + Ascii2Hex(msg.ToString()));
      PortWrite(msg.ToString());
      
      Delay();

      Parallel.Invoke(
        // process 1
        () =>
        {
          ret = WaitOnResponse();
        },

        // process 2
        () =>
        {
          Console.WriteLine("Full Packet: " + Packet.ToString());
          Console.WriteLine("Sending test msg...");
          SendEOT();
          SendMacMsg2PinPad("Initializing PinPad..");
          Delay(3); //Keep msg on screen for 3 secs before clearing!
          SendEOT();
          GotoIdleMode();
          SendEOT();

          //Clear Packet Buffer
          ClearPacketBuffer(); //no longer need the data!
        }
      );
      Console.WriteLine("Communication Check Done!");

      return ret;
    }

    public override bool WaitOnResponse(long timeOutSecs = 0)
    {
      //5 secs by default
      if (timeOutSecs == 0) { timeOutSecs = 5; }

      bool ret = false;

      TIME_OUT = Environment.TickCount + ((timeOutSecs) * 2000); //Initialized
      CURRENT_TIME = Environment.TickCount; //Set Initial Current Time

      while (CURRENT_TIME < TIME_OUT)
      {
        Delay();
        CURRENT_TIME = Environment.TickCount; //Update Current Time
        Console.WriteLine(String.Format("CT: {0}; TO: {1}", CURRENT_TIME, TIME_OUT));

        if (PortDataRecv != null)
        {
          Packet.Append(PortDataRecv.ToUpper());

          if (PortDataRecv.ToUpper().Contains(TIME_OUT_CHARh))
          {
            HasOperationTimedOut = true;
            //Clear Packet Buffer; Discards all the data collected!
            ClearPacketBuffer();
          }
          else
          {
            if ((PortDataRecv.Contains(ACKh) ||
                 PortDataRecv.Contains(EOTh) ||
                 PortDataRecv.Contains(ETXh) ||
                 PortDataRecv.Contains(NULh)
                 )
               )
            {
              HasOperationTimedOut = false;
              ret = true;
              break;
            }
          }
          ClearPortData();
        }
      }//while

      if (ret == false)
      {
        ClearPacketBuffer();
        throw new Exception("PinPad Timed Out!");
      }

      return ret;
    }

    #endregion interface implementation
  }
}