using System;
using System.IO;
using System.IO.Ports;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using GoPos.TopupAddon.POS;
using Microsoft.Extensions.Configuration;

namespace GoCastleDriver
{
    public class VerifoneDriver : ISerialDevice
    {
        
            private static long TIME_OUT;
            private static long CURRENT_TIME;
            private static bool HasOperationTimedOut = false;
            internal static readonly char ACK = '\x0006';
            internal static readonly char NAK = '\x0015';
            internal static readonly char STX = '\x0002';
            internal static readonly char ETX = '\x0003';
            internal static readonly char EOT = '\x0004';
            internal static readonly char SI = '\x000F';
            internal static readonly char SO = '\x000E';
            internal static readonly char SUB = '\x001A';
            internal static readonly char FS = '\x001C';
            internal static readonly char NUL = '\x0000';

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

            private IConfigurationRoot _configuration;

            private string DeviceModelNumber { get; set; }
            private string ComPort { get; set; }
            private string DeviceId { get; set; }
            private string PNPID { get; set; }
            private string Name { get; set; }

            public static int ReadWaitTime { get; set; } = 30000;

            public VerifoneDriver(string deviceModelNumber = "")
            {
                DeviceModelNumber = deviceModelNumber;

                if (string.IsNullOrEmpty(deviceModelNumber))
                {
                    var builder = new ConfigurationBuilder()
                        .SetBasePath(Directory.GetCurrentDirectory())
                        .AddJsonFile("appsettings.json", optional: true);

                    _configuration = builder.Build();
                    DeviceModelNumber = _configuration["VerifoneNo"];
                }

                if (string.IsNullOrEmpty(DeviceModelNumber))
                    throw new InvalidOperationException("Device Model Number is required");

                IsDeviceConnected();
            }

            public bool IsDeviceConnected()
            {
                var comPortResponse = SearchCOMPorts(DeviceModelNumber);
                if (comPortResponse == null)
                    return false;

                ComPort = comPortResponse.COMPort;
                DeviceId = comPortResponse.DeviceId;
                PNPID = comPortResponse.PNPID;
                Name = comPortResponse.Name;

                return true;
            }

            public void WriteData(string prompt, string amount, string maxLength)
            {
                if (string.IsNullOrEmpty(ComPort))
                    IsDeviceConnected();

                using (var ser = new SerialPort("COM" + ComPort, 9600, Parity.None, 8, StopBits.One))
                {
                    ser.ReadTimeout = ReadWaitTime;
                    ser.WriteTimeout = 5000;
                    ser.Open();

                    byte[] z2Packet = BuildPacket("Z2", $"{prompt} {amount}");
                    ser.Write(z2Packet, 0, z2Packet.Length);
                    CheckAck(ser);

                    byte[] z50Packet = BuildPacket("Z50", $"0 120 {maxLength}");
                    ser.Write(z50Packet, 0, z50Packet.Length);
                    CheckAck(ser);

                }
            }

            public string CreatePromptString(Commands prompt, string subCommand, string length)
            {
                // Verifone protocol uses Z2 for prompt and Z50 for input field configuration
                // This method will construct the data part for the Z2 command.
                // The length parameter will be used in the Z50 command.
                return $"{prompt.ToString().ToUpper()} {subCommand}";
            }

            public string WriteAndConfirmData(string dataString)
            {
                if (string.IsNullOrEmpty(ComPort))
                    IsDeviceConnected();

                using (var ser = new SerialPort("COM" + ComPort, 9600, Parity.None, 8, StopBits.One))
                {
                    ser.ReadTimeout = ReadWaitTime;
                    ser.WriteTimeout = 5000;
                    ser.Open();

                    // Assuming dataString contains the full command and data for Z2
                    // e.g., "PROMPT number" or "CONFIRM message"
                    string[] parts = dataString.Split(' ', 2);
                    string command = parts[0];
                    string data = parts.Length > 1 ? parts[1] : "";

                    // For PROMPT, we send Z2 and Z50
                    if (command == Commands.PROMPT.ToString().ToUpper())
                    {
                        // Z2 command to display prompt
                        byte[] z2Packet = BuildPacket("Z2", data);
                        ser.Write(z2Packet, 0, z2Packet.Length);
                        CheckAck(ser);

                        // Z50 command to configure input field (e.g., length)
                        // The length is usually passed as part of the subCommand in CreatePromptString
                        // For simplicity, let's assume the length is the last part of the data string for Z50
                        // This needs to be refined based on actual Verifone Z50 command structure.
                        // For now, hardcode a max length or derive it from the data.
                        int maxLength = 10; // Default max length for phone number
                        if (int.TryParse(data.Split(' ')[^1], out int parsedLength))
                        {
                            maxLength = parsedLength;
                        }

                        byte[] z50Packet = BuildPacket("Z50", $"0 120 {maxLength}"); // 0 = alpha/numeric, 120 = timeout, maxLength
                        ser.Write(z50Packet, 0, z50Packet.Length);
                        CheckAck(ser);
                    }
                    else if (command == Commands.CONFIRM.ToString().ToUpper())
                    {
                        // For CONFIRM, we send Z2 to display the confirmation message
                        byte[] z2Packet = BuildPacket("Z2", data);
                        ser.Write(z2Packet, 0, z2Packet.Length);
                        CheckAck(ser);

                        // Then wait for user input (e.g., green key for confirm, red key for cancel)
                        // This will be handled by ReadData, which is called after WriteAndConfirmData
                    }
                    else if (command == Commands.DISPLAY.ToString().ToUpper())
                    {
                        // For DISPLAY, we send Z2 to display the message
                        byte[] z2Packet = BuildPacket("Z2", data);
                        ser.Write(z2Packet, 0, z2Packet.Length);
                        CheckAck(ser);
                        // No further input expected, just display.
                        return "DISPLAYED"; // Or some other confirmation
                    }

                    // After sending the command, read the response from the device
                    return ReadData(ser);
                }
            }

