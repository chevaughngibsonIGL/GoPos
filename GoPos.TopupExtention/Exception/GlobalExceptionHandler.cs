using System.Windows;
using GoCastleDriver;
using GoPos.TopupAddon.POS;

namespace GoPos.TopupAddon.Exception;

public static class DeviceNotFoundExceptionGlobalExceptionHandler
{
    public static void Handle(DeviceNotFoundException ex)
    {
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