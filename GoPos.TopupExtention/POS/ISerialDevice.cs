using GoCastleDriver;

namespace GoPos.TopupAddon.POS
{
    public interface ISerialDevice
    {
        public bool IsDeviceConnected();
        public void WriteData(string prompt, string amount, string length);
        public string CreatePromptString(Commands prompt, string subCommand, string length);
        public string WriteAndConfirmData(string hexString);
        
        public string ReadData();
        public string EncodeData(string writeString);
        public string DecodeData(string readString);
    }
    
    public class DeviceNotFoundException : System.Exception
    {
        public DeviceNotFoundException(string deviceModel)
            : base($"") { }
    }
}
