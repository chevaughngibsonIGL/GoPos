namespace GoPos.Settings;

using System.Windows;
using GoPos.Data;
using GoPos.Data.Services;
using GoPos.Settings.Services;

public partial class App : Application
{
    public static IConfigRepository Config { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppLogger.Initialize();
        AppStorage.Configure(loggerFactory: AppLogger.Factory);

        var factory = new DbConnectionFactory(AppStorage.Instance.DbPath);
        Config = new ConfigRepository(factory);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppLogger.Flush();
        base.OnExit(e);
    }
}
