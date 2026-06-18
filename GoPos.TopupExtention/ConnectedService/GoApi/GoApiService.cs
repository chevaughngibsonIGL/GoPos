using System.Linq.Expressions;
using System.Net.Http;
using System.Windows;
using GoPos.TopupAddon.ConnectedService.Dto;
using GoPos.TopupAddon.ConnectedService.RestRequestClient;
using GoPos.TopupAddon.HelperServices;
using GoPos.TopupAddon.HelperServices.TotpService;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Serilog;

namespace GoPos.TopupAddon.ConnectedService.GoApi;

public class GoApiService : IGoApiService
{

    private string baseUrl;
    private readonly IServiceProvider _serviceProvider;
    private IRestClient _restClient;

    public GoApiService(IRestClient restClient, IServiceProvider serviceProvider)
    {
        _restClient = restClient;
        _serviceProvider = serviceProvider;
        

#if DEBUG
        baseUrl = "https://goapi.interlincgroup.com/";
#else
         baseUrl = "https://goapistaging.interlincgroup.com/";
#endif
        
    }
    
    public async Task<RegistrationResponse?> AuthorizeDevice(RegistrationRequest request)
    {
        try
        {
            
            var endpoint = baseUrl + "api/v2/DesktopTerminal/RegisterDevice";
            var restRequestClient = _serviceProvider.GetRequiredService<IRestRequestClient>();
            var credentialManager = _serviceProvider.GetRequiredService<ICredentialManager>();

            var headers = new Dictionary<string, string>();

            var registrationRequestResponse =
                await restRequestClient.PostAsync<RegistrationResponse>(endpoint, headers, request);

            if (registrationRequestResponse is { Status: RegistrationRequestStatus.Authorized, JWTToken: not null })
            {
                credentialManager.SaveJwt(registrationRequestResponse.JWTToken);
            }

            return registrationRequestResponse;
        }
        catch (TimeoutException)
        {
            return new RegistrationResponse
            {
                Message = "Request timed out. Please check your internet connection and try again.",
                Status = RegistrationRequestStatus.Failed,
            };
        }
        catch (HttpRequestException ex)
        {
            return new RegistrationResponse
            {
                Message = $"Unable to reach server or request failed ",
                Status = RegistrationRequestStatus.Failed,
            };
        }
        catch (InvalidOperationException)
        {
            return new RegistrationResponse
            {
                Message = "Received an invalid response from the server.",
                Status = RegistrationRequestStatus.Failed,
            };
        }
        catch (System.Exception)
        {
            return new RegistrationResponse
            {
                Message = "Failed to register device due to an unexpected error.",
                Status = RegistrationRequestStatus.Failed,
            };
        }
    }


    public async Task<VoucherTopDto> SendTopUp(SMSTopupRequest request)
    {
        try
        {
            var endpoint = baseUrl + "api/v2/PinVoucherSale/SMS/TopUp";
            var restRequestClient = _serviceProvider.GetRequiredService<IRestRequestClient>();
            var credentialManager = _serviceProvider.GetRequiredService<ICredentialManager>();

            string? token = credentialManager.LoadJwt();

            if (token == null)
            {
                RegistrationRequest rr = new();
                var response = await AuthorizeDevice(rr);

                if (response.Status != RegistrationRequestStatus.Authorized)
                {
                    MessageBox.Show($"Top up Failed\nDevice Not Authorized to transact\nDevice Status {response.Status}", "Topup Failure", MessageBoxButton.OK, MessageBoxImage.Error);
                    
                }
            }
            
            if (token != null || token.Length >= 1)
            {
                token = "Bearer " + token;
            }

            request.TerminalId = credentialManager?.JwtContent()?.Terminal;
            request.ClerkId = credentialManager?.JwtContent()?.ClerkId;
            request.MerchantCode = credentialManager?.JwtContent()?.GoMerchantId;

            var headers = new System.Collections.Generic.Dictionary<string, string>();
            headers.Add("X-Authorization", token);

            var deviceToken = credentialManager.LoadDeviceToken();
            if (!string.IsNullOrEmpty(deviceToken))
                headers["X-Device-Token"] = deviceToken;

            var topupResponse = await restRequestClient.PostAsync<VoucherTopDto>(endpoint, headers, request);
            
       

            return topupResponse;
        }
        catch (System.Exception ex)
        {
            MessageBox.Show("Top up Failed", "Topup Failure", MessageBoxButton.OK, MessageBoxImage.Error);
            return new VoucherTopDto();
        }
    }

    public void SendLog(DesktopTerminalLogModelDto logModel)
    {
        throw new NotImplementedException();
    }

    public (string, string) CheckForUpdate(string applicationName)
    {
        throw new NotImplementedException();
    }
}