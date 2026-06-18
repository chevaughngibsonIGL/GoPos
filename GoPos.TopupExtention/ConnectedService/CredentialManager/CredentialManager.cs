using System.IdentityModel.Tokens.Jwt;
using CredentialManagement;

namespace GoPos.TopupAddon.ConnectedService;

public class CredentialManager :ICredentialManager
{
    private const string TargetName = "GoPos_JWT";
    private const string UserName = "jwt";

    public string LoadJwt()
    {
        try
        {
            var cred = new Credential { Target = TargetName };
            if (cred.Load())
                return cred.Password;

            return null;
        }
        catch (System.Exception ex)
        {
            throw new JwtStorageException("Error occurred while loading JWT.");
        }
    }

    public void SaveJwt(string jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
            throw new ArgumentException("JWT cannot be null or empty.", nameof(jwt));

        try
        {
            var cred = new Credential
            {
                Target = TargetName,
                Username = UserName,
                Password = jwt,
                PersistanceType = PersistanceType.LocalComputer
            };

            var existing = new Credential { Target = TargetName };
            if (existing.Load())
            {
                existing.Delete();
            }

            if (!cred.Save())
            {
                throw new JwtStorageException("Failed to save JWT to Credential Manager.");
            }
        }
        catch (System.Exception ex)
        {
            throw new JwtStorageException("Error occurred while saving JWT.");
        }
    }
    
    public JwtTokenAccessorDto? JwtContent()
    {
        string jwtTokenString;
        try
        {
            jwtTokenString = LoadJwt(); 
            if (string.IsNullOrEmpty(jwtTokenString))
                return null;
        }
        catch
        {
            return null;
        }

        JwtSecurityToken? jwtToken;
        try
        {
            var handler = new JwtSecurityTokenHandler();
            jwtToken = handler.ReadJwtToken(jwtTokenString); 
        }
        catch
        {
            return null;
        }

        string GetClaim(string type) =>
            jwtToken?.Claims.FirstOrDefault(c => c.Type == type)?.Value ?? string.Empty;

        DateTime? expiration = null;
        var expClaim = GetClaim(JwtRegisteredClaimNames.Exp);
        if (long.TryParse(expClaim, out var expUnix))
        {
            expiration = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
        }

        return new JwtTokenAccessorDto
        {
            Terminal = GetClaim("terminal"),
            ClerkId = GetClaim("clerkId"),
            JwtVersion = GetClaim("jwtversion"),
            GoMerchantId= GetClaim("goMerchantId"),
            Iat = GetClaim(JwtRegisteredClaimNames.Iat),
            Expiration = expiration
        };
    }

    private const string DeviceTokenTarget = "GoPos_DeviceToken";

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

    public class JwtTokenAccessorDto
    {
        public string Terminal { get; set; } = string.Empty;
        public string ClerkId { get; set; } = string.Empty;
        public string GoMerchantId { get; set; } = string.Empty;
        public string JwtVersion { get; set; } = string.Empty;
        public string Iat { get; set; } = string.Empty;
        public DateTime? Expiration { get; set; }
    }

    public class JwtStorageException : System.Exception
    {
        public JwtStorageException()
        {
        }

        public JwtStorageException(string message)
            : base(message)
        {

        }
    }
    

}