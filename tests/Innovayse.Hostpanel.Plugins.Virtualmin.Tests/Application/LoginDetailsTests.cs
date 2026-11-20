using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>The login details: how a client enters the panel, read from the panel and never invented.</summary>
public sealed class LoginDetailsTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// The details name the owner's user name, the domain and the panel's own sign-in address, with no password.
    /// </summary>
    [Fact]
    public async Task GetLoginDetails_ExistingAccount_NamesTheUserTheDomainAndThePanel()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.GetLoginDetailsAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var details = Assert.IsType<PanelLoginDetails>(result.Value);
        Assert.Equal(PluginHarness.Username, details.Username);
        Assert.Null(details.Password);
        Assert.Equal(PluginHarness.Domain, details.Domain);
        Assert.Equal("https://panel.example.test:10000/", details.LoginUrl);
    }

    /// <summary>The server's address is passed on when the host holds one.</summary>
    [Fact]
    public async Task GetLoginDetails_ServerHasAnAddress_PassesItOn()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var account = _harness.Account();
        var server = account.Server with { IpAddress = "203.0.113.9" };

        var result = await _harness.Plugin.GetLoginDetailsAsync(
            new PanelAccountContext(server, account.Service),
            CancellationToken.None);

        Assert.Equal("203.0.113.9", result.Value?.ServerIp);
    }

    /// <summary>An unknown account is not found.</summary>
    [Fact]
    public async Task GetLoginDetails_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.GetLoginDetailsAsync(_harness.Account("none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A reference that is not a domain name is refused as one, and nothing is sent.</summary>
    [Fact]
    public async Task GetLoginDetails_ReferenceIsNotADomain_IsRefusedWithoutACall()
    {
        var result = await _harness.Plugin.GetLoginDetailsAsync(
            _harness.Account("not a domain"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>A panel that answers no user name for the account leaves nothing honest to show.</summary>
    [Fact]
    public async Task GetLoginDetails_PanelStatesNoUserName_IsRefused()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, " ");

        var result = await _harness.Plugin.GetLoginDetailsAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Null(result.Value);
    }

    /// <summary>The SDK's checks hold: readable details for a held account, not found for an unknown one.</summary>
    [Fact]
    public async Task GetLoginDetails_SdkContractChecks_Hold()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var details = await ProvisioningContract.AssertLoginDetailsAreReadableAsync(
            _harness.Plugin,
            _harness.Account(),
            CancellationToken.None);
        await ProvisioningContract.AssertUnknownAccountLoginIsNotFoundAsync(
            _harness.Plugin,
            _harness.Account("none.test"),
            CancellationToken.None);

        ProvisioningContract.AssertHidesSecrets(details, FakeVirtualminPanel.AdminPassword);
    }
}
