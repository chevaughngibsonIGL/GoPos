namespace GoPos.Networking.GoApi;

/// <summary>Wraps an API response with a success flag and optional error message.</summary>
public sealed class ApiResult<T>
{
    public bool    Success { get; init; }
    public T?      Data    { get; init; }
    public string? Error   { get; init; }

    public static ApiResult<T> Ok(T data)       => new() { Success = true,  Data = data };
    public static ApiResult<T> Fail(string err) => new() { Success = false, Error = err };
}
