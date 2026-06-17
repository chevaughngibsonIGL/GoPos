using System.IO;
using GoPos.TopupAddon.HelperServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Win32;

namespace GoPos.TopupAddon.ConnectedService.Dto;

public class DesktopTerminalLogModelDto
{
    public string Application { get; set; }
    public string LogLevel { get; set; }
    public string Message { get; set; }
    public string Exception { get; set; }
    public string AppVersion { get; set; }
    public string WindowsVersion { get; set; }
    public string LocalIpAddress { get; set; }
    public string RemoteIpAddress { get; set; }
    public string MacAddress { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class RegistrationRequest
{
    public string MachineGUID = (string)Registry
        .GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography",
            "MachineGuid",
            null);

    public string DeviceName { get; set; } = SystemInformation.ComputerName;
    public string MacAddress { get; set; } = SystemInformation.MacAddress;
    public string LocalIpAddress { get; set; } = SystemInformation.LocalIpAddress;
    public string PublicIpAddress { get; set; }
    public string ApplicationType { get; } = "GoPos";
    public string ApplicationVersion { get; set; } = SystemInformation.ApplicationVersion;
    public string WindowsVersion { get; set; }= SystemInformation.OsVersion;
    private string _country;
    public string Country 
    {
        get
        {
            if (_country == null)
            {
                var configuration = new ConfigurationBuilder()
                    .SetBasePath(Directory.GetCurrentDirectory())
                    .AddJsonFile("config.json", optional: true)
                    .Build();

                _country = configuration["Country"] ?? "Unknown";
            }
            return _country;
        }
    }
}

public class RegistrationResponse
{
    public string Status { get; set; }
    public string Message { get; set; }
    public string? JWTToken { get; set; }
    public DateTime? ExpiryDate { get; set; }
}

public class SMSTopupRequest 
{
    public string TerminalId { get; set; }
    public string ProductId { get; set; }
    public string ClerkId { get; set; }
    public string UserId { get; set; }
    public string Amount { get; set; }
    public string InvoiceNo { get; set; }
    public string AccountNumber { get; set; }
    public string Language { get; set; } = "1";
    public string MerchantCode { get; set; }
    public string OrderNo { get; set; }
    public string ExternalUser { get; set; }
}

public static class RegistrationRequestStatus
{
    public const string Authorized = "authorized";
    public const string Awaiting = "awaiting";
    public const string Blocked = "blocked";
    public const string Failed = "failed";
}
