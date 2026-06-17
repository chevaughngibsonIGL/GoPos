namespace GoPos.Data;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Writes error log entries to daily encrypted files under the app data folder.
/// Each line is a DPAPI-protected blob that decrypts to a JSON object.
/// Files are only readable on the machine that wrote them.
/// </summary>
public static class ErrorLog
{
    private static string? _logFolder;
    private static readonly object _fileLock = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition      = JsonIgnoreCondition.WhenWritingNull,
    };

    private static string LogFolder
    {
        get
        {
            if (_logFolder != null) return _logFolder;
            var dbDir  = Path.GetDirectoryName(AppStorage.Instance.DbPath)!;
            _logFolder = Path.Combine(dbDir, "ErrorLogs");
            Directory.CreateDirectory(_logFolder);
            return _logFolder;
        }
    }

    private static string TodayFile =>
        Path.Combine(LogFolder, $"errors-{DateTime.UtcNow:yyyy-MM-dd}.log");

    // ── Write ──────────────────────────────────────────────────────────────────

    public static void Write(string errorType, string message)
    {
        try
        {
            var json      = JsonSerializer.Serialize(new RawEntry(DateTime.UtcNow.ToString("o"), errorType, message), JsonOptions);
            var encrypted = DataSecurity.ProtectData(json);
            if (encrypted == null) return;

            lock (_fileLock)
                File.AppendAllText(TodayFile, encrypted + Environment.NewLine, Encoding.ASCII);
        }
        catch { }
    }

    // ── Read ───────────────────────────────────────────────────────────────────

    public static List<ErrorLogEntry> GetAll(int days = 30)
    {
        var result = new List<ErrorLogEntry>();
        try
        {
            if (!Directory.Exists(LogFolder)) return result;

            var cutoff = DateTime.UtcNow.AddDays(-days).Date;

            var files = Directory.GetFiles(LogFolder, "errors-*.log")
                .OrderByDescending(f => f)
                .ToList();

            foreach (var file in files)
            {
                var datePart = Path.GetFileNameWithoutExtension(file)["errors-".Length..];
                if (DateTime.TryParseExact(datePart, "yyyy-MM-dd", null,
                        DateTimeStyles.None, out var fileDate) && fileDate < cutoff)
                    continue;

                string[] lines;
                lock (_fileLock)
                    lines = File.ReadAllLines(file, Encoding.ASCII);

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var json = DataSecurity.UnprotectData(line);
                    if (json == null) continue;
                    var raw = JsonSerializer.Deserialize<RawEntry>(json, JsonOptions);
                    if (raw == null) continue;
                    result.Add(new ErrorLogEntry
                    {
                        Timestamp = raw.Timestamp ?? string.Empty,
                        ErrorType = raw.ErrorType ?? string.Empty,
                        Message   = raw.Message   ?? string.Empty,
                    });
                }
            }

            result.Sort((a, b) =>
                string.Compare(b.Timestamp, a.Timestamp, StringComparison.Ordinal));
        }
        catch { }
        return result;
    }

    // ── Clear ──────────────────────────────────────────────────────────────────

    public static void Clear()
    {
        try
        {
            if (!Directory.Exists(LogFolder)) return;
            lock (_fileLock)
            {
                foreach (var file in Directory.GetFiles(LogFolder, "errors-*.log"))
                    File.Delete(file);
            }
        }
        catch { }
    }

    // ── Export ─────────────────────────────────────────────────────────────────

    public static void ExportToCsv(string path)
    {
        var entries = GetAll(days: 36500);
        var sb      = new StringBuilder();
        sb.AppendLine("Timestamp,Error Type,Message");
        foreach (var e in entries)
            sb.AppendLine($"{e.DisplayTimestamp},{CsvEscape(e.ErrorType)},{CsvEscape(e.Message)}");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    // ── Prune ──────────────────────────────────────────────────────────────────

    public static void PruneOlderThan(int days = 90)
    {
        try
        {
            if (!Directory.Exists(LogFolder)) return;
            var cutoff = DateTime.UtcNow.AddDays(-days).Date;
            lock (_fileLock)
            {
                foreach (var file in Directory.GetFiles(LogFolder, "errors-*.log"))
                {
                    var datePart = Path.GetFileNameWithoutExtension(file)["errors-".Length..];
                    if (DateTime.TryParseExact(datePart, "yyyy-MM-dd", null,
                            DateTimeStyles.None, out var fileDate) && fileDate < cutoff)
                        File.Delete(file);
                }
            }
        }
        catch { }
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }

    private sealed record RawEntry(
        [property: JsonPropertyName("timestamp")] string? Timestamp,
        [property: JsonPropertyName("errorType")]  string? ErrorType,
        [property: JsonPropertyName("message")]    string? Message);
}

public sealed class ErrorLogEntry
{
    public string Timestamp { get; set; } = string.Empty;
    public string ErrorType { get; set; } = string.Empty;
    public string Message   { get; set; } = string.Empty;

    public string DisplayTimestamp =>
        DateTime.TryParse(Timestamp, null, DateTimeStyles.RoundtripKind, out var dt)
            ? dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")
            : Timestamp;
}
