namespace GoPos.Networking;

using GoPos.Networking.CredentialManager;
using GoPos.Networking.GoApi;
using GoPos.Networking.Http;
using Microsoft.Extensions.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers all GoPos.Networking services with the DI container.
    /// </summary>
    /// <example>
    /// services.AddGoNetworking(opts => {
    ///     opts.Country = App.Config.GetValue("Country") ?? "Trinidad";
    ///     opts.BaseUrl = App.Config.GetValue("ApiBaseUrl") ?? opts.BaseUrl;
    /// });
    /// </example>
    public static IServiceCollection AddGoNetworking(
        this IServiceCollection services,
        Action<GoNetworkingOptions>? configure = null)
    {
        var options = new GoNetworkingOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);
        services.AddSingleton<IGoHttpClient, GoHttpClient>();
        services.AddSingleton<ICredentialManager, CredentialManagerService>();
        services.AddSingleton<IGoApiService, GoApiService>();

        return services;
    }
}
