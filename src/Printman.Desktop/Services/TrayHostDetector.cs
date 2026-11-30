using System.Text.RegularExpressions;
using Printman.Services.Cups;

namespace Printman.Desktop.Services;

/// <summary>Tells whether the desktop has a tray host, so a hidden window stays reachable.</summary>
public interface ITrayHostDetector
{
    bool IsAvailable();
}

/// <summary>Windows and macOS always have a tray area or a Dock, so the answer is always yes.</summary>
public sealed class AssumedTrayHostDetector : ITrayHostDetector
{
    public bool IsAvailable() => true;
}

/// <summary>
/// Linux check. A tray icon needs a StatusNotifier host on the session bus. When no process owns
/// <c>org.kde.StatusNotifierWatcher</c>, the tray icon never shows and a hidden window would
/// be lost. Any failure or timeout counts as "no tray host", so the window stays visible.
/// </summary>
public sealed class DBusTrayHostDetector(IExternalTools tools, TimeSpan? timeout = null) : ITrayHostDetector
{
    public const string WatcherName = "org.kde.StatusNotifierWatcher";

    private static readonly Regex TrueReply = new(@"boolean\s+true", RegexOptions.Compiled);

    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(2);

    public static string[] BuildArguments() =>
    [
        "--session",
        "--print-reply",
        "--dest=org.freedesktop.DBus",
        "/org/freedesktop/DBus",
        "org.freedesktop.DBus.NameHasOwner",
        $"string:{WatcherName}"
    ];

    /// <summary>True when a <c>dbus-send</c> NameHasOwner reply says the name has an owner.</summary>
    public static bool ParseReply(ExternalToolResult result) =>
        result.ExitCode == 0 &&
        TrueReply.IsMatch(result.StandardOutput);

    public bool IsAvailable()
    {
        try
        {
            var dbusSend = tools.Find("dbus-send");
            if (dbusSend is null)
            {
                return false;
            }

            // Run on the thread pool: the UI thread has a synchronization context, and blocking on
            // an async call from it can deadlock.
            var result = Task.Run(() => tools.RunAsync(dbusSend, BuildArguments(), timeout: _timeout))
                .GetAwaiter().GetResult();
            return ParseReply(result);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>The detector for the running OS.</summary>
    public static ITrayHostDetector CreateForCurrentOs() =>
        OperatingSystem.IsLinux() ? new DBusTrayHostDetector(new ExternalTool()) : new AssumedTrayHostDetector();
}
