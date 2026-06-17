using System.Text.Json.Serialization;

namespace GoPos.TopupAddon.ConnectedService.Dto;

public class VoucherTopUpDtoRequest
{
    public string TerminalId { get; set; }
    public string ProductId { get; set; }
    public string ClerkId { get; set; }
    public string Amount { get; set; }
    public string InvoiceNo { get; set; }
    public string AccountId { get; set; }
    public string Language { get; set; }
    public string Platform { get; set; }
}

public class VoucherTopDto
{
    [JsonPropertyName("lookUpXMLData")] public object? LookUpXMLData { get; set; }

    [JsonPropertyName("invoiceNo")] public string? InvoiceNo { get; set; }

    [JsonPropertyName("pin")] public string? Pin { get; set; }

    [JsonPropertyName("controlNo")] public string? ControlNo { get; set; }

    [JsonPropertyName("carrierControlNo")] public string? CarrierControlNo { get; set; }

    [JsonPropertyName("customerServiceNo")]
    public string? CustomerServiceNo { get; set; }

    [JsonPropertyName("transactionDateTime")]
    public string? TransactionDateTime { get; set; }

    [JsonPropertyName("resultCode")] public object? ResultCode { get; set; }

    [JsonPropertyName("transactionId")] public string? TransactionId { get; set; }

    [JsonPropertyName("isSystemError")] public bool? IsSystemError { get; set; }

    [JsonPropertyName("requestedInvoiceId")]
    public string? RequestedInvoiceId { get; set; }

    [JsonPropertyName("authCode")] public object? AuthCode { get; set; }

    [JsonPropertyName("authorization")] public object? Authorization { get; set; }

    [JsonPropertyName("units")] public object? Units { get; set; }

    [JsonPropertyName("useHtmlTemplate")] public bool? UseHtmlTemplate { get; set; }

    [JsonPropertyName("sunmiMessage")] public object? SunmiMessage { get; set; }

    [JsonPropertyName("mediaTypeId")] public object? MediaTypeId { get; set; }

    [JsonPropertyName("arrear")] public object? Arrear { get; set; }

    [JsonPropertyName("serviceCharge")] public object? ServiceCharge { get; set; }

    [JsonPropertyName("utilityLevy")] public object? UtilityLevy { get; set; }

    [JsonPropertyName("vat")] public object? Vat { get; set; }

    [JsonPropertyName("chargedUnits")] public object? ChargedUnits { get; set; }

    [JsonPropertyName("totalPrice")] public object? TotalPrice { get; set; }

    [JsonPropertyName("tariff")] public object? Tariff { get; set; }

    [JsonPropertyName("receipt")] public object? Receipt { get; set; }

    [JsonPropertyName("utilityDisplayMessage")]
    public string? UtilityDisplayMessage { get; set; }

    [JsonPropertyName("responseCode")] public string? ResponseCode { get; set; }

    [JsonPropertyName("responseMessage")] public string? ResponseMessage { get; set; }

    [JsonPropertyName("result")] public object? Result { get; set; }
}