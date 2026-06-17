namespace GoPos.Settings.Services;

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

public sealed class PinPadDeviceEntry
{
    [JsonPropertyName("name")]   public string Name  { get; set; } = string.Empty;
    [JsonPropertyName("vidPid")] public string VidPid { get; set; } = string.Empty;
}

/// <summary>
/// Reads and writes the configurable PIN pad device list from AppConfig.
/// The list is stored as a JSON array under the key "PinPadDevices".
/// The user's selected device name is stored under "SelectedPinPad".
/// </summary>
public static class PinPadStore
{
    private const string DevicesKey  = "PinPadDevices";
    private const string SelectedKey = "SelectedPinPad";

    private static readonly List<PinPadDeviceEntry> DefaultDevices =
    [
        new() { Name = "Castle Vega3000", VidPid = @"USB\VID_0CA6&PID_A050" },
        new() { Name = "Verifone P1000",  VidPid = @"USB\VID_193A&PID_1000" },
    ];

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy   = JsonNamingPolicy.CamelCase,
        WriteIndented          = false,
    };

    public static List<PinPadDeviceEntry> GetDevices()
    {
        var json = App.Config.GetValue(DevicesKey);
        if (string.IsNullOrWhiteSpace(json))
            return [.. DefaultDevices];

        try
        {
            return JsonSerializer.Deserialize<List<PinPadDeviceEntry>>(json, JsonOpts)
                   ?? [.. DefaultDevices];
        }
        catch
        {
            return [.. DefaultDevices];
        }
    }

    public static void SaveDevices(IEnumerable<PinPadDeviceEntry> devices)
        => App.Config.SetValue(DevicesKey, JsonSerializer.Serialize(devices, JsonOpts));

    public static string? GetSelected()
        => App.Config.GetValue(SelectedKey);

    public static void SaveSelected(string name)
        => App.Config.SetValue(SelectedKey, name);
}
