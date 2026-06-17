namespace GoPos.Settings.Services;

using System.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

/// <summary>
/// Manages the application-wide Serilog logger. Logging is OFF by default.
/// Developer Mode enables it at runtime without restarting the application.
/// </summary>
internal static class AppLogger
{
    public static readonly LoggingLevelSwitch LevelSwitch = new(LogEventLevel.Fatal);

    public static ILoggerFactory Factory { get; private set; } = NullLoggerFactory.Instance;
    public static string LogFolder       { get; private set; } = string.Empty;
    public static string LogFilePath     { get; private set; } = string.Empty;

    public static bool IsEnabled => LevelSwitch.MinimumLevel != LogEventLevel.Fatal;

    public static LogEventLevel CurrentLevel => LevelSwitch.MinimumLevel;

    public static void Initialize()
    {
        LogFolder   = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
        LogFilePath = Path.Combine(LogFolder, "settings-.log");
        Directory.CreateDirectory(LogFolder);

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.ControlledBy(LevelSwitch)
            .WriteTo.File(
                path: LogFilePath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        Factory = new SerilogLoggerFactory(Log.Logger);
    }

    public static void Enable(LogEventLevel level = LogEventLevel.Debug)
    {
        LevelSwitch.MinimumLevel = level;
        Log.Information("Logging enabled at level {Level} by developer", level);
    }

    public static void Disable()
    {
        Log.Information("Logging disabled by developer");
        LevelSwitch.MinimumLevel = LogEventLevel.Fatal;
    }

    public static void Flush() => Log.CloseAndFlush();
}
