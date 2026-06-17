using System.Collections.Generic;
using System.Threading.Tasks;

namespace GoPos.Networking.Http;

public interface IGoHttpClient
{
    Task<T?> GetAsync<T>(string url, Dictionary<string, string>? headers = null);
    Task<T?> PostAsync<T>(string url, Dictionary<string, string>? headers = null, object? body = null);
}
