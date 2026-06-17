# Interlinc's Castle Serial Communication Library Documentation

## Overview


This C# library provides serial communication functionality for interfacing with USB devices. It handles data encoding, serial port communication, checksum calculation, and message decoding using a structured protocol with STX/ETX framing.

## Core Features

- **Serial Port Management**: Automatic COM port detection for USB devices
- **Data Encoding/Decoding**: Convert strings to hex and parse protocol messages
- **Checksum Calculation**: XOR-based checksum validation
- **Protocol Support**: STX/FS/ETX framed message protocol
- **Device Detection**: WMI-based USB device identification

## Message Protocol

The library uses a structured message format:

```
[STX][MESSAGE(8 bytes)][FS][DATA][FS][LENGTH][ETX][CHECKSUM]
```

- **STX**: Start of Text (0x02)
- **FS**: Field Separator (0x1C)
- **ETX**: End of Text (0x03)
- **MESSAGE**: 8-byte encoded command
- **DATA**: Variable length data payload
- **LENGTH**: Single byte length indicator
- **CHECKSUM**: XOR checksum of message components

## Classes

### Program

Main class containing all serial communication and encoding logic.

#### Constants

```csharp
private const string STX = "02";     // Start of transmission
private const string FS = "1c";      // Field separator
private const string ETX = "03";     // End of transmission
```

#### Properties

```csharp
public static int ReadWaitTime { get; set; } = 9000;
```

Timeout in milliseconds for reading from serial port. Default is 9000ms.

### ComPortResponse

Data class representing detected COM port information.

#### Properties

```csharp
public string COMPort { get; set; }      // COM port number (e.g., "3")
public string DeviceId { get; set; }     // Windows device ID
public string PNPID { get; set; }        // Plug and Play ID
public string Name { get; set; }         // Device display name
```

## Methods

### GenerateHexString(string prompt, string subCommand, string length)

Generates a complete hex-formatted command string with checksum.

**Parameters:**
- `prompt` (string): Main command identifier
- `subCommand` (string): Sub-command identifier
- `length` (string): Data length as string

**Returns:** 
- `string`: Complete hex string with STX, encoded data, ETX, and checksum

**Throws:**
- `EncoderFallbackException`: If checksum calculation fails

**Example:**
```csharp
string hexCmd = GenerateHexString("prompt", "number", "4");
// Output: "02[encoded]1c[encoded]1cETX[checksum]"
```

### WriteData(string hexString)

Sends raw hex string data to the device via serial port.

**Parameters:**
- `hexString` (string): Hex-formatted command string

**Throws:**
- `Exception`: If device not found on specified COM port

### WriteAndConfirmData(string hexString)

Sends data to the device and waits for a response.

**Parameters:**
- `hexString` (string): Hex-formatted command string

**Returns:**
- `string`: Response data from device

**Throws:**
- `Exception`: If device not found
- `TimeoutException`: If no response within ReadWaitTime

**Details:**
- Opens serial port at 9600 baud
- Includes 500ms delay before transmission
- Waits for response with configurable timeout
- Automatically closes port after communication

**Example:**
```csharp
string response = WriteAndConfirmData(hexString);
```

### ReadData()

Reads data from the device without sending a command first.

**Returns:**
- `string`: Data received from device

**Throws:**
- `DeviceNotFoundException`: If device not found
- `TimeoutException`: If no data received within ReadWaitTime

**Details:**
- Continuously polls for data in 10ms intervals
- Returns once data is available

### EncodeData(string writeString, int totalLength)

Converts a string to hex-encoded bytes with padding.

**Parameters:**
- `writeString` (string): String to encode
- `totalLength` (int): Total length including padding

**Returns:**
- `string`: Lowercase hex string with no separators

**Details:**
- Converts input string to ASCII bytes
- Pads with zero bytes to reach totalLength
- Returns hex representation without dashes

**Example:**
```csharp
string encoded = EncodeData("prompt", 8);
// Returns: "70726f6d7074000000" (8 bytes padded)
```

### Decode(string message)

Parses a protocol-formatted response message.

**Parameters:**
- `message` (string): Hex string of received message

**Returns:**
- `string`: Formatted string containing Message, Data, and Length fields

**Throws:** (Caught internally, returns error message instead)
- `InvalidDataException`: If message format is invalid
- `FormatException`: If hex string is malformed

**Parsing Format:**
- Extracts 8-byte message field
- Extracts variable-length data field
- Extracts 1-byte length field
- Validates STX/FS/ETX markers
- Data bytes are converted to comma-separated decimal values

**Example:**
```csharp
string response = Decode("02...03FF");
// Returns: "Message=command, Data=65,66,67, Length=3"
```

### CalculateXorChecksum(string hexString, bool verbose = false)

Calculates XOR checksum for message validation.

**Parameters:**
- `hexString` (string): Hex string to checksum
- `verbose` (bool): If true, prints checksum calculation steps

**Returns:**
- `string`: Two-character lowercase hex checksum

**Details:**
- Converts hex string to byte pairs
- XORs all bytes together
- Removes dashes and spaces from input automatically

**Example:**
```csharp
string checksum = CalculateXorChecksum("7072");  // Returns: "06"
```

### SearchCOMPorts(string deviceModelNumber)

Searches for USB devices matching the specified identifier.

**Parameters:**
- `deviceModelNumber` (string): Device ID or PNP ID substring to match

**Returns:**
- `ComPortResponse`: Device information if found, null if not found

**Details:**
- Uses WMI to query Win32_PnPEntity
- Searches for USB devices only
- Extracts COM port number from device name using regex
- Performs case-insensitive matching on PNP ID

**Default Device ID:**
The library is configured to search for: `USB\VID_0CA6&PID_A050\5&3A22045F&0&9`

**Example:**
```csharp
var device = SearchCOMPorts("USB\\VID_0CA6&PID_A050\\5&3A22045F&0&9");
if (device != null)
    Console.WriteLine($"Found device on COM{device.COMPort}");
```

## Usage Example

```csharp
// Generate command
string hexString = GenerateHexString("prompt", "number", "4");

// Send and receive response
string response = WriteAndConfirmData(hexString);

// Parse response
string result = Decode(response);
Console.WriteLine(result);
```

## Configuration

### Serial Port Settings

- **Baud Rate**: 9600
- **Data Bits**: 8 (default)
- **Stop Bits**: 1 (default)
- **Parity**: None (default)

### Timeouts

Modify the `ReadWaitTime` property to adjust response timeout:

```csharp
Program.ReadWaitTime = 15000;  // 15 seconds
```

## Error Handling

The library throws exceptions for critical errors:

- **Device not found**: Check USB connection and device ID
- **Timeout exception**: Increase `ReadWaitTime` or verify device response
- **Invalid data exception**: Verify message format and checksum
- **Encoder fallback**: Checksum calculation failed unexpectedly

## Device Requirements

- USB device with VID: 0CA6 and PID: A050 (default)
- Serial port communication capability at 9600 baud
- Support for STX/ETX framed protocol
- XOR checksum validation

## Notes

- Device ID in `SearchCOMPorts` method is hardcoded and should be parameterized for different device types
- Thread sleep delays (500ms) are included for device stability
- XOR checksum provides basic data integrity, not encryption
- The library is not thread-safe; synchronize access for concurrent usage