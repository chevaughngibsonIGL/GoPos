using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GoPos.TopupAddon.HelperServices;

public static class SystemInformation
{
    public static string ComputerName { get; } = Environment.MachineName;
    public static string OsVersion { get; } = Environment.OSVersion.ToString();
    public static string FrameworkVersion = RuntimeInformation.FrameworkDescription;
    public static string OsArchitecture = RuntimeInformation.OSArchitecture.ToString();
    public static string MacAddress = GetMacAddress();
    public static string LocalIpAddress = GetLocalIpAddress();
    public static string MachineGUID = GetMachineGUID()!;

    
    public static string? GetMachineGUID()
    {
        return (string)Registry
            .GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography",
                "MachineGuid",
                null)!;
    }

    public static string GetLocalIpAddress()
    {
        try
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    return ip.ToString();
                }
            }
        }
        catch
        {
        }

        return "Unknown";
    }

    public static string GetMacAddress()
    {
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    nic.GetPhysicalAddress().GetAddressBytes().Length > 0)
                {
                    return string.Join(":",
                        nic.GetPhysicalAddress()
                            .GetAddressBytes()
                            .Select(b => b.ToString("X2")));
                }
            }
        }
        catch
        {
        }

        return "Unknown";
    }


    public static string ApplicationVersion = Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        ?.InformationalVersion ?? "1.0.0";
}