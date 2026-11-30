using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Printman.Core.Models;
using Printman.Desktop.Resources;
using Printman.Desktop.Services;
using Printman.Desktop.Views;
using Printman.Services;
using Printman.Services.Cups;

namespace Printman.Desktop.Tests;

[TestClass]
public sealed class StartMinimizedTests
{
    private static HeadlessUnitTestSession Session =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(StartMinimizedTests).Assembly);

    private string? _previousConfigDir;
    private string _configDir = "";

    [TestInitialize]
    public void UseTempConfigDir()
    {
        _previousConfigDir = SettingsStore.OverrideConfigDirectory;
        _configDir = Path.Combine(Path.GetTempPath(), "printman-start-minimized-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_configDir);
        SettingsStore.OverrideConfigDirectory = _configDir;
    }

    [TestCleanup]
    public void RestoreConfigDir()
    {
        SettingsStore.OverrideConfigDirectory = _previousConfigDir;
        try
        {
            Directory.Delete(_configDir, recursive: true);
        }
        catch
        {
            // Best-effort cleanup of the temp folder.
        }
    }

    private sealed class FakeTrayHost(bool available) : ITrayHostDetector
    {
        public int Calls { get; private set; }

        public bool IsAvailable()
        {
            Calls++;
            return available;
        }
    }

    private sealed class FakeTools(Func<ExternalToolResult>? reply = null, string? path = "/usr/bin/dbus-send") : IExternalTools
    {
        public List<string> Arguments { get; } = [];
        public TimeSpan? Timeout { get; private set; }

        public string? Find(string name) => name == "dbus-send" ? path : null;

        public Task<ExternalToolResult> RunAsync(
            string executable,
            IEnumerable<string> arguments,
            string? stdoutFile = null,
            TimeSpan? timeout = null,
            CancellationToken ct = default)
        {
            Arguments.AddRange(arguments);
            Timeout = timeout;
            return Task.FromResult((reply ?? (() => new ExternalToolResult(0, "boolean true", "")))());
        }
    }

    // ---- Options ----

    [TestMethod]
    public void StartupOptions_ParsesMinimizedFlag_AndIgnoresUnknownArgs()
    {
        Assert.IsFalse(StartupOptions.Parse(null).Minimized);
        Assert.IsFalse(StartupOptions.Parse([]).Minimized);
        Assert.IsFalse(StartupOptions.Parse(["--other", "x"]).Minimized);
        Assert.IsTrue(StartupOptions.Parse(["--minimized"]).Minimized);
        Assert.IsTrue(StartupOptions.Parse(["--other", "--MINIMIZED"]).Minimized);
    }

    // ---- Decision ----

    [TestMethod]
    public void ShouldStartHidden_FollowsFlagThenSetting_AndSkipsTheTrayCheckWhenNotNeeded()
    {
        var off = new Settings();
        var on = new Settings { General = new GeneralSettings { StartMinimized = true } };
        var none = new StartupOptions(false);
        var flag = new StartupOptions(true);

        var host = new FakeTrayHost(true);
        Assert.IsFalse(StartupVisibility.ShouldStartHidden(none, off, host, isLinux: true), "Setting off shows the window.");
        Assert.AreEqual(0, host.Calls, "No hidden start requested, so no D-Bus check runs.");
        Assert.IsTrue(StartupVisibility.ShouldStartHidden(none, on, host, isLinux: false), "Setting on hides.");
        Assert.IsTrue(StartupVisibility.ShouldStartHidden(flag, off, host, isLinux: false), "--minimized hides.");
        Assert.AreEqual(0, host.Calls, "Windows and macOS never ask the tray host.");
        Assert.IsTrue(StartupVisibility.ShouldStartHidden(flag, on, host, isLinux: true));
        Assert.AreEqual(1, host.Calls);
    }

    [TestMethod]
    public void ShouldStartHidden_OnLinuxWithoutTrayHost_ShowsTheWindow()
    {
        var on = new Settings { General = new GeneralSettings { StartMinimized = true } };
        Assert.IsFalse(StartupVisibility.ShouldStartHidden(new StartupOptions(false), on, new FakeTrayHost(false), isLinux: true));
        Assert.IsFalse(StartupVisibility.ShouldStartHidden(new StartupOptions(true), new Settings(), new FakeTrayHost(false), isLinux: true));
    }

    // ---- Linux tray host check ----

    [TestMethod]
    public void DBusTrayHostDetector_AsksTheSessionBusForTheWatcher()
    {
        var tools = new FakeTools();
        Assert.IsTrue(new DBusTrayHostDetector(tools).IsAvailable());

        CollectionAssert.Contains(tools.Arguments, "--session");
        CollectionAssert.Contains(tools.Arguments, "org.freedesktop.DBus.NameHasOwner");
        CollectionAssert.Contains(tools.Arguments, "string:org.kde.StatusNotifierWatcher");
        Assert.AreEqual(TimeSpan.FromSeconds(2), tools.Timeout, "The check uses a short timeout.");
    }

    [TestMethod]
    public void DBusTrayHostDetector_FailureModesMeanNoTrayHost()
    {
        Assert.IsFalse(new DBusTrayHostDetector(new FakeTools(path: null)).IsAvailable(), "No dbus-send on PATH.");
        Assert.IsFalse(new DBusTrayHostDetector(new FakeTools(() => new ExternalToolResult(0, "   boolean false", ""))).IsAvailable());
        Assert.IsFalse(new DBusTrayHostDetector(new FakeTools(() => new ExternalToolResult(1, "boolean true", "no bus"))).IsAvailable());
        Assert.IsFalse(new DBusTrayHostDetector(new FakeTools(() => throw new OperationCanceledException())).IsAvailable(), "A timeout.");
        Assert.IsFalse(new DBusTrayHostDetector(new FakeTools(() => throw new InvalidOperationException("boom"))).IsAvailable());
    }

    [TestMethod]
    public void TrayHostDetector_ForCurrentOs_UsesDBusOnlyOnLinux()
    {
        var detector = DBusTrayHostDetector.CreateForCurrentOs();
        if (OperatingSystem.IsLinux())
        {
            Assert.IsInstanceOfType<DBusTrayHostDetector>(detector);
        }
        else
        {
            Assert.IsInstanceOfType<AssumedTrayHostDetector>(detector);
            Assert.IsTrue(detector.IsAvailable());
        }
    }

    // ---- Notice tracker ----

    [TestMethod]
    public void TrayNoticeTracker_ConsumesOnce_AndPersistsTheFlag()
    {
        var settings = new SettingsService(new Settings());
        var tracker = new TrayNoticeTracker(settings);

        Assert.IsFalse(tracker.TryConsume(), "Nothing is armed before a hidden start.");
        tracker.MarkHiddenStart();
        Assert.IsTrue(tracker.IsPending);
        Assert.IsTrue(tracker.TryConsume());
        Assert.IsTrue(settings.Current.General.TrayNoticeShown);
        Assert.IsTrue(SettingsStore.Load().General.TrayNoticeShown, "The flag is saved to settings.json.");

        Assert.IsFalse(tracker.TryConsume(), "The notice shows once.");
        tracker.MarkHiddenStart();
        Assert.IsFalse(tracker.IsPending, "A later hidden start does not arm it again.");
    }

    // ---- Window behaviour ----

    private static MainWindow NewMainWindow(SettingsService settings) =>
        new(new DesktopServerManager(), new WebUiPresenter(), settings);

    [TestMethod]
    public async Task Apply_SettingOff_ShowsTheWindow()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings());
            var window = NewMainWindow(settings);
            try
            {
                var hidden = StartupVisibility.Apply(window, new StartupOptions(false), settings, new FakeTrayHost(true), isLinux: false);
                Assert.IsFalse(hidden);
                Assert.IsTrue(window.IsVisible);
                Assert.IsFalse(window.IsTrayNoticePending);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task Apply_SettingOn_HidesTheWindow_AndArmsTheNotice()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings { General = new GeneralSettings { StartMinimized = true } });
            var window = NewMainWindow(settings);
            try
            {
                var hidden = StartupVisibility.Apply(window, new StartupOptions(false), settings, new FakeTrayHost(true), isLinux: false);
                Assert.IsTrue(hidden);
                Assert.IsFalse(window.IsVisible);
                Assert.IsTrue(window.IsTrayNoticePending);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task Apply_MinimizedFlag_HidesWithoutSavingTheSetting()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings());
            var changes = 0;
            settings.Changed += _ => changes++;
            var window = NewMainWindow(settings);
            try
            {
                var hidden = StartupVisibility.Apply(window, StartupOptions.Parse(["--minimized"]), settings, new FakeTrayHost(true), isLinux: false);
                Assert.IsTrue(hidden);
                Assert.IsFalse(window.IsVisible);
                Assert.IsFalse(settings.Current.General.StartMinimized, "--minimized never changes the saved setting.");
                Assert.AreEqual(0, changes);
                Assert.IsFalse(File.Exists(SettingsStore.GetSettingsPath()), "Nothing is written to settings.json.");
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task Apply_LinuxWithoutTrayHost_ShowsTheWindow_AndArmsNoNotice()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings { General = new GeneralSettings { StartMinimized = true } });
            var window = NewMainWindow(settings);
            try
            {
                var hidden = StartupVisibility.Apply(window, new StartupOptions(false), settings, new FakeTrayHost(false), isLinux: true);
                Assert.IsFalse(hidden);
                Assert.IsTrue(window.IsVisible);
                Assert.IsFalse(window.IsTrayNoticePending);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    private static List<NotificationCard> NoticeCards(Window window) =>
        window.GetVisualDescendants().OfType<NotificationCard>().ToList();

    [TestMethod]
    public async Task TrayNotice_ShowsOnTheFirstOpenAfterAHiddenStart_ThenNeverAgain()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings { General = new GeneralSettings { StartMinimized = true } });
            var window = NewMainWindow(settings);
            try
            {
                StartupVisibility.Apply(window, new StartupOptions(false), settings, new FakeTrayHost(true), isLinux: false);
                Assert.IsFalse(settings.Current.General.TrayNoticeShown, "Nothing is saved while the window stays hidden.");

                window.ShowFromTray();
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(window.IsVisible);
                var cards = NoticeCards(window);
                Assert.AreEqual(1, cards.Count, "The first open shows the notice.");
                Assert.AreEqual(Strings.Tray_NoticeMessage, cards[0].Content is Notification n ? n.Message : null);
                Assert.AreEqual("Printman is running in the tray.", Strings.Tray_NoticeMessage);
                Assert.IsTrue(settings.Current.General.TrayNoticeShown);
                Assert.IsTrue(SettingsStore.Load().General.TrayNoticeShown, "The flag persists to disk.");

                window.Hide();
                window.ShowFromTray();
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(1, NoticeCards(window).Count, "A second open does not add a second notice.");
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task TrayNotice_DoesNotShowWhenTheFlagIsAlreadySet()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings
            {
                General = new GeneralSettings { StartMinimized = true, TrayNoticeShown = true }
            });
            var window = NewMainWindow(settings);
            try
            {
                StartupVisibility.Apply(window, new StartupOptions(false), settings, new FakeTrayHost(true), isLinux: false);
                Assert.IsFalse(window.IsTrayNoticePending);
                window.ShowFromTray();
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(0, NoticeCards(window).Count);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task ShowFromTray_WhenAlreadyVisible_JustActivates()
    {
        await Session.Dispatch(() =>
        {
            var settings = new SettingsService(new Settings());
            var window = NewMainWindow(settings);
            window.Show();
            try
            {
                window.WindowState = WindowState.Minimized;
                window.ShowFromTray();
                Assert.IsTrue(window.IsVisible);
                Assert.AreEqual(WindowState.Normal, window.WindowState, "A minimized window is restored.");
                Assert.AreEqual(0, NoticeCards(window).Count);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
            }
        }, CancellationToken.None);
    }

    // ---- Settings window ----

    private static void RunSettingsWindow(Settings initial, Action<SettingsWindow, SettingsService> body)
    {
        var serverManager = new DesktopServerManager();
        var settings = new SettingsService(initial);
        var window = new SettingsWindow(serverManager, settings);
        window.Show();
        try
        {
            body(window, settings);
        }
        finally
        {
            window.Close();
            serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    [TestMethod]
    public async Task SettingsWindow_StartMinimizedCheckbox_LoadsSavesAndReloadsOnExternalChange()
    {
        await Session.Dispatch(() =>
        {
            RunSettingsWindow(new Settings { General = new GeneralSettings { StartMinimized = true } }, (window, settings) =>
            {
                var box = window.FindControl<CheckBox>("StartMinimizedCheckBox")!;
                Assert.IsTrue(box.IsChecked == true, "The checkbox loads the saved value.");
                Assert.AreEqual("settings.general.start-minimized", Avalonia.Automation.AutomationProperties.GetAutomationId(box));
                Assert.AreEqual("Start minimized to the tray", box.Content);

                box.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(settings.Current.General.StartMinimized, "A click saves at once.");
                Assert.IsTrue(SettingsStore.Load().General is { StartMinimized: false });

                settings.Update(s => s.General.StartMinimized = true);
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(box.IsChecked == true, "An external change refreshes the control.");
            });
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_StartMinimizedChange_DoesNotShowTheRestartBar()
    {
        await Session.Dispatch(() =>
        {
            RunSettingsWindow(new Settings(), (window, _) =>
            {
                window.FindControl<CheckBox>("StartMinimizedCheckBox")!.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(window.FindControl<Border>("RestartBar")!.IsVisible);
            });
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ClosingCommitsAValidPendingPortAndPin()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new SettingsService(new Settings { WebUi = new WebUiSettings { Port = 5000, RequirePin = true, Pin = "246810" } });
            var window = new SettingsWindow(serverManager, settings);
            window.Show();
            try
            {
                window.FindControl<TabControl>("SettingsTabs")!.SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                window.FindControl<TextBox>("WebPortTextBox")!.Text = "5051";
                window.FindControl<TextBox>("CustomPinTextBox")!.Text = "13579";
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(5000, settings.Current.WebUi.Port, "A keystroke does not save.");

                window.Close();
                Dispatcher.UIThread.RunJobs();

                Assert.AreEqual(5051, settings.Current.WebUi.Port, "Closing commits the pending port.");
                Assert.AreEqual("13579", settings.Current.WebUi.Pin, "Closing commits the pending PIN.");
            }
            finally
            {
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ClosingDropsInvalidPendingValues_AndSkipsUnchangedOnes()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new SettingsService(new Settings { WebUi = new WebUiSettings { Port = 5000, RequirePin = true, Pin = "246810" } });
            var changes = 0;
            settings.Changed += _ => changes++;
            var window = new SettingsWindow(serverManager, settings);
            window.Show();
            try
            {
                window.FindControl<TabControl>("SettingsTabs")!.SelectedIndex = 3;
                Dispatcher.UIThread.RunJobs();
                window.FindControl<TextBox>("WebPortTextBox")!.Text = "70000";
                window.FindControl<TextBox>("CustomPinTextBox")!.Text = "12";
                Dispatcher.UIThread.RunJobs();

                window.Close();
                Dispatcher.UIThread.RunJobs();

                Assert.AreEqual(5000, settings.Current.WebUi.Port, "An out-of-range port is not saved.");
                Assert.AreEqual("246810", settings.Current.WebUi.Pin, "A short PIN is not saved.");

                // Untouched controls cause no write at all.
                var window2 = new SettingsWindow(serverManager, settings);
                window2.Show();
                var before = changes;
                window2.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(before, changes, "Closing with no edits does not save.");
            }
            finally
            {
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }
}