            public string ReadData()
            {
                if (string.IsNullOrEmpty(ComPort))
                    IsDeviceConnected();

                using (var ser = new SerialPort("COM" + ComPort, 9600, Parity.None, 8, StopBits.One))
                {
                    ser.ReadTimeout = ReadWaitTime;
                    ser.Open();
                    return ReadData(ser);
                }
            }

            private string ReadData(SerialPort ser)
            {
                int waited = 0;
                while (ser.BytesToRead == 0)
                {
                    Thread.Sleep(10);
                    waited += 10;

                    if (waited >= ReadWaitTime)
                        throw new TimeoutException("No response from device");
                }

                // Read all available bytes
                byte[] buffer = new byte[ser.BytesToRead];
                ser.Read(buffer, 0, buffer.Length);

                // Convert buffer to string for easier parsing
                string receivedString = Encoding.ASCII.GetString(buffer);

                // Look for Z51 response (user input)
                int z51Index = receivedString.IndexOf("Z51");
                if (z51Index >= 0)
                {
                    // Find the start of the actual data after "Z51 "
                    int dataStart = z51Index + 3; // "Z51".Length
                    if (receivedString.Length > dataStart && receivedString[dataStart] == ' ')
                    {
                        dataStart++; // Skip the space after Z51
                    }

                    // Find the end of the data, usually before ETX or LRC
                    int etxIndex = receivedString.IndexOf(ETX, dataStart);
                    string userInput;
                    if (etxIndex >= dataStart)
                    {
                        userInput = receivedString.Substring(dataStart, etxIndex - dataStart);
                    }
                    else
                    {
                        // If ETX not found, take everything until the end or until LRC
                        userInput = receivedString.Substring(dataStart);
                    }

                    // Send ACK
                    ser.Write(new byte[] { (byte)ACK }, 0, 1);
                    return userInput.Trim();
                }

                // For confirmation, the device might send a single character like '1' for green key or '0' for red key
                // This part needs to be refined based on actual Verifone confirmation responses.
                // For now, if it's a single digit, assume it's a confirmation.
                if (receivedString.Length == 1 && (receivedString[0] == '0' || receivedString[0] == '1'))
                {
                    ser.Write(new byte[] { (byte)ACK }, 0, 1);
                    return receivedString;
                }

                // If no Z51 or simple confirmation, return the raw string or throw an error
                throw new InvalidDataException($"Unexpected response from device: {receivedString}");
            }

            public string EncodeData(string writeString)
            {
                throw new NotImplementedException();
            }

            public string DecodeData(string readString)
            {
                throw new NotImplementedException();
            }

            private byte[] BuildPacket(string command, string data)
            {
                byte[] payload = Encoding.ASCII.GetBytes(command + " " + data);
                byte[] packet = new byte[payload.Length + 3];

                //packet[0] = STX;
                Array.Copy(payload, 0, packet, 1, payload.Length);
               // packet[packet.Length - 2] = ETX.;

                byte lrc = 0;
                for (int i = 1; i < packet.Length - 2; i++)
                    lrc ^= packet[i];

                packet[packet.Length - 1] = lrc;
                return packet;
            }

            private void CheckAck(SerialPort ser)
            {
                int read = ser.ReadByte();
                if (read != ACK)
                    throw new Exception("Did not receive ACK from PINpad");
            }

            private ComPortResponse? SearchCOMPorts(string deviceModelNumber)
            {
                using var searcher = new ManagementObjectSearcher(@"SELECT * FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%'");
                foreach (ManagementObject device in searcher.Get())
                {
                    string? name = device["Name"]?.ToString();
                    string? deviceId = device["DeviceID"]?.ToString();
                    string? pnpId = device["PNPDeviceID"]?.ToString();
                    if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(deviceId))
                        continue;

                    var match = Regex.Match(name, @"\(COM(\d+)\)$");
                    if (!match.Success)
                        continue;

                    string comPort = match.Groups[1].Value;
                    if (pnpId != null && pnpId.Contains(deviceModelNumber, StringComparison.OrdinalIgnoreCase))
                    {
                        return new ComPortResponse
                        {
                            COMPort = comPort,
                            DeviceId = deviceId,
                            PNPID = pnpId,
                            Name = name
                        };
                    }
                }

                return null;
            }
    }
}
