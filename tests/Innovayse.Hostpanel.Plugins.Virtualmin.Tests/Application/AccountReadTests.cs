using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Reading one account and checking names before an account is made.</summary>
public sealed class AccountReadTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>A held account is read with its domain, status, plan and login address.</summary>
    [Fact]
    public async Task GetAccount_HeldAccount_IsReadWithItsDetails()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Pro").Disabled = true;

        var result = await _harness.Plugin.GetAccountAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(PluginHarness.Domain, result.Value!.ProvisioningRef);
        Assert.Equal(PanelAccountStatus.Suspended, result.Value.Status);
        Assert.Equal("Pro", result.Value.PackageName);
        Assert.Equal("https://panel.example.test:10000/", result.Value.ControlPanelUrl);
    }

    /// <summary>An account the panel does not hold is not found.</summary>
    [Fact]
    public async Task GetAccount_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.GetAccountAsync(_harness.Account("none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A reference that is not a domain name is refused and nothing is sent.</summary>
    [Fact]
    public async Task GetAccount_ReferenceThatIsNotADomain_IsRefusedWithoutACall()
    {
        var result = await _harness.Plugin.GetAccountAsync(_harness.Account("not a domain"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>A good user name and domain are accepted, and the check never contacts the panel.</summary>
    [Fact]
    public async Task CheckAccountNames_GoodNames_AreAcceptedWithoutContactingThePanel()
    {
        var check = await _harness.Plugin.CheckAccountNamesAsync(
            new PanelAccountNamesContext("exampleuser", "Example.Test", PanelAccountNameUse.NewAccount),
            CancellationToken.None);

        Assert.True(check.UsernameAccepted);
        Assert.True(check.DomainAccepted);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>A bad user name and a bad domain are each refused on their own, and a missing name reads accepted.</summary>
    [Fact]
    public async Task CheckAccountNames_BadNames_AreRefusedSeparately()
    {
        var bad = await _harness.Plugin.CheckAccountNamesAsync(
            new PanelAccountNamesContext("Bad User", "nodots", PanelAccountNameUse.NewAccount),
            CancellationToken.None);
        var onlyDomain = await _harness.Plugin.CheckAccountNamesAsync(
            new PanelAccountNamesContext(null, "example.test", PanelAccountNameUse.NewAccount),
            CancellationToken.None);

        Assert.False(bad.UsernameAccepted);
        Assert.False(bad.DomainAccepted);
        Assert.True(onlyDomain.UsernameAccepted);
        Assert.True(onlyDomain.DomainAccepted);
    }
}
