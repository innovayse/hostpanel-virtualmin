using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>The connection test: every outcome is an answer, none is an exception.</summary>
public sealed class TestConnectionTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Runs the SDK's check that the test answers instead of throwing, for a server.</summary>
    /// <param name="server">The server to test.</param>
    /// <returns>The result.</returns>
    private Task<PanelConnectionTestResult> TestAsync(PanelServerConnection server)
    {
        return ProvisioningContract.AssertTestConnectionAnswersAsync(_harness.Plugin, new PanelTestConnectionContext(server), CancellationToken.None);
    }

    /// <summary>With the right credentials the test connects and counts the top-level accounts; it changes nothing.</summary>
    [Fact]
    public async Task TestConnection_RightCredentials_ConnectsAndCountsAccounts()
    {
        _harness.Panel.AddAccount("a.test", "usera");
        _harness.Panel.AddAccount("b.test", "userb");

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
        Assert.All(_harness.Panel.Requests, request => Assert.Equal("list-domains", request.Program));
    }

    /// <summary>A panel with no accounts connects with a count of zero.</summary>
    [Fact]
    public async Task TestConnection_EmptyPanel_ConnectsWithZeroAccounts()
    {
        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(0, result.AccountCount);
    }

    /// <summary>A wrong password is an authentication failure.</summary>
    [Fact]
    public async Task TestConnection_WrongPassword_IsAuthenticationFailed()
    {
        var result = await TestAsync(PluginHarness.ServerWith(FakeVirtualminPanel.AdminUser, "wrong-password", null));

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        Assert.Null(result.AccountCount);
    }

    /// <summary>A panel that cannot be reached is unreachable, and the failure is logged without the panel's password.</summary>
    [Fact]
    public async Task TestConnection_PanelOffline_IsUnreachable()
    {
        _harness.Panel.Offline = true;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.DoesNotContain(_harness.Logs.Lines, line => line.Contains(FakeVirtualminPanel.AdminPassword, StringComparison.Ordinal));
    }

    /// <summary>An address that answers something other than the remote API is unreachable too.</summary>
    /// <param name="status">The HTTP status the address answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task TestConnection_AddressThatIsNotThePanel_IsUnreachable(HttpStatusCode status)
    {
        _harness.Panel.ForcedStatus = status;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A server with no user, no password or an impossible port is not configured, and the panel is not called.</summary>
    /// <param name="username">The panel user.</param>
    /// <param name="password">The password.</param>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(null, "pw", null)]
    [InlineData("admin", null, null)]
    [InlineData("admin", " ", null)]
    [InlineData("ad:min", "pw", null)]
    [InlineData("admin", "pw\nx", null)]
    [InlineData("admin", "pw", 0)]
    [InlineData("admin", "pw", 70000)]
    public async Task TestConnection_IncompleteServer_IsNotConfigured(string? username, string? password, int? port)
    {
        var result = await TestAsync(PluginHarness.ServerWith(username, password, port));

        Assert.Equal(PanelConnectionOutcome.NotConfigured, result.Outcome);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>The saved port and the SSL switch decide the address: plain HTTP on another port is used as saved.</summary>
    [Fact]
    public async Task TestConnection_SavedPortAndPlainHttp_AreHonoured()
    {
        var server = new PanelServerConnection(7, "plain", "panel.example.test", null, 8443, false, FakeVirtualminPanel.AdminUser, null, FakeVirtualminPanel.AdminPassword);

        await TestAsync(server);

        var request = Assert.Single(_harness.Panel.Requests);
        Assert.Equal("http", request.Scheme);
        Assert.Equal(8443, request.Port);
    }

    /// <summary>The address is built from the host name, not from an IP address the host also knows.</summary>
    [Fact]
    public async Task TestConnection_ServerWithAnIpAddress_StillUsesTheHostName()
    {
        var server = new PanelServerConnection(7, "named", "panel.example.test", "198.51.100.7", null, true, FakeVirtualminPanel.AdminUser, null, FakeVirtualminPanel.AdminPassword);

        await TestAsync(server);

        Assert.Equal("panel.example.test", Assert.Single(_harness.Panel.Requests).Host);
    }
}
