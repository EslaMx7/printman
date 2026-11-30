using Avalonia.Controls;
using Printman.Core.Models;
using Printman.Services;

namespace Printman.Desktop.Services;

/// <summary>
/// Decides whether the main window starts hidden. Preferences resolve as CLI flag, then saved
/// setting, then default. Linux also needs a tray host, otherwise the window would be unreachable.
/// </summary>
public static class StartupVisibility
{
    public static bool ShouldStartHidden(
        StartupOptions options,
        Settings settings,
        ITrayHostDetector trayHost,
        bool isLinux)
    {
        var requested = options.Minimized || settings.General.StartMinimized;
        if (!requested)
        {
            return false;
        }

        // Only Linux needs the check. The tray area on Windows and the Dock on macOS always exist.
        return !isLinux || trayHost.IsAvailable();
    }

    /// <summary>
    /// Shows the window unless the start is hidden. Returns true when the window stays hidden.
    /// A hidden start arms the one-time tray notice on <paramref name="window"/>.
    /// </summary>
    public static bool Apply(
        Views.MainWindow window,
        StartupOptions options,
        SettingsService settings,
        ITrayHostDetector trayHost,
        bool? isLinux = null)
    {
        var hidden = ShouldStartHidden(options, settings.Current, trayHost, isLinux ?? OperatingSystem.IsLinux());
        if (hidden)
        {
            window.MarkStartedHidden();
        }
        else
        {
            window.Show();
        }
        return hidden;
    }
}
