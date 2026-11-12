using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// Single sign on: the panel's remote API cannot start a session for another user, so the plugin says so and does not
/// pretend.
/// </summary>
public sealed class SingleSignOnTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>For an existing account the answer is not supported, with no link and no call to the panel.</summary>
    [Fact]
    public async Task CreateSsoLink_ExistingAccount_IsNotSupported()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var account = _harness.Account();

        var context = new PanelSsoContext(account.Server, account.Service, "203.0.113.5");

        var result = await _harness.Plugin.CreateSsoLinkAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Null(result.Url);
        Assert.Null(result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>
    /// For an unknown account the answer is also not supported, which the SDK allows beside not found.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_UnknownAccount_IsNotSupported()
    {
        var account = _harness.Account("none.test");

        var context = new PanelSsoContext(account.Server, account.Service, null);

        var result = await _harness.Plugin.CreateSsoLinkAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
    }
}
