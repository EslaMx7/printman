using Printman.Services;

namespace Printman.Desktop.Services;

/// <summary>
/// Tracks the one-time "Printman is running in the tray." notice. A hidden start arms it. The first
/// time the window opens afterwards, <see cref="TryConsume"/> returns true once and saves
/// <c>general.trayNoticeShown</c> so no later start shows it again.
/// </summary>
public sealed class TrayNoticeTracker(SettingsService settings)
{
    private bool _pending;

    public bool IsPending => _pending;

    public void MarkHiddenStart()
    {
        _pending = !settings.Current.General.TrayNoticeShown;
    }

    public bool TryConsume()
    {
        if (!_pending)
        {
            return false;
        }

        _pending = false;
        settings.Update(s => s.General.TrayNoticeShown = true);
        return true;
    }
}
