using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using RestSharp;

namespace GoPos.Networking.RestRequestClient;

public class RestRequestClient : IRestRequestClient
{
    private readonly RestClient _client;

    public RestRequestClient()
    {
        var options = new RestClientOptions { Timeout = TimeSpan.FromMinutes(2) };
        _client = new RestClient(options);
    }

    public async Task<T?> GetAsync<T>(string? url, Dictionary<string, string>? headers = null)
    {
        
        var request = new RestRequest(url, Method.Get);
        if (headers != null)
            foreach (var header in headers)
            {
                request.AddHeader(header.Key, header.Value);
            }

        var response = await _client.ExecuteAsync(request);

        if (!response.IsSuccessful)
            throw new System.Exception($"GET request failed: {response.StatusCode} - {response.Content}");

        return string.IsNullOrWhiteSpace(response.Content)
            ? default
            : JsonSerializer.Deserialize<T>(response.Content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    public async Task<T?> PostAsync<T>(
        string? url,
        Dictionary<string, string>? headers = null,
        object? body = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("URL cannot be null or empty.", nameof(url));

        var request = new RestRequest(url, Method.Post);

        if (headers != null)
            foreach (var header in headers)
                request.AddHeader(header.Key, header.Value);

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
        catch (HttpRequestException ex)
        {
            throw new HttpRequestException($"Network error while calling {url}", ex);
        }
        catch (System.Exception ex)
        {
            throw new InvalidOperationException($"Unexpected error while calling {url}", ex);
        }

        if (!response.IsSuccessful)
        {
            throw new HttpRequestException(
                $"POST {url} failed with status {(int)response.StatusCode} ({response.StatusCode}). Response: {response.Content}",
                null,
                response.StatusCode);
        }

        if (string.IsNullOrWhiteSpace(response.Content))
            return default;

        try
        {
            return JsonSerializer.Deserialize<T>(
                response.Content,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Failed to deserialize response from {url}. Content: {response.Content}",
                ex);
        }
    }
}