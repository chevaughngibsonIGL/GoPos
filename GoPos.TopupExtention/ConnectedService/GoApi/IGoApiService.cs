using GoPos.TopupAddon.ConnectedService.Dto;

namespace GoPos.TopupAddon.ConnectedService.GoApi;

public interface IGoApiService
{
    public Task<RegistrationResponse?> AuthorizeDevice(RegistrationRequest request);
    public Task<VoucherTopDto> SendTopUp(SMSTopupRequest request);
    public void SendLog(DesktopTerminalLogModelDto logModel);
    public (string,string) CheckForUpdate(string applicationName);
    
}