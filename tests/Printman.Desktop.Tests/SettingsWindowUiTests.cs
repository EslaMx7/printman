using System.Net;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Printman.Core.Models;
using Printman.Desktop.Services;
using Printman.Desktop.Views;
using Printman.Services;

namespace Printman.Desktop.Tests;

[TestClass]
public sealed class SettingsWindowUiTests
{
    private static HeadlessUnitTestSession Session =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(SettingsWindowUiTests).Assembly);

    private static int GetFreeTcpPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            Dispatcher.UIThread.RunJobs();
            if (condition())
            {
                return;
            }
            if (DateTime.UtcNow >= deadline)
            {
                Assert.Fail($"Condition was not met within {timeout.TotalSeconds:0.#}s.");
            }
            Thread.Sleep(15);
        }
    }

    private static void SelectTab(SettingsWindow window, int index)
    {
        var tabs = window.FindControl<TabControl>("SettingsTabs")!;
        tabs.SelectedIndex = index;
        Dispatcher.UIThread.RunJobs();
    }

    [TestMethod]
    public async Task SettingsWindow_HasFourTabs()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var window = new SettingsWindow(serverManager, new SettingsService(new Settings()));
            window.Show();
            try
            {
                var tabs = window.FindControl<TabControl>("SettingsTabs")!;
                Assert.AreEqual(4, tabs.Items.Count, "The Settings window has General, Printing, Sharing, and Web UI tabs.");
                Assert.AreEqual("General", ((TabItem)tabs.Items[0]!).Header);
                Assert.AreEqual("Printing", ((TabItem)tabs.Items[1]!).Header);
                Assert.AreEqual("Sharing", ((TabItem)tabs.Items[2]!).Header);
                Assert.AreEqual("Web UI", ((TabItem)tabs.Items[3]!).Header);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ControlsLoadValuesFromSettings()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = true, ShareAllPrinters = true },
                WebUi = new WebUiSettings { Enabled = true, Port = 5050, RequirePin = true, Pin = "246810" },
                General = new GeneralSettings { AutoStartServer = true }
            };
            var window = new SettingsWindow(serverManager, new SettingsService(settings));
            window.Show();
            try
            {
                // General tab is selected by default.
                Assert.IsTrue(window.FindControl<CheckBox>("AutoStartCheckBox")!.IsChecked == true);

                SelectTab(window, 2); // Sharing
                Assert.IsTrue(window.FindControl<CheckBox>("EnableSharingCheckBox")!.IsChecked == true);
                Assert.IsTrue(window.FindControl<CheckBox>("ShareAllCheckBox")!.IsChecked == true);

                SelectTab(window, 3); // Web UI
                Assert.IsTrue(window.FindControl<CheckBox>("EnableWebUiCheckBox")!.IsChecked == true);
                Assert.AreEqual("5050", window.FindControl<TextBox>("WebPortTextBox")!.Text);
                Assert.IsTrue(window.FindControl<CheckBox>("RequirePinCheckBox")!.IsChecked == true);
                Assert.AreEqual("246810", window.FindControl<TextBox>("CustomPinTextBox")!.Text);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_CheckboxChangePersistsThroughUpdate()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();
            try
            {
                SelectTab(window, 3); // Web UI
                var requirePin = window.FindControl<CheckBox>("RequirePinCheckBox")!;
                Assert.IsTrue(requirePin.IsChecked == true, "Require PIN defaults to on.");

                requirePin.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(settingsService.Current.WebUi.RequirePin, "A checkbox change saves through Update.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ExternalChangeRefreshesControls()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();
            try
            {
                SelectTab(window, 3); // Web UI
                var portBox = window.FindControl<TextBox>("WebPortTextBox")!;
                Assert.AreEqual("5000", portBox.Text);

                settingsService.Update(s => s.WebUi.Port = 5050);
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual("5050", portBox.Text, "An external change reloads the controls from settings.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    /// <summary>Runs a test body with settings saves redirected to a throwaway folder.</summary>
    private static async Task WithTempConfigAsync(Func<Task> body)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"printman-settings-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        SettingsStore.OverrideConfigDirectory = dir;
        try
        {
            await body();
        }
        finally
        {
            SettingsStore.OverrideConfigDirectory = null;
            try { Directory.Delete(dir, recursive: true); } catch { }
        }
    }

    [TestMethod]
    public async Task PrintingTab_ForceMonochrome_LoadsSavesAndReloadsOnExternalChange()
    {
        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();
            try
            {
                SelectTab(window, 1); // Printing
                var checkBox = window.FindControl<CheckBox>("ForceMonochromeCheckBox")!;
                Assert.AreEqual("Force black and white", checkBox.Content);
                Assert.AreEqual("settings.printing.force-monochrome",
                    Avalonia.Automation.AutomationProperties.GetAutomationId(checkBox));
                StringAssert.Contains(
                    Avalonia.Automation.AutomationProperties.GetName(checkBox),
                    "Force black and white",
                    "The accessible name must contain the visible label (WCAG 2.5.3).");
                Assert.IsFalse(checkBox.IsChecked == true, "Force black and white defaults to off.");

                // Instant save.
                checkBox.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(settingsService.Current.Printing.ForceMonochrome);

                // External change reloads the control.
                settingsService.Update(s => s.Printing.ForceMonochrome = false);
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(checkBox.IsChecked == true, "An external change reloads the checkbox.");
                settingsService.Update(s => s.Printing.ForceMonochrome = true);
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(checkBox.IsChecked == true);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None));
    }

    [TestMethod]
    public async Task PrintingTab_ForceMonochrome_LoadsSavedOnValue()
    {
        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings { Printing = new PrintingSettings { ForceMonochrome = true } };
            var window = new SettingsWindow(serverManager, new SettingsService(settings));
            window.Show();
            try
            {
                SelectTab(window, 1); // Printing
                Assert.IsTrue(window.FindControl<CheckBox>("ForceMonochromeCheckBox")!.IsChecked == true);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None));
    }

    [TestMethod]
    public async Task PrintingTab_ForceMonochrome_ShowsRestartBarWhileSharingRuns()
    {
        int port = GetFreeTcpPort();

        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = true, ShareAllPrinters = true },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();
            try
            {
                var restartBar = window.FindControl<Border>("RestartBar")!;
                SelectTab(window, 1); // Printing

                // While stopped, the change saves and shows no bar.
                var checkBox = window.FindControl<CheckBox>("ForceMonochromeCheckBox")!;
                checkBox.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(restartBar.IsVisible);

                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                // Bonjour TXT records are built at server start, so a policy change needs a restart to show there.
                checkBox.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(restartBar.IsVisible, "The policy toggle shows the restart bar while sharing runs.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None));
    }

    [TestMethod]
    public async Task PrintingTab_ForceMonochrome_ShowsNoRestartBarWhenSharingIsOff()
    {
        int port = GetFreeTcpPort();

        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = false },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();
            try
            {
                var restartBar = window.FindControl<Border>("RestartBar")!;
                SelectTab(window, 1); // Printing

                // While stopped, the change saves and shows no bar.
                var checkBox = window.FindControl<CheckBox>("ForceMonochromeCheckBox")!;
                checkBox.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(restartBar.IsVisible);

                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                // Without sharing there is no DNS-SD record, so the policy needs no restart.
                checkBox.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(restartBar.IsVisible, "A web-UI-only server reads the policy per job, so it needs no restart.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None));
    }

    [TestMethod]
    public async Task SettingsWindow_RestartBar_ShowsForServerAffectingChanges_AndHidesAfterApply()
    {
        int port = GetFreeTcpPort();

        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = false },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false },
                General = new GeneralSettings { AutoStartServer = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartBar = window.FindControl<Border>("RestartBar")!;
                Assert.IsFalse(restartBar.IsVisible, "The restart bar starts hidden.");

                // A server-affecting change shows the bar while running.
                SelectTab(window, 3); // Web UI
                window.FindControl<CheckBox>("RequirePinCheckBox")!.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(restartBar.IsVisible, "A server-affecting change shows the restart bar while running.");

                // Apply hides the bar and restarts the server.
                var applyBtn = window.FindControl<Button>("ApplyRestartButton")!;
                applyBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitUntil(() => !restartBar.IsVisible, TimeSpan.FromSeconds(10));

                // A non-server-affecting change must not show the bar.
                SelectTab(window, 0); // General
                window.FindControl<CheckBox>("AutoStartCheckBox")!.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(restartBar.IsVisible, "Auto-start is not a server-affecting change.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_RestartBar_HidesAfterStopAndStart()
    {
        int port = GetFreeTcpPort();

        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = false },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false },
                General = new GeneralSettings { AutoStartServer = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartBar = window.FindControl<Border>("RestartBar")!;
                SelectTab(window, 3);
                window.FindControl<CheckBox>("RequirePinCheckBox")!.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(restartBar.IsVisible, "A server-affecting change shows the bar while running.");

                var stopTask = serverManager.StopAsync();
                WaitUntil(() => serverManager.State == DesktopServerState.Stopped && !restartBar.IsVisible, TimeSpan.FromSeconds(10));
                stopTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running && !restartBar.IsVisible, TimeSpan.FromSeconds(10));
                restartTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                Assert.IsFalse(restartBar.IsVisible, "The bar must stay hidden after stop then start.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ExternalUpdateWhileRunning_HidesRestartBar()
    {
        int port = GetFreeTcpPort();

        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = false },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false },
                General = new GeneralSettings { AutoStartServer = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartBar = window.FindControl<Border>("RestartBar")!;
                SelectTab(window, 3);
                var requirePin = window.FindControl<CheckBox>("RequirePinCheckBox")!;
                requirePin.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(restartBar.IsVisible);

                // A tray-like external change has no source and clears the pending bar.
                settingsService.Update(s => s.WebUi.RequirePin = false);
                WaitUntil(() => !restartBar.IsVisible, TimeSpan.FromSeconds(5));
                Assert.IsFalse(requirePin.IsChecked == true, "The external change reloads the control.");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_PortSavesOnlyOnCommit_AndRejectsInvalid()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                SelectTab(window, 3);
                var portBox = window.FindControl<TextBox>("WebPortTextBox")!;
                var portError = window.FindControl<TextBlock>("PortValidationText")!;
                Assert.AreEqual("5000", portBox.Text);
                Assert.IsFalse(portError.IsVisible);

                // A half-typed value must not save on a keystroke.
                portBox.Text = "50";
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(5000, settingsService.Current.WebUi.Port, "A keystroke must not save the port.");
                Assert.IsFalse(portError.IsVisible, "50 is in range so no inline error shows.");

                // An out-of-range value shows an inline error and does not save on commit.
                portBox.Text = "70000";
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(portError.IsVisible, "An out-of-range port shows an inline error.");
                portBox.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(5000, settingsService.Current.WebUi.Port, "An invalid port must not save.");
                Assert.IsTrue(portError.IsVisible, "An invalid port keeps the inline error visible.");

                // A valid value saves only on commit.
                portBox.Text = "5050";
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(5000, settingsService.Current.WebUi.Port, "A keystroke must not save the port.");
                Assert.IsFalse(portError.IsVisible);
                portBox.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual(5050, settingsService.Current.WebUi.Port, "A valid port saves on commit.");
                Assert.IsFalse(portError.IsVisible);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_ShortPin_ShowsNoticeAndDoesNotSave()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                WebUi = new WebUiSettings { Enabled = true, RequirePin = true, Pin = "246810" }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                SelectTab(window, 3);
                var pinBox = window.FindControl<TextBox>("CustomPinTextBox")!;
                var notice = window.FindControl<TextBlock>("ValidationNoticeText")!;
                Assert.AreEqual("246810", pinBox.Text);
                Assert.IsFalse(notice.IsVisible);

                // A short PIN shows the notice at once and does not save on commit.
                pinBox.Text = "12";
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(notice.IsVisible, "A short PIN shows the notice at once.");
                pinBox.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual("246810", settingsService.Current.WebUi.Pin, "A short PIN must not save.");
                Assert.IsTrue(notice.IsVisible);

                // A valid PIN saves only on commit.
                pinBox.Text = "987654";
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(notice.IsVisible);
                pinBox.RaiseEvent(new RoutedEventArgs(InputElement.LostFocusEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreEqual("987654", settingsService.Current.WebUi.Pin, "A valid PIN saves on commit.");
                Assert.IsFalse(notice.IsVisible);
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_PrinterCheckboxChange_SavesSelection()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var printers = new List<PrinterInfo>
            {
                new() { Name = "Brother HL-L2320D", IsDefault = true },
                new() { Name = "HP LaserJet Pro" }
            };
            typeof(DesktopServerManager)
                .GetProperty(nameof(DesktopServerManager.InstalledPrinters))!
                .GetSetMethod(nonPublic: true)!
                .Invoke(serverManager, [printers]);

            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = true, SelectedPrinters = ["Brother HL-L2320D"] }
            };
            var settingsService = new SettingsService(settings);
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            try
            {
                SelectTab(window, 2); // Sharing
                var checkBoxes = window.FindControl<StackPanel>("PrintersListPanel")!
                    .Children.OfType<CheckBox>().ToList();
                Assert.AreEqual(2, checkBoxes.Count);

                var hp = checkBoxes.Single(cb => (string)cb.Tag! == "HP LaserJet Pro");
                Assert.IsFalse(hp.IsChecked == true, "The second printer starts unselected.");

                hp.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                CollectionAssert.Contains(settingsService.Current.Sharing.SelectedPrinters, "HP LaserJet Pro");
            }
            finally
            {
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task SettingsWindow_PostedReloadAfterClose_DoesNotTouchControls()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new SettingsWindow(serverManager, settingsService);
            window.Show();

            var portBox = window.FindControl<TextBox>("WebPortTextBox")!;
            Assert.AreEqual("5000", portBox.Text);

            // An update while open queues a control reload, then the window closes first.
            settingsService.Update(s => s.WebUi.Port = 5050);
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Dispatcher.UIThread.RunJobs();

            Assert.AreEqual("5000", portBox.Text, "A queued reload must not touch a closed window's controls.");
            serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }, CancellationToken.None);
    }

    [TestMethod]
    public async Task MainWindow_OpenSettingsButton_OpensSingleInstance()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
                var openBtn = window.FindControl<Button>("OpenSettingsButton")!;

                static SettingsWindow VisibleSettings(MainWindow owner) =>
                    owner.OwnedWindows.OfType<SettingsWindow>().Single(w => w.IsVisible);

                openBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                var first = VisibleSettings(window);
                Assert.IsNotNull(first, "Open Settings opens the Settings window.");

                openBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreSame(first, VisibleSettings(window), "Reopening activates the existing Settings window.");

                first.Close();
                Dispatcher.UIThread.RunJobs();
                Assert.IsFalse(first.IsVisible, "Closing the Settings window hides it.");

                openBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreNotSame(first, VisibleSettings(window), "Opening after close creates a new Settings window.");
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None);
    }
}
