namespace GoPos.Logger;

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

/// <summary>
/// Central logger shared by GoPos.Settings and GoPos.TopupExtention.
///
/// Logging is OFF by default (level = Fatal so nothing emits).
/// Developer Mode in GoPos.Settings calls Enable() which:
///   1. Updates the in-process LevelSwitch immediately.
///   2. Persists the chosen level to a JSON file in ProgramData.
///   3. GoPos.TopupExtention's FileSystemWatcher picks up the change
///      and applies the same level to its own LevelSwitch — no restart needed.
/// </summary>
public static class GoLogger
{
    private const string ConfigFileName = "log-config.json";
    private const string AppDataFolder  = "GoPos\\TopupAddon";

    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        AppDataFolder, ConfigFileName);

    public static readonly LoggingLevelSwitch LevelSwitch = new(LogEventLevel.Fatal);

    public static ILoggerFactory Factory      { get; private set; } = NullLoggerFactory.Instance;
    public static string         LogFolder    { get; private set; } = string.Empty;
    public static string         LogFile      { get; private set; } = string.Empty;
    public static bool           IsEnabled    => LevelSwitch.MinimumLevel != LogEventLevel.Fatal;
    public static LogEventLevel  CurrentLevel => LevelSwitch.MinimumLevel;
    public static DateTime?      ExpiryUtc    { get; private set; }

    /// <summary>
    /// Call once at application startup before any logging occurs.
    /// appName distinguishes log files — e.g. "GoPos.Settings" or "GoPos.TopupAddon".
    /// </summary>
    public static void Initialize(string appName = "GoPos")
    {
        LogFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            AppDataFolder, "Logs");
        Directory.CreateDirectory(LogFolder);
        LogFile = Path.Combine(LogFolder, $"{appName}-.log");

        // Restore persisted level so logging survives application restarts
        ApplyConfig(LoadConfig());

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.ControlledBy(LevelSwitch)
            .Enrich.WithProperty("App", appName)
            .WriteTo.File(
                path: LogFile,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        Factory = new SerilogLoggerFactory(Log.Logger);
    }

    /// <summary>
    /// Watch the shared config file for changes written by GoPos.Settings.
    /// Call after Initialize() in applications that do not own the log config UI
    /// (i.e. GoPos.TopupExtention). Changes take effect immediately via LevelSwitch.
    /// </summary>
    public static void WatchForChanges()
    {
        var dir = Path.GetDirectoryName(ConfigPath)!;
        Directory.CreateDirectory(dir);

        var watcher = new FileSystemWatcher(dir, ConfigFileName)
        {
            NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };

        watcher.Changed += (_, _) =>
        {
            Thread.Sleep(80); // brief pause for the writer to finish flushing
            ApplyConfig(LoadConfig());
        };
    }

    /// <summary>Enable logging at the given level for up to <paramref name="expiryDays"/> days (1–31).</summary>
    public static void Enable(LogEventLevel level = LogEventLevel.Debug, int expiryDays = 1)
    {
        expiryDays = Math.Clamp(expiryDays, 1, 31);
        var expiry = DateTime.UtcNow.AddDays(expiryDays);
        ExpiryUtc = expiry;
        LevelSwitch.MinimumLevel = level;
        SaveConfig(new LogConfig { Enabled = true, Level = level.ToString(), ExpiryUtc = expiry.ToString("O") });
        Log.Information("Logging enabled at {Level} for {Days} day(s), expires {Expiry:u}", level, expiryDays, expiry);
    }

    /// <summary>Change the active log level without resetting the existing expiry.</summary>
    public static void ChangeLevel(LogEventLevel level)
    {
        LevelSwitch.MinimumLevel = level;
        var config = LoadConfig();
        config.Level = level.ToString();
        SaveConfig(config);
        Log.Information("Log level changed to {Level}", level);
    }

    /// <summary>Disable logging and persist the choice.</summary>
    public static void Disable()
    {
        Log.Information("Logging disabled by developer");
        LevelSwitch.MinimumLevel = LogEventLevel.Fatal;
        ExpiryUtc = null;
        SaveConfig(new LogConfig { Enabled = false, Level = "Fatal", ExpiryUtc = null });
    }

    public static void Flush() => Log.CloseAndFlush();

    // ── Internals ────────────────────────────────────────────────────────────

    private static void ApplyConfig(LogConfig config)
    {
        // Auto-expire: if the session has timed out, disable and persist the change
        if (config.Enabled && config.ExpiryUtc != null)
        {
            if (DateTime.TryParse(config.ExpiryUtc, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var expiry)
                && DateTime.UtcNow >= expiry)
            {
                config.Enabled   = false;
                config.ExpiryUtc = null;
                SaveConfig(config);
            }
        }

        ExpiryUtc = config.Enabled && config.ExpiryUtc != null
            && DateTime.TryParse(config.ExpiryUtc, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var e)
            ? e : null;

        LevelSwitch.MinimumLevel = config.Enabled
            ? ParseLevel(config.Level)
            : LogEventLevel.Fatal;
    }

    private static LogEventLevel ParseLevel(string? level) =>
        Enum.TryParse<LogEventLevel>(level, ignoreCase: true, out var l) ? l : LogEventLevel.Debug;

    private static LogConfig LoadConfig()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new();
            var json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<LogConfig>(json) ?? new();
        }
        catch { return new(); }
    }

    private static void SaveConfig(LogConfig config)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
            File.WriteAllText(ConfigPath,
                JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private sealed class LogConfig
    {
        [JsonPropertyName("enabled")]   public bool    Enabled   { get; set; } = false;
        [JsonPropertyName("level")]     public string  Level     { get; set; } = "Debug";
        [JsonPropertyName("expiryUtc")] public string? ExpiryUtc { get; set; } = null;
    }
}
