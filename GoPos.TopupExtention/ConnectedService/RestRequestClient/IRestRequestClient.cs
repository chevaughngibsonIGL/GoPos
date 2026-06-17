namespace GoPos.TopupAddon.ConnectedService.RestRequestClient;

public interface IRestRequestClient
{
    Task<T?> GetAsync<T>(string? url, Dictionary<string, string>? headers = null);
    Task<T?> PostAsync<T>(string? url, Dictionary<string, string>? headers = null, object? body = null);
}