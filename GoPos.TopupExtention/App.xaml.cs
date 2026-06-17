using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Ports;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using GoPos.TopupAddon.ConnectedService;
using GoPos.TopupAddon.ConnectedService.Dto;
using GoPos.TopupAddon.ConnectedService.GoApi;
using GoPos.TopupAddon.ConnectedService.RestRequestClient;
using GoPos.TopupAddon.Exception;
using GoPos.TopupAddon.HelperServices;
using GoPos.TopupAddon.POS;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PinPad;
using RestSharp;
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
            ConfigureLogger();
            ConfigureHost();
            SetupGlobalExceptionCatchers();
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
                    Log.Information("Application started with no arguments.");
                    MessageBox.Show(
                        "No Parameters Provided Expecting UID AMT SKU",
                        "Device not found",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                    ShutdownApplication();
                }
                
                await Host.StartAsync();

                var topUpArgs = Host.Services.GetRequiredService<TopUpArgs>();
                PopulateArgs(e.Args, topUpArgs);
                    
                if (!await AuthenticateDevice())
                {
                    ShutdownApplication();
                    return;
                }
                else
                {
                    var mainWindow = Host.Services.GetRequiredService<MainWindow>();
                    mainWindow.Show();
                }
            }
            catch (DeviceNotFoundException ex)
            {
                Log.Fatal(ex, "Application failed connect to pinpad");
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
                    services.AddSingleton<ICredentialManager, CredentialManager>();
                    services.AddSingleton<IRestClient, RestClient>();
                    services.AddSingleton<IRestRequestClient, RestRequestClient>();
                    services.AddSingleton<IGoApiService, GoApiService>();
                    services.AddSingleton<TopUpArgs>();
                })
                .Build();
        }

        private void ConfigureLogger()
        {
            string logDirectory = Path.Combine(Directory.GetCurrentDirectory(), "Logs");

            if (!Directory.Exists(logDirectory))
                Directory.CreateDirectory(logDirectory);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .Enrich.WithProperty("Application", "GoPos.TopupAddon")
                .WriteTo.Console(
                    outputTemplate: "{Timestamp:HH:mm:ss} [{Level:u3}] {Message:lj} {Exception}")
                .WriteTo.File(
                    path: Path.Combine(logDirectory, $"{DateTime.Now:yyyy-MM-dd}.txt"),
                    restrictedToMinimumLevel: LogEventLevel.Debug,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 30,
                    outputTemplate:
                    "{NewLine}{Timestamp:yyyy-MM-dd HH:mm:ss} [{Level:u3}] {Message:lj} {Exception}"
                )
                .CreateLogger();

            Log.Debug("Logger configured. Logs are stored in: {LogDirectory}", logDirectory);
        }

        private void SetupGlobalExceptionCatchers()
        {
            DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;

                if (e.Exception is DeviceNotFoundException dnfe)
                {
                    DeviceNotFoundExceptionGlobalExceptionHandler.Handle(dnfe);
                    Log.Error(e.Exception, "Pinpad not connected");
                    MessageBox.Show(
                        "Pinpad not found",
                        "Fatal Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
                else
                {
                    GlobalExceptionHandler.Handle(e.Exception);
                    Log.Error(e.Exception, "Unhandled exception caught in dispatcher");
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

            // find the --sale flag then work with args after it
            int startIndex = 0;
            if (args[0].Trim().ToLower().Equals("--sale"))
                startIndex = 1;

            try
            {
                // attempt json parse on first real arg
                JObject json = JObject.Parse(args[startIndex]);

                if (json["uid"] != null) target.uid = (string)json["uid"];
                if (json["amt"] != null) target.amt = (string)json["amt"];
                if (json["sku"] != null) target.sku = (string)json["sku"];

                Log.Information("Parsed JSON Arguments - UID: {uid}, AMT: {amt}, SKU: {sku}",
                    target.uid, target.amt, target.sku);
            }
            catch (System.Exception)
            {
                // fallback to positional args after --sale
                if (args.Length > startIndex)     target.uid = CleanArgs(args[startIndex]);
                if (args.Length > startIndex + 1) target.amt = CleanArgs(args[startIndex + 1]);
                if (args.Length > startIndex + 2) target.sku = CleanArgs(args[startIndex + 2]);

                Log.Information("Parsed Legacy Arguments - UID: {uid}, AMT: {amt}, SKU: {sku}",
                    target.uid, target.amt, target.sku);
            }
        }

        private async Task<bool> AuthenticateDevice()
        {
            Log.Debug("Starting device authentication");

            try
            {
                var apiService = Host.Services.GetRequiredService<IGoApiService>();
                var credentialManager = Host.Services.GetRequiredService<ICredentialManager>();

                Log.Debug("Retrieving JWT content ");
                var jwtContent = credentialManager.JwtContent();

                if (jwtContent == null || jwtContent.Expiration <= DateTime.UtcNow)
                {
                    Log.Information("JWT is missing or expired. Proceeding with device registration.");

                    var configuration = new ConfigurationBuilder()
                        .SetBasePath(Directory.GetCurrentDirectory())
                        .AddJsonFile("config.json", optional: true)
                        .Build();

                    var country = configuration["Country"];
                    Log.Debug("Country from configuration: {Country}", country);

                    if (string.IsNullOrEmpty(country))
                    {
                        Log.Warning("Country not present in config.json. Shutting down application.");
                        MessageBox.Show(
                            "Country Not Present in config.json",
                            "Device Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                    }

                    Log.Debug("Registering device with Go API");
                    var rr = new RegistrationRequest();
                    var response = await apiService.AuthorizeDevice(rr);
                    

                    if (response is { Status: RegistrationRequestStatus.Authorized })
                    {
                        Log.Information("Device successfully authorized");
                        return true;
                    }else if (response is { Status : RegistrationRequestStatus.Awaiting })
                    {
                        Log.Warning("Device authorization failed. Status: {Status}", response.Status);
                        MessageBox.Show(
                            "Awaiting Authroization, Please Contant Support",
                            "Device Unauthorized",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                    }
                    else
                    {
                        Log.Warning("Device authorization failed. Status: {Status}", response.Status);
                        MessageBox.Show(
                            "This Device is not Authorized to transact",
                            "Device Unauthorized",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                    }

                    return false;
                }
                else
                {
                    Log.Debug("Device Authenticated");
                    return true;
                }
            }
            catch (System.Exception ex)
            {
                Log.Error(ex, "Exception occurred during device authentication");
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
                var defaultConfig = new Dictionary<string, object>
                {
                    ["CastleNo"] = @"USB\VID_0CA6&PID_A050",
                    ["VerifoneNo"] = @"USB\VID_193A&PID_1000",
                    ["Country"] = "Trinidad",
                    ["ProductMap"] = new Dictionary<string, object>
                    {
                        ["0000000009200"] = new Dictionary<string, string>
                        {
                            ["CarrierName"] = "BMobile",
                            ["IglPid"] = "1225"
                        },
                        ["0000000009232"] = new Dictionary<string, string>
                        {
                            ["CarrierName"] = "Digicel",
                            ["IglPid"] = "1223"
                        }
                    }
                };

                string json =
                    JsonSerializer.Serialize(defaultConfig, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(configPath, json);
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