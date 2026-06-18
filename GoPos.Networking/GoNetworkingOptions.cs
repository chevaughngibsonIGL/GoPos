namespace GoPos.Networking;

/// <summary>
/// Runtime configuration for the networking library.
/// Populate via AddGoNetworking(opts => { ... }) at application startup.
/// </summary>
public sealed class GoNetworkingOptions
{
    /// <summary>GoAPI base URL. Override for staging environments.</summary>
    ///

#if  debug
    public string BaseUrl { get; set; } = "https://goapistaging.interlincgroup.com/";
#else
    public string BaseUrl { get; set; } = "https://goapi.interlincgroup.com/";
#endif
    
   

    /// <summary>Country value sent in device registration requests.</summary>
    public string Country { get; set; } = "Trinidad";

    /// <summary>HTTP request timeout applied to all API calls.</summary>
    public TimeSpan HttpTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Device token obtained during initial setup (RetrieveSetup).
    /// Sent as X-Device-Token header on every subsequent API call.
    /// </summary>
    public string DeviceToken { get; set; } = string.Empty;
}
