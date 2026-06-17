using System.Text.Json.Serialization;

namespace GoPos.TopupAddon.HelperServices;


public static class ProductMapConfig
{
    [JsonPropertyName("ProductMap")]
    public static Dictionary<string, ProductEntry> ProductMap { get; set; } = new();
}

public class ProductEntry
{
    [JsonPropertyName("CarrierName")]
    public string? CarrierName { get; set; }

    [JsonPropertyName("IglPid")]
    public string? IglPid { get; set; }
}