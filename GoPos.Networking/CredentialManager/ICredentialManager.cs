namespace GoPos.Networking.CredentialManager;

public interface ICredentialManager
{
    void SaveJwt(string jwt);
    string? LoadJwt();
    JwtClaims? GetClaims();
    void SaveDeviceToken(string token);
    string? LoadDeviceToken();
}