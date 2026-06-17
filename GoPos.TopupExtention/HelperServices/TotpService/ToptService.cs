using System.Text;
using OtpNet;

namespace GoPos.TopupAddon.HelperServices.TotpService;

public class TotpService:ITotpService
{
    public string GetTotpCode()
    {
        var secureCode = Encoding.ASCII.GetBytes("IgTezSnDUNDSJOIDSJOISFOIJIOSDJOISJOFIHSODUIHASS");

        var totp = new OtpNet.Totp(
            secureCode,
            step: 30,
            mode: OtpHashMode.Sha256,
            6
        );
        
        return totp.ComputeTotp(DateTime.UtcNow);
    }
}