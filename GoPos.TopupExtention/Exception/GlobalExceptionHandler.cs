using System.Windows;
using GoCastleDriver;
using GoPos.TopupAddon.POS;
using Serilog;

namespace GoPos.TopupAddon.Exception;

public static class DeviceNotFoundExceptionGlobalExceptionHandler
{
    public static void Handle(DeviceNotFoundException ex)
    {
        Log.Fatal(ex, "PIN pad device not found");
        MessageBox.Show(
            "POS device not found.\n\n" +
            "Please check:\n" +
            "• USB cable is connected\n" +
            "• Device power is on\n" +
            "Then try again.",
            "Device Not Found",
            MessageBoxButton.OK,
            MessageBoxImage.Error
        );

        Application.Current.Shutdown();
    }
}

public static class GlobalExceptionHandler
{
    public static void Handle(System.Exception ex)
    {
        Log.Fatal(ex, "Unhandled application exception: {Type} — {Message}",
            ex.GetType().Name, ex.Message);
        MessageBox.Show(
            "General Application Failure.\n\n" +
            "Please try again\n",
            "Application Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error
        );

        Application.Current.Shutdown();
    }
}
