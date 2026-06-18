namespace GoPos.TopupAddon.ConnectedService;

public interface ICredentialManager
{
    public void SaveJwt(string jwt);
    public string LoadJwt();
    public CredentialManager.JwtTokenAccessorDto? JwtContent();
    public string? LoadDeviceToken();
}