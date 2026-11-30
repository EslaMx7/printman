using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Printman.Core.Models;
using Printman.Desktop.Services;
using Printman.Services;

namespace Printman.Desktop.Tests;

[TestClass]
public sealed class DesktopServerManagerTests
{
    [TestMethod]
    public async Task BuildServiceProvider_ResolvesTheSharedSettingsService()
    {
        var settingsService = new SettingsService(new Settings());

        await using var manager = new DesktopServerManager(settingsService);
        using var provider = manager.BuildServiceProvider();

        Assert.AreSame(
            settingsService,
            provider.GetRequiredService<SettingsService>(),
            "The provider built by the server manager must resolve the app's single SettingsService.");
    }
}
