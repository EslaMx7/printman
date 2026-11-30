using System.Net;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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
                var field = typeof(MainWindow).GetField(
                    "_settingsWindow",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

                openBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                var first = field.GetValue(window);
                Assert.IsNotNull(first, "Open Settings opens the Settings window.");

                openBtn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                Assert.AreSame(first, field.GetValue(window), "Reopening activates the existing Settings window.");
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
