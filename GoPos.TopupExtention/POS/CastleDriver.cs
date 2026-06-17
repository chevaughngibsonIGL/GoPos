using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.IO.Ports;
using System.Management;
using GoPos.TopupAddon.POS;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace GoCastleDriver
{
    public class CastleDriver : ISerialDevice
    {
        private IConfigurationRoot _configuration;
        private string ComPort { get; set; }
        private string DeviceId { get; set; }
        private string PNPID { get; set; }
        private string Name { get; set; }
        private const string STX = "02";
        private const string FS = "1c";
        private const string ETX = "03";
        private const string InputStringFormat = "{STX}{prompt}{FS}{amount}{FS}{length}{ETX}{CRC-XOR}";
        public static int ReadWaitTime { get; set; } = 300000;

        private string DeviceModelNumber { get; set; }

        public CastleDriver(string deviceModelNumber = "")
        {
            if (string.IsNullOrEmpty(deviceModelNumber))
            {
                var builder = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("config.json", optional: true);

                _configuration = builder.Build();
            }
            else
            {
                DeviceModelNumber = deviceModelNumber;
                //IsDeviceConnected();
            }
        }

        public bool IsDeviceConnected()
        {
            string deviceModelNumber = DeviceModelNumber;

            if (string.IsNullOrWhiteSpace(deviceModelNumber))
            {
                if (_configuration != null)
                {
                    deviceModelNumber = _configuration["CastleNo"];
                }
                else
                {
                    return false;
                }
            }

            if (deviceModelNumber == null || deviceModelNumber.Length <= 3)
            {
                return false;
            }

            var comPortResponse = SearchCOMPorts(deviceModelNumber);

            if (comPortResponse == null)
            {
                return false;
            }

            ComPort = comPortResponse.COMPort;
            DeviceId = comPortResponse.DeviceId;
            PNPID = comPortResponse.PNPID;
            Name = comPortResponse.Name;
            DeviceModelNumber = deviceModelNumber;

            return true;
        }

        public void WriteData(string prompt, string amount, string length)
        {
            throw new NotImplementedException();
        }


        public string WriteAndConfirmData(string hexString)
        {
            if (DeviceModelNumber == null)
            {
                IsDeviceConnected();
            }

            var comPortResponse = SearchCOMPorts(DeviceModelNumber);
            if (comPortResponse == null)
                throw new DeviceNotFoundException(DeviceModelNumber);

            byte[] dataBytes = Encoding.ASCII.GetBytes(hexString);
            try
            {
                using (SerialPort ser = new SerialPort("COM" + comPortResponse.COMPort, 9600))
                {
                    ser.Open();

                    ser.DiscardInBuffer();
                    ser.Write(dataBytes, 0, dataBytes.Length);

                    ser.ReadTimeout = ReadWaitTime;
                    string? bytesRead = "";
                    try
                    {
                        while (string.IsNullOrEmpty(bytesRead))
                        {
                            bytesRead = ser.ReadExisting();
                        }
                    }
                    catch (TimeoutException)
                    {
                        ser.Close();
                        throw new TimeoutException("Failed to read serial port");
                    }

                    ser.Close();
                    return bytesRead;
                }
            }
            catch (TimeoutException timeoutException)
            {
                throw new TimeoutException("Wait Time Elapsed " + ReadWaitTime);
            }
        }

        public string ReadData()
        {
            var comPortResponse = SearchCOMPorts(DeviceModelNumber);
            if (comPortResponse == null)
                throw new DeviceNotFoundException(DeviceModelNumber);


            using (SerialPort ser = new SerialPort("COM" + comPortResponse.COMPort, 9600))
            {
                ser.Open();

                int timeoutMs = ReadWaitTime;
                int waited = 0;

                while (ser.BytesToRead == 0)
                {
                    Thread.Sleep(10);
                    waited += 10;

                    if (waited >= timeoutMs)
                        throw new TimeoutException("No response from device");
                }

                byte[] buffer = new byte[ser.BytesToRead];
                ser.Read(buffer, 0, buffer.Length);

                return Encoding.ASCII.GetString(buffer);
            }
        }

        public string EncodeData(string writeString)
        {
            throw new NotImplementedException();
        }

        public string DecodeData(string readString)

        {
            /*
             * Response Message Format
             * STX Message FS Data FS Length ETX XOR
             */

            if (string.IsNullOrWhiteSpace(readString))
                return string.Empty;

            try
            {
                byte[] bytes = Convert.FromHexString(readString);

                if (bytes.Length < 5)
                    throw new InvalidDataException("Message too short");

                int index = 0;

                if (bytes[index++] != 0x02)
                    throw new InvalidDataException("STX missing");

                int messageLength = 8;
                if (bytes.Length < index + messageLength)
                    throw new InvalidDataException("Incomplete message field");

                string msg = Encoding.ASCII.GetString(bytes, index, messageLength);
                index += messageLength;

                if (bytes[index++] != 0x1C)
                    throw new InvalidDataException("FS missing after message");

                int dataStart = index;
                while (index < bytes.Length && bytes[index] != 0x1C)
                    index++;

                if (index >= bytes.Length)
                    throw new InvalidDataException("FS missing after data");

                int dataLength = index - dataStart;
                byte[] dataBytes = new byte[dataLength];
                Array.Copy(bytes, dataStart, dataBytes, 0, dataLength);
                index++;

                int hexStart = dataStart * 2;
                int hexLength = dataLength * 2;
                string hexDataString = readString.Substring(hexStart, hexLength);

                int dataValue = Convert.ToInt32(hexDataString, 16);

                if (index >= bytes.Length)
                    throw new InvalidDataException("Length byte missing");

                byte length = bytes[index++];

                if (index >= bytes.Length || bytes[index++] != 0x03)
                    throw new InvalidDataException("ETX missing");


                return $"{dataValue}";
            }
            catch (FormatException)
            {
                return "Invalid hex string!";
            }
        }


        public static string Decode(string message)
        {
            /*
             * Response Message Format
             * STX Message FS Data FS Length ETX XOR
             */

            if (string.IsNullOrWhiteSpace(message))
                return string.Empty;

            try
            {
                byte[] bytes = Convert.FromHexString(message);

                if (bytes.Length < 5)
                    throw new InvalidDataException("Message too short");

                int index = 0;

                if (bytes[index++] != 0x02)
                    throw new InvalidDataException("STX missing");

                int messageLength = 8;
                if (bytes.Length < index + messageLength)
                    throw new InvalidDataException("Incomplete message field");

                string msg = Encoding.ASCII.GetString(bytes, index, messageLength);
                index += messageLength;

                if (bytes[index++] != 0x1C)
                    throw new InvalidDataException("FS missing after message");

                int dataStart = index;
                while (index < bytes.Length && bytes[index] != 0x1C)
                    index++;

                if (index >= bytes.Length)
                    throw new InvalidDataException("FS missing after data");

                int dataLength = index - dataStart;
                byte[] dataBytes = new byte[dataLength];
                Array.Copy(bytes, dataStart, dataBytes, 0, dataLength);
                index++;

                int dataValue = 0;
                for (int i = 0; i < dataBytes.Length; i++)
                    dataValue += dataBytes[i] << (8 * i);

                /*// Convert data bytes to integer (little-endian)
                int dataValue = 0;
                for (int i = 0; i < dataBytes.Length; i++)
                    dataValue += dataBytes[i] << (8 * i);

                /*int dataLength = index - dataStart;
                byte[] dataBytes = new byte[dataLength];
                Array.Copy(bytes, dataStart, dataBytes, 0, dataLength);

                string data = string.Join(",", dataBytes.Select(b => b.ToString()));
                index++;

                Console.WriteLine("data: " + data);#1#*/

                if (index >= bytes.Length)
                    throw new InvalidDataException("Length byte missing");

                byte length = bytes[index++];

                if (index >= bytes.Length || bytes[index++] != 0x03)
                    throw new InvalidDataException("ETX missing");


                return $"Message={msg}, Data={dataValue}, Length={length}";
            }
            catch (FormatException)
            {
                return "Invalid hex string!";
            }
        }

        public string EncodeData(string writeString, int totalLength)
        {
            byte[] asciiBytes = Encoding.ASCII.GetBytes(writeString);
            byte[] paddedBytes = new byte[totalLength];
            Array.Copy(asciiBytes, paddedBytes, Math.Min(asciiBytes.Length, totalLength));
            return BitConverter.ToString(paddedBytes).Replace("-", "").ToLower();
        }


        private ComPortResponse? SearchCOMPorts(string deviceModelNumber)
        {
            using var searcher =
                new ManagementObjectSearcher(@"SELECT * FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%'");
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

        private string CalculateXorChecksum(string hexString, bool verbose = false)
        {
            hexString = hexString.Replace("-", "").Replace(" ", "");
            byte checksum = 0;

            for (int i = 0; i < hexString.Length; i += 2)
            {
                string hexPair = hexString.Substring(i, 2);
                byte currentByte = Convert.ToByte(hexPair, 16);
                checksum ^= currentByte;
            }

            return checksum.ToString("x2");
        }

        
        //Alternate to Encode Data 
        public string CreatePromptString(Commands prompt, string subCommand, string length)
        {
            var encodedPrompt = EncodeData(prompt.ToString().ToLower(), 8);
            var encodedSubCommand = EncodeData(subCommand, int.Parse(length));

            int lengthValue = int.Parse(length);
            string encodedLength = lengthValue.ToString("x2");

            string checkSumInput = encodedPrompt + FS + encodedSubCommand + FS + encodedLength;
            var calculateXorChecksum = CalculateXorChecksum(checkSumInput);

            if (string.IsNullOrEmpty(calculateXorChecksum))
                throw new EncoderFallbackException("XOR Checksum Error");

            string hexString = STX + encodedPrompt + FS + encodedSubCommand + FS + encodedLength + ETX +
                               calculateXorChecksum;

            return hexString;
        }
    }

    public class ComPortResponse
    {
        public string COMPort { get; set; }
        public string DeviceId { get; set; }
        public string PNPID { get; set; }
        public string Name { get; set; }
    }

    public enum Commands
    {
        PROMPT,
        CONFIRM,
        DISPLAY
    }

    public class SubCommands
    {
        public const string NUMBER = "number";
        public const string PIN = "pin";
        public const string MSG = "msg";
        public const string DATA = "data";
    }
}