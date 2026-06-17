using GoPos.Data.Models;

namespace GoPos.Data.Services;

public interface IConfigRepository
{
    string? GetValue(string key);
    void SetValue(string key, string value);
    IReadOnlyList<AppConfig> GetAll();
}