using System;

namespace GoPos.Networking.Dto;

using GoPos.Networking.Device;

/// <summary>All fields needed to identify this machine for device registration.</summary>
public sealed class RegistrationRequest
{
    public string MachineGuid       { get; set; } = SystemInfo.MachineGuid;
    public string DeviceName        { get; set; } = SystemInfo.ComputerName;
    public string MacAddress        { get; set; } = SystemInfo.MacAddress;
    public string LocalIpAddress    { get; set; } = SystemInfo.LocalIpAddress;
    public string PublicIpAddress   { get; set; } = string.Empty;
    public string ApplicationType   { get; }      = "GoPos";
    public string ApplicationVersion { get; set; } = SystemInfo.AppVersion;
    public string WindowsVersion    { get; set; } = SystemInfo.OsVersion;
    /// <summary>Populated by GoApiService from GoNetworkingOptions.Country.</summary>
    public string Country           { get; set; } = string.Empty;
}

public sealed class RegistrationResponse
{
    public string   Status     { get; set; } = string.Empty;
    public string   Message    { get; set; } = string.Empty;
    public string?  JWTToken   { get; set; }
    public DateTime? ExpiryDate { get; set; }
}

public sealed class SMSTopupRequest
{
    public string TerminalId    { get; set; } = string.Empty;
    public string ProductId     { get; set; } = string.Empty;
    public string ClerkId       { get; set; } = string.Empty;
    public string UserId        { get; set; } = string.Empty;
    public string Amount        { get; set; } = string.Empty;
    public string InvoiceNo     { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string Language      { get; set; } = "1";
    public string MerchantCode  { get; set; } = string.Empty;
    public string OrderNo       { get; set; } = string.Empty;
    public string ExternalUser  { get; set; } = string.Empty;
}

public static class RegistrationRequestStatus
{
    public const string Authorized = "authorized";
    public const string Awaiting   = "awaiting";
    public const string Blocked    = "blocked";
    public const string Failed     = "failed";
}

public sealed class DesktopTerminalLogModelDto
{
    public string   Application    { get; set; } = string.Empty;
    public string   LogLevel       { get; set; } = string.Empty;
    public string   Message        { get; set; } = string.Empty;
    public string   Exception      { get; set; } = string.Empty;
    public string   AppVersion     { get; set; } = SystemInfo.AppVersion;
    public string   WindowsVersion { get; set; } = SystemInfo.OsVersion;
    public string   LocalIpAddress { get; set; } = SystemInfo.LocalIpAddress;
    public string   RemoteIpAddress { get; set; } = string.Empty;
    public string   MacAddress     { get; set; } = SystemInfo.MacAddress;
    public DateTime Timestamp      { get; set; } = DateTime.UtcNow;
}
