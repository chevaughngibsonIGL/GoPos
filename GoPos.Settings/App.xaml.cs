namespace GoPos.Settings;

using System;
using System.Windows;
using GoPos.Data;
using GoPos.Data.Services;
using GoPos.Logger;
using GoPos.Settings.Services;

public partial class App : Application
{
    public static IConfigRepository Config { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        GoLogger.Initialize("GoPos.Settings");
        AppStorage.Configure(loggerFactory: GoLogger.Factory);

        DispatcherUnhandledException += (_, args) =>
        {
            ErrorLog.Write("Application Error",
                $"{args.Exception.GetType().Name}: {args.Exception.Message}");
        };

        ErrorLog.PruneOlderThan(days: 90);

        var factory = new DbConnectionFactory(AppStorage.Instance.DbPath);
        Config = new ConfigRepository(factory);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        GoLogger.Flush();
        base.OnExit(e);
    }
}
