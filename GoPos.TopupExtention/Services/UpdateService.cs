using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using GoPos.Networking.GoApi;
using Microsoft.Extensions.Logging;
using Serilog;

namespace GoPos.TopupExtention.Services;

/// <summary>
/// Checks the GoAPI for a newer desktop release, downloads it in the background,
/// and applies it (with one UAC prompt) after the current transaction closes.
/// </summary>
public sealed class UpdateService
{
    private readonly IGoApiService         _api;
    private readonly ILogger<UpdateService> _log;

    // Must match the name your API uses to look up the correct release record.
    private const string AppName = "TopupExtention";

    // The running exe's directory — the place we need to overwrite on update.
    private static readonly string InstallDir =
        Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;

    // Temp staging folder — safe to write without elevation.
    private static readonly string StagingDir =
        Path.Combine(Path.GetTempPath(), "GoPos.TopupExtention-update");

    public bool   IsUpdateReady  { get; private set; }
    public string PendingVersion { get; private set; } = string.Empty;

    public UpdateService(IGoApiService api, ILogger<UpdateService> log)
    {
        _api = api;
        _log = log;
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Runs in the background after startup. Sets <see cref="IsUpdateReady"/> when done.
    /// Never throws — all errors are logged and swallowed so they can't crash the app.
    /// </summary>
    public async Task CheckAndDownloadAsync()
    {
        try
        {
            var result = await _api.CheckForUpdate(AppName);
            if (!result.Success)
            {
                _log.LogDebug("[Update] CheckForUpdate returned failure: {Error}", result.Error);
                return;
            }

            var (serverVersion, downloadUrl) = result.Data;
            if (string.IsNullOrWhiteSpace(serverVersion) || string.IsNullOrWhiteSpace(downloadUrl))
                return;

            var current = CurrentVersion();
            _log.LogInformation("[Update] Installed: {Current}  Available: {Server}", current, serverVersion);

            if (!IsNewer(serverVersion, current))
            {
                _log.LogDebug("[Update] Already on latest version");
                return;
            }

            _log.LogInformation("[Update] Downloading v{Version} from {Url}", serverVersion, downloadUrl);
            await DownloadAndExtractAsync(downloadUrl);

            PendingVersion = serverVersion;
            IsUpdateReady  = true;
            _log.LogInformation("[Update] v{Version} staged and ready to apply", serverVersion);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "[Update] Background check/download failed — will retry next launch");
        }
    }

    /// <summary>
    /// Writes a PowerShell update script, launches it elevated (UAC), then exits the app.
    /// Call only from the UI thread after the user confirms.
    /// </summary>
    public void ApplyAndExit()
    {
        try
        {
            // The script runs after the app has closed (Start-Sleep gives the process time to exit).
            // It copies the staged files over the install dir, then cleans itself up.
            var script = $"""
                Start-Sleep -Seconds 2
                Copy-Item -Path '{StagingDir}\*' -Destination '{InstallDir}' -Recurse -Force
                Remove-Item -Path '{StagingDir}' -Recurse -Force -ErrorAction SilentlyContinue
                """;

            var scriptPath = Path.Combine(Path.GetTempPath(), "gopos-apply-update.ps1");
            File.WriteAllText(scriptPath, script);

            Process.Start(new ProcessStartInfo
            {
                FileName        = "powershell.exe",
                Arguments       = $"-ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                Verb            = "runas",       // one UAC prompt to copy into the install dir
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "[Update] Failed to launch updater script");
            MessageBox.Show(
                $"Could not launch updater: {ex.Message}\n\nThe update will be applied on next launch.",
                "Update Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            // Exit regardless — either the updater is running, or we logged the error above.
            Application.Current.Shutdown();
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static string CurrentVersion()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static bool IsNewer(string candidate, string installed)
    {
        // Normalize to 3-part version so "1.2.3" and "1.2.3.0" compare equal.
        static Version? Parse(string s)
        {
            var parts = s.Split('.');
            if (parts.Length < 3) s = s + string.Concat(Enumerable.Repeat(".0", 3 - parts.Length));
            return Version.TryParse(s, out var v) ? v : null;
        }

        var cv = Parse(candidate);
        var iv = Parse(installed);
        return cv != null && iv != null && cv > iv;
    }

    private static async Task DownloadAndExtractAsync(string downloadUrl)
    {
        if (Directory.Exists(StagingDir))
            Directory.Delete(StagingDir, recursive: true);
        Directory.CreateDirectory(StagingDir);

        var zipPath = Path.Combine(Path.GetTempPath(), "GoPos.TopupExtention-update.zip");

        using var http     = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        await using var src = await http.GetStreamAsync(downloadUrl);
        await using var dst = File.Create(zipPath);
        await src.CopyToAsync(dst);

        ZipFile.ExtractToDirectory(zipPath, StagingDir, overwriteFiles: true);
        File.Delete(zipPath);
    }
}