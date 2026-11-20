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

    /// <summary>The programs a connection test may run: the account count and the panel version.</summary>
    private static readonly string[] ConnectionTestPrograms = ["list-domains", "info"];

    /// <summary>
    /// With the right credentials the test connects and counts the top-level accounts; it changes nothing.
    /// </summary>
    [Fact]
    public async Task TestConnection_RightCredentials_ConnectsAndCountsAccounts()
    {
        _harness.Panel.AddAccount("a.test", "usera");
        _harness.Panel.AddAccount("b.test", "userb");

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(2, result.AccountCount);
        Assert.All(_harness.Panel.Requests, request => Assert.Contains(request.Program, ConnectionTestPrograms));
        Assert.Equal(1, _harness.Panel.CallsTo("list-domains"));
    }

    /// <summary>The test reports the version the panel states, and counts accounts from a names-only listing.</summary>
    [Fact]
    public async Task TestConnection_PanelStatesAVersion_ReportsItAndAsksForNamesOnly()
    {
        _harness.Panel.AddAccount("a.test", "usera");

        var result = await TestAsync(_harness.Server);

        Assert.Equal("7.9.0.pro-1", result.Version);
        var listing = Assert.Single(_harness.Panel.Requests, request => request.Program == "list-domains");
        Assert.True(listing.Form.ContainsKey("name-only"));
        Assert.False(listing.Form.ContainsKey("multiline"));
    }

    /// <summary>A panel with no info program is still connected, with no version.</summary>
    [Fact]
    public async Task TestConnection_PanelWithoutTheInfoProgram_ConnectsWithNoVersion()
    {
        _harness.Panel.PanelVersion = null;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Null(result.Version);
    }

    /// <summary>A panel with no accounts connects with a count of zero.</summary>
    [Fact]
    public async Task TestConnection_EmptyPanel_ConnectsWithZeroAccounts()
    {
        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Connected, result.Outcome);
        Assert.Equal(0, result.AccountCount);
    }

    /// <summary>
    /// An answer that carries no output member is not a list of names, so it is not read as a panel with no accounts.
    /// </summary>
    [Fact]
    public async Task TestConnection_AnswerWithoutOutput_IsNotReadAsZeroAccounts()
    {
        _harness.Panel.ForcedBody = """{"status":"success"}""";

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.Null(result.AccountCount);
    }

    /// <summary>A wrong password is an authentication failure.</summary>
    [Fact]
    public async Task TestConnection_WrongPassword_IsAuthenticationFailed()
    {
        var server = PluginHarness.ServerWith(FakeVirtualminPanel.AdminUser, "wrong-password", null);

        var result = await TestAsync(server);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
        Assert.Null(result.AccountCount);
    }

    /// <summary>
    /// Both statuses a panel uses to turn a sign in away, 401 and 403, are an authentication failure and not an
    /// unreachable panel.
    /// </summary>
    /// <param name="status">The HTTP status the panel answers.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task TestConnection_RejectedCredentialStatus_IsAuthenticationFailed(HttpStatusCode status)
    {
        _harness.Panel.ForcedStatus = status;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A user the panel will not let run remote commands is an authentication failure too: the panel answered and
    /// turned the user away.
    /// </summary>
    [Fact]
    public async Task TestConnection_RemoteCommandsDenied_IsAuthenticationFailed()
    {
        _harness.Panel.DenyRemoteCommands = true;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.AuthenticationFailed, result.Outcome);
    }

    /// <summary>
    /// A panel that cannot be reached is unreachable, and the failure is logged without the panel's password.
    /// </summary>
    [Fact]
    public async Task TestConnection_PanelOffline_IsUnreachable()
    {
        _harness.Panel.Offline = true;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
        Assert.DoesNotContain(
            _harness.Logs.Lines,
            line => line.Contains(FakeVirtualminPanel.AdminPassword, StringComparison.Ordinal));
    }

    /// <summary>
    /// A panel that does not send its headers in time is unreachable, and the test returns an answer instead of
    /// throwing the timeout.
    /// </summary>
    [Fact]
    public async Task TestConnection_HeadersThatNeverArrive_IsUnreachable()
    {
        _harness.Panel.HeaderTimeout = true;

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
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

    /// <summary>
    /// An address that answers 200 with something that is not the remote API's JSON is unreachable, not a failed sign
    /// in.
    /// </summary>
    [Fact]
    public async Task TestConnection_AnswerThatIsNotJson_IsUnreachable()
    {
        _harness.Panel.ForcedBody = "<html>a login page</html>";

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A panel that sends its headers and then stops sending the body is unreachable once the body deadline passes,
    /// and the test returns instead of waiting for ever.
    /// </summary>
    [Fact]
    public async Task TestConnection_BodyThatStopsArriving_IsUnreachableWhenTheDeadlinePasses()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _harness.Panel.ForcedStream = body;
        var test = TestAsync(_harness.Server);
        await body.Stalled;

        _harness.Clock.Advance(TimeSpan.FromMinutes(5));

        var result = await test;
        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>A connection that breaks in the middle of the body is unreachable, and the test never throws.</summary>
    [Fact]
    public async Task TestConnection_ConnectionBreaksInTheMiddleOfTheBody_IsUnreachable()
    {
        _harness.Panel.ForcedStream = new ScriptedBodyStream(10, stallAtEnd: false, breakAtEnd: true);

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>An address that answers from another host is unreachable, not a panel.</summary>
    [Fact]
    public async Task TestConnection_AnswerFromAnotherHost_IsUnreachable()
    {
        _harness.Panel.AnswerFromAddress = new Uri("https://other.example.test/virtual-server/remote.cgi");

        var result = await TestAsync(_harness.Server);

        Assert.Equal(PanelConnectionOutcome.Unreachable, result.Outcome);
    }

    /// <summary>
    /// A server with no user, no password or an impossible port is not configured, and the panel is not called.
    /// </summary>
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

    /// <summary>
    /// The saved port and the SSL switch decide the address: plain HTTP on another port is used as saved.
    /// </summary>
    [Fact]
    public async Task TestConnection_SavedPortAndPlainHttp_AreHonoured()
    {
        var server = new PanelServerConnection(
            7,
            "plain",
            "panel.example.test",
            null,
            8443,
            false,
            FakeVirtualminPanel.AdminUser,
            null,
            FakeVirtualminPanel.AdminPassword);

        await TestAsync(server);

        Assert.NotEmpty(_harness.Panel.Requests);
        Assert.All(
            _harness.Panel.Requests,
            request =>
            {
                Assert.Equal("http", request.Scheme);
                Assert.Equal(8443, request.Port);
            });
    }

    /// <summary>The address is built from the host name, not from an IP address the host also knows.</summary>
    [Fact]
    public async Task TestConnection_ServerWithAnIpAddress_StillUsesTheHostName()
    {
        var server = new PanelServerConnection(
            7,
            "named",
            "panel.example.test",
            "198.51.100.7",
            null,
            true,
            FakeVirtualminPanel.AdminUser,
            null,
            FakeVirtualminPanel.AdminPassword);

        await TestAsync(server);

        Assert.NotEmpty(_harness.Panel.Requests);
        Assert.All(_harness.Panel.Requests, request => Assert.Equal("panel.example.test", request.Host));
    }

    /// <summary>Runs the SDK's check that the test answers instead of throwing, for a server.</summary>
    /// <param name="server">The server to test.</param>
    /// <returns>The result.</returns>
    private Task<PanelConnectionTestResult> TestAsync(PanelServerConnection server)
    {
        return ProvisioningContract.AssertTestConnectionAnswersAsync(
            _harness.Plugin,
            new PanelTestConnectionContext(server),
            CancellationToken.None);
    }
}
