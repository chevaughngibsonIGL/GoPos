using System;
using System.Linq;

namespace GoPos.Networking.Device;

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.Win32;

/// <summary>
/// Read-only system information populated once at class load.
/// Used by RegistrationRequest to identify this machine to the GoAPI.
/// </summary>
public static class SystemInfo
{
    public static string ComputerName   { get; } = Environment.MachineName;
    public static string OsVersion      { get; } = Environment.OSVersion.ToString();
    public static string MacAddress     { get; } = ResolveMacAddress();
    public static string LocalIpAddress { get; } = ResolveLocalIpAddress();
    public static string MachineGuid    { get; } = ResolveMachineGuid() ?? string.Empty;
    public static string AppVersion     { get; } = ResolveAppVersion();

    private static string ResolveMachineGuid()
    {
        try
        {
            return Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography",
                "MachineGuid", null) as string ?? string.Empty;
        }
        catch { return string.Empty; }
    }

    private static string ResolveLocalIpAddress()
    {
        try
        {
            foreach (var ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                    return ip.ToString();
        }
        catch { }
        return "Unknown";
    }

    private static string ResolveMacAddress()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    nic.GetPhysicalAddress().GetAddressBytes().Length > 0)
                {
                    return string.Join(":", nic.GetPhysicalAddress()
                        .GetAddressBytes()
                        .Select(b => b.ToString("X2")));
                }
            }
        }
        catch { }
        return "Unknown";
    }

    private static string ResolveAppVersion()
    {
        // Entry assembly gives the consuming app's version, not the library's
        return Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "1.0.0";
    }
}
