using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PinPad
{
  public class TopUpMsgSpec
  {
    private string packet;
    private int STX = 0x02;
    private int ETX = 0x03;
    private int FS = 0x1c;
    private const int BASE_16 = 16;
    private const int BYTE_SIZE = 2;
    private string[] SUB_CMD_EXCEPTIONS = { "confirm", "response", "display" }; //if found, then sub-command doesn't exists & msg exists!

    /// <summary>
    /// -----------------------------------------
    /// NOTE: Stub Constructor, USE WITH CAUTION!
    /// -----------------------------------------
    /// 1) Intended for Checksum calculations only!!!
    /// 2) If you need to use any other features of the class, you should use the other constructor with (string dataPacket)
    /// </summary>
    public TopUpMsgSpec(){}

    public TopUpMsgSpec(string dataPacket, bool stripNewLine = true)
    {
      if (String.IsNullOrEmpty(dataPacket))
      {
        throw new Exception("TopUpMsgSpec dataPacket cannot my null or empty; incorrect usage!");
      }

      reset();
      packet = dataPacket.ToLower();

      if (stripNewLine)
      {
        packet = packet.Replace("\r", "");
        packet = packet.Replace("\n", "");
      }

      parsePacket();
    }

    public string command { get; private set; }
    public string subCommand { get; private set; }
    public string msg { get; private set; }
    public int length { get; private set; }
    public int checksum { get; private set; }

    public int CalculateChecksum(string dataPacket)
    {
      int ret = -1;

      if (String.IsNullOrEmpty(dataPacket))
      {
        Console.WriteLine("[TopUpMsgSpec->CalculateChecksum] Error: dataPacket cannot be null or empty!");
        return ret;
      }

      if (!isPacketValid(dataPacket))
      {
        Console.WriteLine("[TopUpMsgSpec->CalculateChecksum] Error: invalid dataPacket; it must contains STX, ETX and CRC!");
        return ret;
      }

      // calculate checksum
      string data = dataPacket.Substring(BYTE_SIZE, dataPacket.Length - (BYTE_SIZE * 3)); // strips off STX,ETX and CRC
      int dataByte = 0;
      string tmp = "";
      int crc = 0;

      for (int i = 0; i < data.Length; i += BYTE_SIZE)
      {
        tmp = data.Substring(i, BYTE_SIZE);
        dataByte = Convert.ToInt32(tmp, BASE_16);
        crc ^= (int)dataByte;
      }

      ret = crc;

      return ret;
    }

    public override string ToString()
    {
      return string.Format(@"
        [TopUpMsgSpec]

        command: {0},
        subCommand: {1},
        msg: {2},
        length: {3},
        checksum: {4}
        ",
        command,
        subCommand,
        msg,
        length,
        checksum
      );
    }

    protected TopUpMsgSpec parsePacket()
    {
      int lastByteIndexRead = 0;
      int cacheLengthRead = 0;
      bool hasSubCommand = true;

      if (!isPacketValid(packet))
      {
        Console.WriteLine("[TopUpMsgSpec] Error: dataPacket is invalid; Must contain STX, ETX, and CRC!");
        return null;
      }

      // update class checksum from packet
      int packetLength = packet.Length;
      string checksumByte = packet.Substring(packetLength - BYTE_SIZE, BYTE_SIZE);
      
      checksum = Convert.ToInt32(checksumByte, BASE_16);

      // validate checksum
      int validChecksum = CalculateChecksum(packet);
      if (validChecksum != checksum)
      {
        Console.WriteLine("[TopUpMsgSpec] Error: dataPacket checksum is invalid; Expected {0}, Received: {1}!", validChecksum, checksum);
        return null;
      }

      // update class command
      lastByteIndexRead = packet.IndexOf(hexCode2str(FS)); //1st FS position

      command = HexStr2Ascii(
        packet.Substring(
          BYTE_SIZE,
          lastByteIndexRead - BYTE_SIZE
        )
      );

      lastByteIndexRead += BYTE_SIZE;

      // check for msg/data if it exists
      for (int i = 0; i < SUB_CMD_EXCEPTIONS.Length; i++)
      {
        if (command.Equals(SUB_CMD_EXCEPTIONS[i]))
        {
          // update msg
          cacheLengthRead = packet.IndexOf(hexCode2str(FS), lastByteIndexRead);

          msg = packet.Substring(
            lastByteIndexRead,
            cacheLengthRead - lastByteIndexRead
          );
          lastByteIndexRead = cacheLengthRead + BYTE_SIZE;
          hasSubCommand = false;
          break;
        }
      }

      if (hasSubCommand)
      {
        // update subCommand
        cacheLengthRead = packet.IndexOf(hexCode2str(FS), lastByteIndexRead);

        subCommand = packet.Substring(
          lastByteIndexRead,
          cacheLengthRead - lastByteIndexRead
        );
        lastByteIndexRead = cacheLengthRead + BYTE_SIZE;
      }

      // update length
      cacheLengthRead = packet.IndexOf(hexCode2str(ETX));
      length = Convert.ToInt32(
        packet.Substring(
          lastByteIndexRead,
          cacheLengthRead - lastByteIndexRead
        ),
        BASE_16
      );

      return this;
    }

    public string HexStr2Ascii(string hexString)
    {
      StringBuilder builder = new StringBuilder();
      for (int i = 0; i < hexString.Length; i += 2)
      {
        string hexByte = hexString.Substring(i, 2);
        int value = Convert.ToInt32(hexByte, 16);
        builder.Append((char)value);
      }
      return builder.ToString();
    }

    public int HexStr2IntBase10(string hexString)
    {
      return int.Parse(hexString, NumberStyles.HexNumber);
    }

    private void reset()
    {
      packet = string.Empty;
      checksum = -1;
      length = 0;
      subCommand = null;
      msg = null;
    }

    private string hexCode2str(int hexCharCode)
    {
      return hexCharCode.ToString("x2");
    }

    private bool isPacketValid(string dataPacket)
    {
      bool ret = true;

      int crcPos = dataPacket.IndexOf(hexCode2str(ETX)) + BYTE_SIZE;
      string crcByte = dataPacket.Substring(crcPos);

      if (
          String.IsNullOrEmpty(dataPacket) ||
          dataPacket.Length % BYTE_SIZE != 0 ||
          !dataPacket.Contains(hexCode2str(STX)) ||
          !dataPacket.Contains(hexCode2str(ETX)) ||
          String.IsNullOrEmpty(crcByte)
        )
      {
        ret = false;
      }

      return ret;
    }
  }
}
