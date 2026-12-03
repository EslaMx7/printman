using System.Net;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Printman.Core.Models;
using Printman.Desktop.Services;
using Printman.Desktop.Views;
using Printman.Services;

namespace Printman.Desktop.Tests;

[TestClass]
public sealed class MainWindowSettingsUiTests
{
    private static HeadlessUnitTestSession Session =>
        HeadlessUnitTestSession.GetOrStartForAssembly(typeof(MainWindowSettingsUiTests).Assembly);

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

    [TestMethod]
    public async Task Settings_ControlsLoadValuesFromSettings()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = true },
                WebUi = new WebUiSettings { Enabled = true, Port = 5050, RequirePin = true, Pin = "246810" },
                General = new GeneralSettings { AutoStartServer = true }
            };
            var window = new MainWindow(serverManager, new WebUiPresenter(), new SettingsService(settings));
            window.Show();
            try
            {
                Assert.IsTrue(window.FindControl<CheckBox>("AutoStartCheckBox")!.IsChecked == true);

                Assert.IsTrue(window.FindControl<ToggleSwitch>("EnableSharingCheckBox")!.IsChecked == true);

                Assert.IsTrue(window.FindControl<ToggleSwitch>("EnableWebUiCheckBox")!.IsChecked == true);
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
    public async Task Settings_CheckboxChangePersistsThroughUpdate()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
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
    public async Task Settings_ExternalChangeRefreshesControls()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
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
    public async Task General_ForceMonochrome_LoadsSavesAndReloadsOnExternalChange()
    {
        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
                var checkBox = window.FindControl<CheckBox>("ForceMonochromeCheckBox")!;
                Assert.AreEqual("Print in black and white only", checkBox.Content);
                Assert.AreEqual("settings.printing.force-monochrome",
                    Avalonia.Automation.AutomationProperties.GetAutomationId(checkBox));
                StringAssert.Contains(
                    Avalonia.Automation.AutomationProperties.GetName(checkBox),
                    "Print in black and white only",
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
    public async Task General_ForceMonochrome_LoadsSavedOnValue()
    {
        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings { Printing = new PrintingSettings { ForceMonochrome = true } };
            var window = new MainWindow(serverManager, new WebUiPresenter(), new SettingsService(settings));
            window.Show();
            try
            {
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
    public async Task General_ForceMonochrome_ShowsRestartBarWhileSharingRuns()
    {
        int port = GetFreeTcpPort();

        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                Sharing = new SharingSettings { Enabled = true },
                WebUi = new WebUiSettings { Enabled = true, Port = port, RequirePin = false }
            };
            var settingsService = new SettingsService(settings);
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
                var restartBar = window.FindControl<Border>("RestartBar")!;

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
    public async Task General_ForceMonochrome_ShowsNoRestartBarWhenSharingIsOff()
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
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();
            try
            {
                var restartBar = window.FindControl<Border>("RestartBar")!;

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
    public async Task Settings_RestartBar_ShowsForServerAffectingChanges_AndHidesAfterApply()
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
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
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
                window.FindControl<CheckBox>("RequirePinCheckBox")!.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                Assert.IsTrue(restartBar.IsVisible, "A server-affecting change shows the restart bar while running.");

                // Apply hides the bar and restarts the server.
                var applyBtn = window.FindControl<Button>("ApplyRestartButton")!;
                applyBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                WaitUntil(() => !restartBar.IsVisible, TimeSpan.FromSeconds(10));

                // A non-server-affecting change must not show the bar.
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
    public async Task Settings_RestartBar_HidesAfterStopAndStart()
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
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();

            try
            {
                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartBar = window.FindControl<Border>("RestartBar")!;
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
    public async Task Settings_ExternalUpdateWhileRunning_HidesRestartBar()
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
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();

            try
            {
                var startTask = serverManager.StartAsync(settingsService.Current);
                WaitUntil(() => serverManager.State == DesktopServerState.Running, TimeSpan.FromSeconds(10));
                startTask.GetAwaiter().GetResult();
                Dispatcher.UIThread.RunJobs();

                var restartBar = window.FindControl<Border>("RestartBar")!;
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
    public async Task Settings_PortSavesOnlyOnCommit_AndRejectsInvalid()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settingsService = new SettingsService(new Settings());
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();

            try
            {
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
    public async Task Settings_ShortPin_ShowsNoticeAndDoesNotSave()
    {
        await Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            var settings = new Settings
            {
                WebUi = new WebUiSettings { Enabled = true, RequirePin = true, Pin = "246810" }
            };
            var settingsService = new SettingsService(settings);
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();

            try
            {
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
    public async Task Settings_PrinterCheckboxChange_SavesSelection()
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
            var window = new MainWindow(serverManager, new WebUiPresenter(), settingsService);
            window.Show();

            try
            {
                var checkBoxes = window.FindControl<StackPanel>("PrintersListPanel")!
                    .GetLogicalDescendants().OfType<CheckBox>().ToList();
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


    private static void SetInstalledPrinters(DesktopServerManager serverManager, params (string Name, bool IsDefault)[] printers) =>
        typeof(DesktopServerManager)
            .GetProperty(nameof(DesktopServerManager.InstalledPrinters))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(serverManager, [printers.Select(p => new PrinterInfo { Name = p.Name, IsDefault = p.IsDefault }).ToList()]);

    private static async Task WithWindow(Settings initial, Action<MainWindow, SettingsService, DesktopServerManager> body, params (string Name, bool IsDefault)[] printers)
    {
        await WithTempConfigAsync(() => Session.Dispatch(() =>
        {
            var serverManager = new DesktopServerManager();
            if (printers.Length > 0)
            {
                SetInstalledPrinters(serverManager, printers);
            }
            var settings = new SettingsService(initial);
            var window = new MainWindow(serverManager, new WebUiPresenter(), settings);
            window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs();
                body(window, settings, serverManager);
            }
            finally
            {
                window.MarkQuitting();
                window.Close();
                serverManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }, CancellationToken.None));
    }

    private static Border GroupById(MainWindow window, string id) =>
        window.GetLogicalDescendants().OfType<Border>()
            .Single(b => Avalonia.Automation.AutomationProperties.GetAutomationId(b) == id);

    [TestMethod]
    public Task MainWindow_ShowsBothLanesAndGeneralByDefault_WithoutAnyClick() => WithWindow(new Settings(), (window, _, _) =>
    {
        Assert.IsNull(window.FindControl<Button>("OpenSettingsButton"), "There is no Settings toggle.");
        Assert.AreEqual(0, window.OwnedWindows.Count, "Settings never opens a second window.");

        foreach (var id in new[] { AutomationIds.SettingsGroupNative, AutomationIds.SettingsGroupWeb, AutomationIds.SettingsGroupGeneral })
        {
            Assert.IsTrue(GroupById(window, id).IsEffectivelyVisible, id + " shows on the main window.");
        }

        var texts = window.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
        CollectionAssert.Contains(texts, "Native printing");
        CollectionAssert.Contains(texts, "Browser printing");
        CollectionAssert.Contains(texts, "General");
        Assert.IsNull(window.FindControl<CheckBox>("ShareAllCheckBox"), "Share all printers is gone.");

        // General holds exactly the three options.
        var general = GroupById(window, AutomationIds.SettingsGroupGeneral);
        var general3 = general.GetLogicalDescendants().OfType<CheckBox>().Select(c => c.Name).ToList();
        CollectionAssert.AreEquivalent(new[] { "ForceMonochromeCheckBox", "StartMinimizedCheckBox", "AutoStartCheckBox" }, general3);
        Assert.AreEqual("Print in black and white only", window.FindControl<CheckBox>("ForceMonochromeCheckBox")!.Content);
        Assert.AreEqual("Start sharing when Printman opens", window.FindControl<CheckBox>("AutoStartCheckBox")!.Content);

        // The browser lane holds the web switch, QR card, port, and PIN. The native lane holds its switch and the list.
        var web = GroupById(window, AutomationIds.SettingsGroupWeb);
        foreach (var name in new[] { "EnableWebUiCheckBox", "LanQrCode", "WebPortTextBox", "RequirePinCheckBox", "CustomPinTextBox" })
        {
            Assert.IsTrue(web.GetLogicalDescendants().OfType<Control>().Any(c => c.Name == name), name + " is in the browser lane.");
        }
        var native = GroupById(window, AutomationIds.SettingsGroupNative);
        foreach (var name in new[] { "EnableSharingCheckBox", "PrintersListPanel", "RefreshPrintersButton" })
        {
            Assert.IsTrue(native.GetLogicalDescendants().OfType<Control>().Any(c => c.Name == name), name + " is in the native lane.");
        }
    });

    [TestMethod]
    public Task WebSwitch_Off_DisablesQrAddressPortAndPinTogether() => WithWindow(new Settings(), (window, settings, _) =>
    {
        var toggle = window.FindControl<ToggleSwitch>("EnableWebUiCheckBox")!;
        var body = window.FindControl<Grid>("WebBody")!;
        Assert.IsTrue(body.IsEnabled);
        Assert.IsTrue(window.FindControl<TextBox>("WebPortTextBox")!.IsEffectivelyEnabled);
        Assert.IsTrue(window.FindControl<TextBox>("CustomPinTextBox")!.IsEffectivelyEnabled);

        toggle.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.IsFalse(settings.Current.WebUi.Enabled, "One switch saves the web lane setting.");
        Assert.IsFalse(body.IsEnabled);
        Assert.IsTrue(body.Opacity < 1, "The lane body is greyed out.");
        foreach (var name in new[] { "WebPortTextBox", "RequirePinCheckBox", "CustomPinTextBox", "LanQrCode" })
        {
            Assert.IsFalse(window.FindControl<Control>(name)!.IsEffectivelyEnabled, name + " is disabled with the switch.");
        }
        Assert.IsTrue(toggle.IsEffectivelyEnabled, "The switch itself stays usable.");
        Assert.AreEqual("Browser printing is off.", window.FindControl<SelectableTextBlock>("SingleLanUrlText")!.Text);
        Assert.AreEqual("Browser off", window.FindControl<TextBlock>("WebChipText")!.Text);

        toggle.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        Assert.IsTrue(body.IsEnabled);
        Assert.IsTrue(window.FindControl<TextBox>("WebPortTextBox")!.IsEffectivelyEnabled);
        Assert.AreEqual("Browser ready", window.FindControl<TextBlock>("WebChipText")!.Text);
    });

    [TestMethod]
    public Task NativeSwitch_Off_DisablesThePrinterList() => WithWindow(new Settings(), (window, settings, _) =>
    {
        var toggle = window.FindControl<ToggleSwitch>("EnableSharingCheckBox")!;
        var list = window.FindControl<StackPanel>("PrintersListPanel")!;
        Assert.IsTrue(list.IsEffectivelyEnabled);
        Assert.AreEqual("Native ready", window.FindControl<TextBlock>("NativeChipText")!.Text);

        toggle.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        Assert.IsFalse(settings.Current.Sharing.Enabled);
        Assert.IsFalse(list.IsEffectivelyEnabled);
        Assert.IsFalse(window.FindControl<Button>("RefreshPrintersButton")!.IsEffectivelyEnabled);
        Assert.AreEqual("Native off", window.FindControl<TextBlock>("NativeChipText")!.Text);
    });

    [TestMethod]
    public Task StartButton_IsDisabledWithAHint_WhenBothLanesAreOff() => WithWindow(
        new Settings { Sharing = new SharingSettings { Enabled = false }, WebUi = new WebUiSettings { Enabled = false } },
        (window, _, _) =>
        {
            var start = window.FindControl<Button>("PrimaryActionButton")!;
            Assert.IsFalse(start.IsEnabled);
            StringAssert.Contains(window.FindControl<TextBlock>("SubtitleText")!.Text, "Turn on native printing or browser printing");

            window.FindControl<ToggleSwitch>("EnableWebUiCheckBox")!.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.IsTrue(start.IsEnabled, "One lane is enough to start.");
            Assert.AreEqual("Choose how devices print, then start sharing.", window.FindControl<TextBlock>("SubtitleText")!.Text);
        });

    [TestMethod]
    public Task PrinterList_TickOneByOne_SavesTheSelection_AndShowsTags() => WithWindow(
        new Settings(),
        (window, settings, _) =>
        {
            var list = window.FindControl<StackPanel>("PrintersListPanel")!;
            var boxes = list.GetLogicalDescendants().OfType<CheckBox>().ToList();
            Assert.AreEqual(3, boxes.Count);
            Assert.AreEqual("1 of 3 printers shared", window.FindControl<TextBlock>("PrinterSummaryText")!.Text,
                "The default printer is ticked when nothing is chosen yet.");

            boxes[1].IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            boxes[2].IsChecked = true;
            Dispatcher.UIThread.RunJobs();

            CollectionAssert.AreEquivalent(new[] { "Brother", "Canon", "PDF" }, settings.Current.Sharing.SelectedPrinters);
            Assert.AreEqual("3 of 3 printers shared", window.FindControl<TextBlock>("PrinterSummaryText")!.Text);

            boxes[0].IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            CollectionAssert.AreEquivalent(new[] { "Canon", "PDF" }, settings.Current.Sharing.SelectedPrinters);
            var tags = list.GetLogicalDescendants().OfType<TextBlock>().Where(t => t.Text is "Not shared" or "Will be shared" or "Visible on network").Select(t => t.Text).ToList();
            CollectionAssert.AreEqual(new[] { "Not shared", "Will be shared", "Will be shared" }, tags);
        },
        ("Brother", true), ("Canon", false), ("PDF", false));

    [TestMethod]
    public Task ShareAllFlag_IsMigratedOnceToAnExplicitSelection() => WithWindow(
        new Settings { Sharing = new SharingSettings { Enabled = true, ShareAllPrinters = true } },
        (window, settings, _) =>
        {
            Assert.IsFalse(settings.Current.Sharing.ShareAllPrinters, "The flag is retired once the printers are known.");
            CollectionAssert.AreEquivalent(new[] { "Brother", "Canon" }, settings.Current.Sharing.SelectedPrinters);
            Assert.IsFalse(SettingsStore.Load().Sharing.ShareAllPrinters, "The change is persisted.");
            var boxes = window.FindControl<StackPanel>("PrintersListPanel")!.GetLogicalDescendants().OfType<CheckBox>().ToList();
            Assert.IsTrue(boxes.All(b => b.IsChecked == true), "Every printer is ticked after the migration.");
        },
        ("Brother", true), ("Canon", false));
}
