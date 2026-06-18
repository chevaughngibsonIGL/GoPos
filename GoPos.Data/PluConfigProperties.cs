namespace GoPos.Data;

public class PluConfigProperties
{
    public int      ID           { get; set; }
    public string?  CarrierID    { get; set; }
    public string?  CarrierName  { get; set; }
    public string?  MerchantID   { get; set; }
    public string?  PluCode      { get; set; }
    public string?  ProductName  { get; set; }
    public string?  IGLProductId { get; set; }
    public decimal? Amount       { get; set; }

    // null Amount = DTU (variable-amount product); the transaction amount comes from the POS CLI arg
    public bool IsDtu => Amount == null;
}
