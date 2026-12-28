using Printman.Core.Models;
using Printman.Desktop.Services;

namespace Printman.Desktop.Tests;

[TestClass]
public sealed class FirewallActionsTests
{
    [TestMethod]
    public void Plan_UsesOnlyTypedPrivateRulesForTheLivePrinter()
    {
        var info = new ServerRuntimeInfo
        {
            SharingEnabled = true, IppPort = 8631, MdnsActive = true,
            Firewall = new FirewallReport(["netsh unexpected"], true, true)
        };
        var rules = FirewallActions.Plan(info);
        Assert.AreEqual(2, rules.Count);
        var text = FirewallActions.CopyScript(rules);
        StringAssert.Contains(text, "localport=8631");
        StringAssert.Contains(text, "localport=5353");
        Assert.AreEqual(2, text.Split("profile=private").Length - 1);
        Assert.IsFalse(text.Contains("unexpected"));
        Assert.AreEqual(1, FirewallActions.Plan(info with { MdnsActive = false }).Count);
        Assert.AreEqual(0, FirewallActions.Plan(info with { SharingEnabled = false }).Count);
        Assert.AreEqual(0, FirewallActions.Plan(info with { IppPort = 0 }).Count);
        Assert.AreEqual(0, FirewallActions.Plan(info with { Firewall = FirewallReport.Empty }).Count);
        Assert.AreEqual(0, FirewallActions.Plan(info with { Firewall = FirewallReport.Unknown }).Count);
        Assert.AreEqual(0, FirewallActions.Plan(info with { Firewall = info.Firewall with { Blocked = true } }).Count);
        Assert.AreEqual(1, FirewallActions.Plan(info with { Firewall = info.Firewall with { NeedsIpp = false } }).Count);
    }

    [TestMethod]
    public async Task Run_StopsAtFirstFailureAndDoesNotRunAfterStop()
    {
        var info = new ServerRuntimeInfo
        {
            SharingEnabled = true, IppPort = 631, MdnsActive = true,
            Firewall = new FirewallReport([], true, true)
        };
        var calls = 0;
        var rules = FirewallActions.Plan(info);
        var result = await FirewallActions.RunAsync(rules, () => true, _ => Task.FromResult(++calls == 0));
        Assert.IsFalse(result);
        Assert.AreEqual(1, calls);
        result = await FirewallActions.RunAsync(rules, () => false, _ => Task.FromResult(++calls > 0));
        Assert.IsFalse(result);
        Assert.AreEqual(1, calls);
        result = await FirewallActions.RunAsync(rules, () => true, _ => Task.FromResult(++calls > 0));
        Assert.IsTrue(result);
        Assert.AreEqual(3, calls);
    }
}
