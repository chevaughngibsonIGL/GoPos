namespace GoPos.Networking.Dto;

using System.Text.Json.Serialization;

public sealed class SetupRequest
{
    [JsonPropertyName("deviceToken")] public string DeviceToken { get; set; } = string.Empty;
}

public sealed class SetupResponse
{
    /// <summary>
    /// JWT returned by the server and stored in Windows Credential Manager.
    /// Never surfaced in the UI — used internally for all transaction calls.
    /// </summary>
    [JsonPropertyName("jwtToken")]       public string?                 JwtToken       { get; set; }
    [JsonPropertyName("branchId")]       public string?                 BranchId       { get; set; }
    [JsonPropertyName("branchName")]     public string?                 BranchName     { get; set; }
    [JsonPropertyName("lanes")]          public List<string>?           Lanes          { get; set; }
    [JsonPropertyName("usbIdentifiers")] public List<UsbIdentifierDto>? UsbIdentifiers { get; set; }
    [JsonPropertyName("carriers")]       public List<CarrierDto>?       Carriers       { get; set; }
    [JsonPropertyName("products")]       public List<ProductDto>?       Products       { get; set; }
    [JsonPropertyName("merchantId")]     public string?                 MerchantId     { get; set; }
    [JsonPropertyName("terminalId")]     public string?                 TerminalId     { get; set; }
    [JsonPropertyName("terminalName")]   public string?                 TerminalName   { get; set; }
    [JsonPropertyName("terminalPass")]   public string?                 TerminalPass   { get; set; }
}

public sealed class UsbIdentifierDto
{
    /// <summary>Matches the AppConfig key — e.g. "CastleNo" or "VerifoneNo".</summary>
    [JsonPropertyName("deviceType")] public string? DeviceType { get; set; }
    [JsonPropertyName("vidPid")]     public string? VidPid     { get; set; }
}

public sealed class CarrierDto
{
    [JsonPropertyName("carrierId")]   public int    CarrierId   { get; set; }
    [JsonPropertyName("carrierName")] public string CarrierName { get; set; } = string.Empty;
}

public sealed class ProductDto
{
    [JsonPropertyName("productId")]   public int    ProductId   { get; set; }
    [JsonPropertyName("productName")] public string ProductName { get; set; } = string.Empty;
    [JsonPropertyName("carrierId")]   public int    CarrierId   { get; set; }
}
