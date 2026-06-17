namespace GoPos.Networking.CredentialManager;

public interface ICredentialManager
{
    void SaveJwt(string jwt);
    string? LoadJwt();
    JwtClaims? GetClaims();
}