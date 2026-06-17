namespace GoPos.Networking.Http;

using System.Text.Json;
using RestSharp;

public sealed class GoHttpClient : IGoHttpClient
{
    private readonly RestClient _client;

    public GoHttpClient(GoNetworkingOptions options)
    {
        var clientOptions = new RestClientOptions { Timeout = options.HttpTimeout };
        _client = new RestClient(clientOptions);
    }

    public async Task<T?> GetAsync<T>(string url, Dictionary<string, string>? headers = null)
    {
        var request = new RestRequest(url, Method.Get);
        AddHeaders(request, headers);

        var response = await _client.ExecuteAsync(request);

        if (!response.IsSuccessful)
            throw new HttpRequestException(
                $"GET {url} failed: {(int)response.StatusCode} {response.StatusCode}. Response: {response.Content}",
                null, response.StatusCode);

        return Deserialize<T>(url, response.Content);
    }

    public async Task<T?> PostAsync<T>(string url, Dictionary<string, string>? headers = null, object? body = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL cannot be null or empty.", nameof(url));

        var request = new RestRequest(url, Method.Post);
        AddHeaders(request, headers);

        if (body != null)
            request.AddJsonBody(body);

        RestResponse response;
        try
        {
            response = await _client.ExecuteAsync(request);
        }
        catch (TaskCanceledException ex)
        {
            throw new TimeoutException($"Request to {url} timed out.", ex);
        }

        if (!response.IsSuccessful)
            throw new HttpRequestException(
                $"POST {url} failed: {(int)response.StatusCode} {response.StatusCode}. Response: {response.Content}",
                null, response.StatusCode);

        return Deserialize<T>(url, response.Content);
    }

    private static void AddHeaders(RestRequest request, Dictionary<string, string>? headers)
    {
        if (headers == null) return;
        foreach (var (key, value) in headers)
            request.AddHeader(key, value);
    }

    private static T? Deserialize<T>(string url, string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(
                content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Failed to deserialize response from {url}. Content: {content}", ex);
        }
    }
}
