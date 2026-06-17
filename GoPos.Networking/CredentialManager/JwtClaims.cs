namespace GoPos.Networking.CredentialManager;

public sealed class JwtClaims
{
    public string Terminal    { get; init; } = string.Empty;
    public string ClerkId     { get; init; } = string.Empty;
    public string GoMerchantId { get; init; } = string.Empty;
    public string JwtVersion  { get; init; } = string.Empty;
    public string Iat         { get; init; } = string.Empty;
    public DateTime? Expiration { get; init; }
}
