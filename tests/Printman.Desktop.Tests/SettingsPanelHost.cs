using Avalonia.Controls;
using Printman.Desktop.Services;
using Printman.Desktop.Views;
using Printman.Services;

namespace Printman.Desktop.Tests;

/// <summary>
/// Test window that hosts one <see cref="SettingsPanel"/>. Closing it commits pending text the way
/// <c>MainWindow</c> does when it hides or leaves the Settings section.
/// </summary>
internal sealed class SettingsPanelHost : Window
{
    public SettingsPanelHost(DesktopServerManager serverManager, SettingsService settingsService)
    {
        Panel = new SettingsPanel(serverManager, settingsService);
        Content = Panel;
        Width = 700;
        Height = 700;
    }

    public SettingsPanel Panel { get; }

    /// <summary>Finds a named control in the hosted panel.</summary>
    public new T? FindControl<T>(string name) where T : Control => Panel.FindControl<T>(name);

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        Panel.CommitPendingText();
        base.OnClosing(e);
    }
}
