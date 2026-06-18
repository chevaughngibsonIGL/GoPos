using GoPos.Data;

namespace GoPos.Networking.CredentialManager;

using CredentialManagement;
using System.IdentityModel.Tokens.Jwt;

public sealed class CredentialManagerService : ICredentialManager
{
    private const string TargetName = "GoPos_JWT";
    private const string UserName   = "jwt";

    public string? LoadJwt()
    {
        try
        {
            var cred = new Credential { Target = TargetName };
            return cred.Load() ? cred.Password : null;
        }
        catch
        {
            return null;
        }
    }

    public void SaveJwt(string jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
            throw new ArgumentException("JWT cannot be null or empty.", nameof(jwt));

        var existing = new Credential { Target = TargetName };
        if (existing.Load())
            existing.Delete();

        var cred = new Credential
        {
            Target          = TargetName,
            Username        = UserName,
            Password        = jwt,
            PersistanceType = PersistanceType.LocalComputer
        };

        if (!cred.Save())
        {
            ErrorLog.Write("Credential Manager", "Failed to save JWT to Credential Manager.");
            throw new InvalidOperationException("Failed to save JWT to Credential Manager.");
        }
            
    }

    private const string DeviceTokenTarget = "GoPos_DeviceToken";

    public void SaveDeviceToken(string token)
    {
        var existing = new Credential { Target = DeviceTokenTarget };
        if (existing.Load())
            existing.Delete();

        var cred = new Credential
        {
            Target          = DeviceTokenTarget,
            Username        = "device",
            Password        = token,
            PersistanceType = PersistanceType.LocalComputer
        };

        cred.Save();
    }

    public string? LoadDeviceToken()
    {
        try
        {
            var cred = new Credential { Target = DeviceTokenTarget };
            return cred.Load() ? cred.Password : null;
        }
        catch
        {
            return null;
        }
    }

    public JwtClaims? GetClaims()
    {
        string? raw;
        try
        {
            raw = LoadJwt();
            if (string.IsNullOrEmpty(raw)) return null;
        }
        catch { return null; }

        JwtSecurityToken? token;
        try
        {
            token = new JwtSecurityTokenHandler().ReadJwtToken(raw);
        }
        catch { return null; }

        string Claim(string type) =>
            token.Claims.FirstOrDefault(c => c.Type == type)?.Value ?? string.Empty;

        DateTime? expiration = null;
        if (long.TryParse(Claim(JwtRegisteredClaimNames.Exp), out var expUnix))
            expiration = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;

        return new JwtClaims
        {
            Terminal     = Claim("terminal"),
            ClerkId      = Claim("clerkId"),
            GoMerchantId = Claim("goMerchantId"),
            JwtVersion   = Claim("jwtversion"),
            Iat          = Claim(JwtRegisteredClaimNames.Iat),
            Expiration   = expiration
        };
    }
}
