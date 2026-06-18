using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using GoPos.Data;
using GoPos.Data.Services;
using GoPos.Networking;
using GoPos.Networking.CredentialManager;
using GoPos.Networking.Dto;
using GoPos.Networking.GoApi;
using GoPos.Networking.Http;
using GoPos.TopupAddon.Exception;
using GoPos.TopupAddon.HelperServices;
using GoPos.TopupAddon.POS;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PinPad;
using GoPos.Logger;
using Serilog;
using Serilog.Events;
using Newtonsoft.Json.Linq;

namespace GoPos.TopupAddon
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public static IHost Host { get; private set; }

        public App()
        {
            GoLogger.Initialize("GoPos.TopupAddon");
            InitializeLoggingFromStorage();
            GoLogger.WatchForChanges();
            ConfigureHost();
            SetupGlobalExceptionCatchers();
        }

        // Reads the persisted log level from the shared SQLite database (written by GoPos.Settings)
        // and applies it so logging is active from the very first line of business logic.
        private static void InitializeLoggingFromStorage()
        {
            try
            {
                AppStorage.Configure();
                var factory = new DbConnectionFactory(AppStorage.Instance.DbPath);
                var config  = new ConfigRepository(factory);

                var enabledStr = config.GetValue("LogEnabled");
                if (bool.TryParse(enabledStr, out var enabled) && enabled)
                {
                    var levelStr = config.GetValue("LogLevel") ?? "Debug";
                    if (Enum.TryParse<LogEventLevel>(levelStr, out var level))
                        GoLogger.Enable(level);
                }
            }
            catch
            {
                // Storage not available — stay at default Fatal level (logging off)
            }
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            EnsureConfigExists();

            try
            {
                if (e.Args.Length > 0)
                {
                    string rawArgs = string.Join(" ", e.Args);
                    Log.Information("Application started with arguments: {Args}", rawArgs);
                }
                else
                {
                    Log.Warning("Application started with no arguments — expected UID AMT SKU");
                    MessageBox.Show(
                        "No Parameters Provided Expecting UID AMT SKU",
                        "Device not found",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                    ShutdownApplication();
                }

                await Host.StartAsync();
                Log.Debug("Host started");

                var topUpArgs = Host.Services.GetRequiredService<TopUpArgs>();
                PopulateArgs(e.Args, topUpArgs);

                if (!await AuthenticateDevice())
                {
                    Log.Warning("Authentication failed — shutting down");
                    ShutdownApplication();
                    return;
                }

                Log.Information("Startup complete — showing main window");
                var mainWindow = Host.Services.GetRequiredService<MainWindow>();
                mainWindow.Show();
            }
            catch (DeviceNotFoundException ex)
            {
                Log.Fatal(ex, "Application failed to connect to PIN pad");
                ErrorLog.Write("Extension Error", $"PIN pad not found at startup: {ex.Message}");
                MessageBox.Show(
                    "Failed connect to pinpad",
                    "Device not found",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                ShutdownApplication();
            }
            catch (System.Exception ex)
            {
                Log.Fatal(ex, "Application failed to start");
                ErrorLog.Write("Application Error", $"Startup failed: {ex.GetType().Name}: {ex.Message}");
                MessageBox.Show(
                    ex.Message,
                    "Startup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                ShutdownApplication();
            }

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Log.Information("Application exiting");
            GoLogger.Flush();
            ShutdownApplication();
            base.OnExit(e);
        }

        private void ShutdownApplication()
        {
            try
            {
                if (Host != null)
                {
                    Host.StopAsync().GetAwaiter().GetResult();
                    Host.Dispose();
                }
                Current.Shutdown();
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Error shutting down host");
                Current.Shutdown();
            }
        }

        private void ConfigureHost()
        {
            Host = Microsoft.Extensions.Hosting.Host
                .CreateDefaultBuilder()
                .UseSerilog()
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<MainWindow>();
                    services.AddSingleton<SerialDevice>(sp =>
                    {
                        var pinPadManager = POS.TSL.PinPad.GetInstance();
                        if (pinPadManager.SerialDevice == null)
                        {
                            throw new DeviceNotFoundException("No compatible PIN pad was found.");
                        }
                        return pinPadManager.SerialDevice;
                    });

                    // Shared SQLite config store — same DB that GoPos.Settings writes to
                    services.AddSingleton<IConfigRepository>(sp =>
                    {
                        var dbFactory = new DbConnectionFactory(AppStorage.Instance.DbPath);
                        return new ConfigRepository(dbFactory);
                    });

                    services.AddSingleton<GoNetworkingOptions>(sp =>
                    {
                        var cfg = new ConfigurationBuilder()
                            .SetBasePath(Directory.GetCurrentDirectory())
                            .AddJsonFile("config.json", optional: true)
                            .Build();

                        var configRepo  = sp.GetRequiredService<IConfigRepository>();

                        // SQLite value takes precedence over config.json; fall back to compiled default
                        var timeoutStr  = configRepo.GetValue("HttpTimeoutSeconds") ?? cfg["HttpTimeoutSeconds"];
                        var timeoutSec  = int.TryParse(timeoutStr, out var t) && t >= 10 ? t : 120;

                        var opts = new GoNetworkingOptions
                        {
                            Country     = cfg["Country"] ?? "Trinidad",
                            HttpTimeout = TimeSpan.FromSeconds(timeoutSec)
                        };

                        var baseUrl = configRepo.GetValue("ApiBaseUrl");
                        if (!string.IsNullOrWhiteSpace(baseUrl))
                            opts.BaseUrl = baseUrl;

                        return opts;
                    });
                    services.AddSingleton<ICredentialManager, CredentialManagerService>();
                    services.AddSingleton<IGoHttpClient, GoHttpClient>();
                    services.AddSingleton<IGoApiService, GoPos.Networking.GoApi.GoApiService>();
                    services.AddSingleton<TopUpArgs>();
                })
                .Build();

            Log.Debug("DI host configured");
        }

        private void SetupGlobalExceptionCatchers()
        {
            DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;

                if (e.Exception is DeviceNotFoundException dnfe)
                {
                    Log.Error(dnfe, "Unhandled DeviceNotFoundException on dispatcher");
                    ErrorLog.Write("Extension Error", $"{dnfe.GetType().Name}: {dnfe.Message}");
                    DeviceNotFoundExceptionGlobalExceptionHandler.Handle(dnfe);
                    MessageBox.Show(
                        "Pinpad not found",
                        "Fatal Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
                else
                {
                    Log.Fatal(e.Exception, "Unhandled exception on dispatcher");
                    ErrorLog.Write("Runtime Exception", $"{e.Exception.GetType().Name}: {e.Exception.Message}");
                    GlobalExceptionHandler.Handle(e.Exception);
                    MessageBox.Show(
                        e.Exception.Message,
                        "Fatal Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }

                ShutdownApplication();
            };
        }

        [Obsolete]
        private void PopulateArgsOld(string[] args, TopUpArgs target)
        {
            if (args.Length > 0)
            {
                var parts = args[0].Split('|');
                if (parts.Length >= 3)
                {
                    target.uid = parts[0];
                    target.amt = parts[1];
                    target.sku = parts[2];
                }
            }
        }

        private static string CleanArgs(string arg)
        {
            const string pattern = "[;,\t\n%^@!`'~&*\\(\\)+=\\{\\}\\[\\]#$?/<>| ]";
            string clean = Regex.Replace(arg, pattern, "");
            return clean;
        }

        private void PopulateArgs(string[] args, TopUpArgs target)
        {
            if (args.Length < 2) return;

            int startIndex = 0;
            if (args[0].Trim().ToLower().Equals("--sale"))
                startIndex = 1;

            try
            {
                JObject json = JObject.Parse(args[startIndex]);

                if (json["uid"] != null) target.uid = (string)json["uid"];
                if (json["amt"] != null) target.amt = (string)json["amt"];
                if (json["sku"] != null) target.sku = (string)json["sku"];

                Log.Information("Parsed JSON arguments — UID: {Uid}, Amount: {Amount}, SKU: {Sku}",
                    target.uid, target.amt, target.sku);
            }
            catch (System.Exception)
            {
                if (args.Length > startIndex)     target.uid = CleanArgs(args[startIndex]);
                if (args.Length > startIndex + 1) target.amt = CleanArgs(args[startIndex + 1]);
                if (args.Length > startIndex + 2) target.sku = CleanArgs(args[startIndex + 2]);

                Log.Information("Parsed positional arguments — UID: {Uid}, Amount: {Amount}, SKU: {Sku}",
                    target.uid, target.amt, target.sku);
            }
        }

        private async Task<bool> AuthenticateDevice()
        {
            Log.Debug("Starting device authentication");

            try
            {
                var apiService        = Host.Services.GetRequiredService<IGoApiService>();
                var credentialManager = Host.Services.GetRequiredService<ICredentialManager>();

                var claims = credentialManager.GetClaims();
                Log.Debug("JWT claims present: {HasClaims}, Expiration: {Expiration}",
                    claims != null, claims?.Expiration?.ToString("o") ?? "n/a");

                if (claims == null || claims.Expiration <= DateTime.UtcNow)
                {
                    Log.Information("JWT missing or expired — registering device");

                    var result = await apiService.AuthorizeDevice();
                    Log.Debug("AuthorizeDevice result — Success: {Success}, Status: {Status}, Error: {Error}",
                        result.Success, result.Data?.Status, result.Error);

                    if (result.Success && result.Data is { Status: RegistrationRequestStatus.Authorized })
                    {
                        Log.Information("Device successfully authorized");
                        return true;
                    }
                    else if (result.Data?.Status == RegistrationRequestStatus.Awaiting)
                    {
                        Log.Warning("Device authorization pending — status: {Status}", result.Data.Status);
                        ErrorLog.Write("API Error", $"Device authorization pending: status={result.Data.Status}");
                        MessageBox.Show(
                            "Awaiting Authorization, Please Contact Support",
                            "Device Unauthorized",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                    }
                    else
                    {
                        var error = result.Error ?? result.Data?.Status?.ToString() ?? "Unknown";
                        Log.Warning("Device authorization failed — error: {Error}", error);
                        ErrorLog.Write("API Error", $"Device authorization failed: {error}");
                        MessageBox.Show(
                            "This Device is not Authorized to transact",
                            "Device Unauthorized",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                    }

                    return false;
                }

                Log.Debug("JWT valid — device authenticated");
                return true;
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Exception during device authentication");
                ErrorLog.Write("API Error", $"Device authentication exception: {ex.GetType().Name}: {ex.Message}");
                MessageBox.Show(
                    $"Device authentication failed: {ex.Message}",
                    "Authentication Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                return false;
            }
        }

        private void EnsureConfigExists()
        {
            string configPath = Path.Combine(Directory.GetCurrentDirectory(), "config.json");

            if (!File.Exists(configPath))
            {
                Log.Warning("config.json not found — writing defaults");
                var defaultConfig = new Dictionary<string, object>
                {
                    ["CastleNo"]   = @"USB\VID_0CA6&PID_A050",
                    ["VerifoneNo"] = @"USB\VID_193A&PID_1000",
                    ["Country"]    = "Trinidad",
                    ["ProductMap"] = new Dictionary<string, object>
                    {
                        ["0000000009200"] = new Dictionary<string, string>
                        {
                            ["CarrierName"] = "BMobile",
                            ["IglPid"]      = "1225"
                        },
                        ["0000000009232"] = new Dictionary<string, string>
                        {
                            ["CarrierName"] = "Digicel",
                            ["IglPid"]      = "1223"
                        }
                    }
                };

                string json = JsonSerializer.Serialize(defaultConfig,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(configPath, json);
                Log.Information("Default config.json written to {Path}", configPath);
            }
        }

        public class TopUpArgs
        {
            public string uid { get; set; }
            public string amt { get; set; }
            public string sku { get; set; }
        }
    }
}
