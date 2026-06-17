namespace GoPos.Networking.GoApi;

using GoPos.Networking.Dto;

public interface IGoApiService
{
    /// <summary>Registers this machine with the GoAPI and stores the returned JWT.</summary>
    Task<ApiResult<RegistrationResponse>> AuthorizeDevice();

    /// <summary>Performs an SMS top-up transaction. JWT is injected automatically from the credential store.</summary>
    Task<ApiResult<VoucherTopDto>> SendTopUp(SMSTopupRequest request);

    /// <summary>Sends a log entry to the GoAPI.</summary>
    Task<ApiResult<bool>> SendLog(DesktopTerminalLogModelDto logModel);

    /// <summary>Checks whether an updated version of the application is available.</summary>
    Task<ApiResult<(string Version, string DownloadUrl)>> CheckForUpdate(string applicationName);

    /// <summary>
    /// Registers this device with the GoAPI using the single device token provided during installation.
    /// The server returns a JWT (stored silently in Windows Credential Manager) plus full merchant
    /// configuration: branch, lanes, USB identifiers, carriers, and products.
    /// </summary>
    Task<ApiResult<SetupResponse>> RetrieveSetup(string deviceToken);
}
