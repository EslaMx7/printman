using Avalonia;
using Printman.Desktop.Services;

namespace Printman.Desktop;

public static class Program
{
    private static Mutex? _singleInstanceMutex;

    /// <summary>
    /// The first instance listens here. A second launch signals it to show the main window, then
    /// exits. Without this, a hidden first instance could leave the user with no way back (the
    /// Windows 11 tray overflow hides new icons, and some Linux desktops have no tray).
    /// A second launch always shows the window, with or without <c>--minimized</c>.
    /// </summary>
    internal static ISecondInstanceChannel? SecondInstance { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        bool createdNew = true;
        try
        {
            var mutexName = OperatingSystem.IsWindows()
                ? @"Local\Printman.Desktop.SingleInstance"
                : "Printman.Desktop.SingleInstance";
            _singleInstanceMutex = new Mutex(
                initiallyOwned: false,
                name: mutexName,
                out createdNew);
        }
        catch
        {
            createdNew = true;
        }

        if (!createdNew)
        {
            using var channel = SecondInstanceChannel.CreateForCurrentOs();
            channel.TrySignalFirstInstance();
            return;
        }

        SecondInstance = SecondInstanceChannel.CreateForCurrentOs();
        SecondInstance.TryOpenAsFirstInstance();

        try
        {
            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            SecondInstance?.Dispose();
            try
            {
                _singleInstanceMutex?.Dispose();
            }
            catch
            {
                // Ignore mutex disposal errors on exit
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
