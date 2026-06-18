using GoPos.Data;

namespace GoPos.Networking.GoApi;

using GoPos.Networking.CredentialManager;
using GoPos.Networking.Dto;
using GoPos.Networking.Http;
using Microsoft.Extensions.Logging;

public sealed class GoApiService : IGoApiService
{
    private readonly IGoHttpClient       _http;
    private readonly ICredentialManager  _credentials;
    private readonly GoNetworkingOptions _options;
    private readonly ILogger<GoApiService> _log;

    public GoApiService(
        IGoHttpClient          http,
        ICredentialManager     credentials,
        GoNetworkingOptions    options,
        ILogger<GoApiService>  log)
    {
        _http        = http;
        _credentials = credentials;
        _options     = options;
        _log         = log;
    }

    // ── AuthorizeDevice ────────────────────────────────────────────────────────

    public async Task<ApiResult<RegistrationResponse>> AuthorizeDevice()
    {
        var endpoint = _options.BaseUrl.TrimEnd('/') + "/api/v2/DesktopTerminal/RegisterDevice";

        // System fields (MAC, IP, MachineGuid, etc.) are pre-populated via property initializers in RegistrationRequest.
        // Country comes from GoNetworkingOptions, configured by the consuming application at startup.
        var payload = new RegistrationRequest { Country = _options.Country };

        try
        {
            var response = await _http.PostAsync<RegistrationResponse>(endpoint, null, payload);

            if (response == null)
                return ApiResult<RegistrationResponse>.Fail("Empty response from server.");

            if (response.Status == RegistrationRequestStatus.Authorized && response.JWTToken != null)
                _credentials.SaveJwt(response.JWTToken);

            return ApiResult<RegistrationResponse>.Ok(response);
        }
        catch (TimeoutException ex)
        {
            _log.LogWarning(ex, "[GoApiService] AuthorizeDevice timed out");
            return ApiResult<RegistrationResponse>.Fail(
                "Request timed out. Check your internet connection and try again.");
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "[GoApiService] AuthorizeDevice network error");
            return ApiResult<RegistrationResponse>.Fail($"Unable to reach server: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[GoApiService] AuthorizeDevice unexpected error");
            return ApiResult<RegistrationResponse>.Fail(
                "Failed to register device due to an unexpected error.");
        }
    }

    // ── SendTopUp ──────────────────────────────────────────────────────────────

    public async Task<ApiResult<VoucherTopDto>> SendTopUp(SMSTopupRequest request)
    {
        var endpoint = _options.BaseUrl.TrimEnd('/') + "/api/v2/PinVoucherSale/SMS/TopUp";

        // Fetch token; re-authorize if missing
        var token = _credentials.LoadJwt();

        if (token == null)
        {
            _log.LogInformation("[GoApiService] No JWT found — attempting re-authorization");
            var authResult = await AuthorizeDevice();

            if (!authResult.Success)
                return ApiResult<VoucherTopDto>.Fail($"Re-authorization failed: {authResult.Error}");

            if (authResult.Data?.Status != RegistrationRequestStatus.Authorized)
                return ApiResult<VoucherTopDto>.Fail(
                    $"Device not authorized (status: {authResult.Data?.Status}).");

            token = _credentials.LoadJwt();
        }

        // Guard: if token is still null after successful auth, something is wrong with credential storage
        if (token == null)
            return ApiResult<VoucherTopDto>.Fail(
                "Authorization succeeded but JWT was not stored in Credential Manager.");

        // Fill terminal/clerk/merchant from stored JWT claims so the caller doesn't need to know them
        var claims = _credentials.GetClaims();
        if (claims != null)
        {
            if (string.IsNullOrEmpty(request.TerminalId))
                request.TerminalId = claims.Terminal;
            if (string.IsNullOrEmpty(request.ClerkId))
                request.ClerkId = claims.ClerkId;
            if (string.IsNullOrEmpty(request.MerchantCode))
                request.MerchantCode = claims.GoMerchantId;
        }

        var headers = new Dictionary<string, string>
        {
            ["X-Authorization"] = $"Bearer {token}"
        };

        var deviceToken = _credentials.LoadDeviceToken();
        if (!string.IsNullOrEmpty(deviceToken))
            headers["X-Device-Token"] = deviceToken;

        try
        {
            var response = await _http.PostAsync<VoucherTopDto>(endpoint, headers, request);
            return response != null
                ? ApiResult<VoucherTopDto>.Ok(response)
                : ApiResult<VoucherTopDto>.Fail("Empty response from server.");
        }
        catch (TimeoutException ex)
        {
            _log.LogWarning(ex, "[GoApiService] SendTopUp timed out");
            return ApiResult<VoucherTopDto>.Fail("Top-up request timed out.");
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "[GoApiService] SendTopUp network error");
            return ApiResult<VoucherTopDto>.Fail($"Network error during top-up: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[GoApiService] SendTopUp unexpected error");
            return ApiResult<VoucherTopDto>.Fail($"Unexpected error: {ex.Message}");
        }
    }

    // ── SendLog ────────────────────────────────────────────────────────────────

    public async Task<ApiResult<bool>> SendLog(DesktopTerminalLogModelDto logModel)
    {
        var endpoint = _options.BaseUrl.TrimEnd('/') + "/api/v2/DesktopTerminal/Log";

        var token = _credentials.LoadJwt();
        if (token == null)
            return ApiResult<bool>.Fail(
                "No JWT found — device must be authorized before sending logs.");

        var headers = new Dictionary<string, string>
        {
            ["X-Authorization"] = $"Bearer {token}"
        };

        try
        {
            await _http.PostAsync<object>(endpoint, headers, logModel);
            return ApiResult<bool>.Ok(true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[GoApiService] SendLog failed");
            return ApiResult<bool>.Fail(ex.Message);
        }
    }

    // ── CheckForUpdate ─────────────────────────────────────────────────────────

    public async Task<ApiResult<(string Version, string DownloadUrl)>> CheckForUpdate(string applicationName)
    {
        var endpoint = _options.BaseUrl.TrimEnd('/') +
                       $"/api/v2/DesktopTerminal/CheckForUpdate?application={Uri.EscapeDataString(applicationName)}";

        try
        {
            var response = await _http.GetAsync<UpdateCheckResponse>(endpoint);
            if (response == null)
                return ApiResult<(string, string)>.Fail("Empty response from server.");

            return ApiResult<(string, string)>.Ok(
                (response.Version ?? string.Empty, response.DownloadUrl ?? string.Empty));
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[GoApiService] CheckForUpdate failed");
            return ApiResult<(string, string)>.Fail(ex.Message);
        }
    }

    // ── RetrieveSetup ──────────────────────────────────────────────────────────

    public async Task<ApiResult<SetupResponse>> RetrieveSetup(string deviceToken)
    {
        var endpoint = _options.BaseUrl.TrimEnd('/') + "/api/v2/DesktopTerminal/Setup";

        var payload = new SetupRequest { DeviceToken = deviceToken };
        var headers = new Dictionary<string, string> { ["X-Device-Token"] = deviceToken };

        try
        {
            var response = await _http.PostAsync<SetupResponse>(endpoint, headers, payload);
            if (response == null)
                return ApiResult<SetupResponse>.Fail("Empty response from server.");

            // Store JWT silently — the user never sees this
            if (!string.IsNullOrEmpty(response.JwtToken))
                _credentials.SaveJwt(response.JwtToken);

            // Store device token so it can be included in subsequent transaction calls
            _credentials.SaveDeviceToken(deviceToken);

            return ApiResult<SetupResponse>.Ok(response);
        }
        catch (TimeoutException ex)
        {
            _log.LogWarning(ex, "[GoApiService] RetrieveSetup timed out");
            ErrorLog.Write("Network Error", $"RetrieveSetup timed out: {ex.GetType().Name}: {ex.Message}");
            return ApiResult<SetupResponse>.Fail("Request timed out. Check your internet connection.");
        }
        catch (HttpRequestException ex)
        {
            _log.LogWarning(ex, "[GoApiService] RetrieveSetup network error");
            ErrorLog.Write("Network Error", $"RetrieveSetup network error: {ex.GetType().Name}: {ex.Message}");
            return ApiResult<SetupResponse>.Fail($"Network error: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[GoApiService] RetrieveSetup unexpected error");
            ErrorLog.Write("Network Error", $"RetrieveSetup unexpected error: {ex.GetType().Name}: {ex.Message}");
            return ApiResult<SetupResponse>.Fail($"Unexpected error: {ex.Message}");
        }
    }

    private sealed class UpdateCheckResponse
    {
        public string? Version     { get; set; }
        public string? DownloadUrl { get; set; }
    }
}
