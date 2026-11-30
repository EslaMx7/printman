using Printman.Core.Models;
using Printman.Services;
using Printman.Tests.Support;

namespace Printman.Tests.Services;

[TestClass]
[DoNotParallelize]
public sealed class SettingsServiceTests
{
    [TestInitialize]
    public void ResetSeams()
    {
        SettingsStore.OverrideConfigDirectory = null;
        SettingsStore.OverrideIsMacOS = null;
    }

    [TestCleanup]
    public void ResetSeamsAfter()
    {
        SettingsStore.OverrideConfigDirectory = null;
        SettingsStore.OverrideIsMacOS = null;
    }

    [TestMethod]
    public void Current_ReturnsTheInitialSettings()
    {
        var settings = new Settings { General = new GeneralSettings { AutoStartServer = true } };
        var service = new SettingsService(settings);

        Assert.AreSame(settings, service.Current);
        Assert.IsTrue(service.Current.General.AutoStartServer);
    }

    [TestMethod]
    public void Update_MutatesSavesAndRaisesChangedOnce()
    {
        using var dir = new TempDirectory();
        SettingsStore.OverrideConfigDirectory = dir.Path;
        SettingsStore.OverrideIsMacOS = false;

        var service = new SettingsService(new Settings());
        int changed = 0;
        service.Changed += () => changed++;

        service.Update(s => s.Sharing.ShareAllPrinters = true);

        Assert.AreEqual(1, changed, "Changed fires exactly once per Update.");
        Assert.IsTrue(service.Current.Sharing.ShareAllPrinters);
        Assert.IsTrue(SettingsStore.Load().Sharing.ShareAllPrinters, "Update persists to settings.json.");
    }

    [TestMethod]
    public void Update_NullAction_Throws()
    {
        var service = new SettingsService(new Settings());

        Assert.ThrowsExactly<ArgumentNullException>(() => service.Update(null!));
    }

    [TestMethod]
    public void Update_ConcurrentUpdates_AreSafe()
    {
        using var dir = new TempDirectory();
        SettingsStore.OverrideConfigDirectory = dir.Path;
        SettingsStore.OverrideIsMacOS = false;

        var service = new SettingsService(new Settings());
        var tasks = Enumerable.Range(0, 50)
            .Select(i => Task.Run(() => service.Update(s => s.General.LaunchAtLogin = true)))
            .ToArray();

        Task.WaitAll(tasks);

        Assert.IsTrue(service.Current.General.LaunchAtLogin);
        Assert.IsTrue(SettingsStore.Load().General.LaunchAtLogin, "The final save lands on disk.");
    }

    [TestMethod]
    public void IsEnabled_ReturnsFalse_WhenRegistryIsEmpty()
    {
        var service = new SettingsService(new Settings());

        Assert.IsFalse(service.IsEnabled("any-flag"));
    }
}
