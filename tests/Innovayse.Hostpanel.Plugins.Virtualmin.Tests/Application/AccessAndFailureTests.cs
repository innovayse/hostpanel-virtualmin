using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// What every operation does when the credentials are missing, rejected or not allowed to run remote commands, and when
/// the panel does not answer as its API.
/// </summary>
public sealed class AccessAndFailureTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Server records the plugin cannot sign in with.</summary>
    /// <returns>The records, each as a two-element argument list.</returns>
    public static TheoryData<string?, string?> UnusableCredentials()
    {
        return new TheoryData<string?, string?>
        {
            { null, "pw" },
            { "admin", null },
            { "admin", string.Empty },
            { "ad:min", "pw" },
            { "admin", "pw\nx" },
            { "ad\nmin", "pw" },
        };
    }

    /// <summary>
    /// With no usable credentials every operation is refused for another reason, not as access denied, without calling
    /// the panel.
    /// </summary>
    /// <param name="username">The panel user.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [MemberData(nameof(UnusableCredentials))]
    public async Task Operations_MissingCredentials_AreRefusedAsOther(string? username, string? password)
    {
        var server = PluginHarness.ServerWith(username, password, null);

        var reasons = await RefusalsOfEveryOperationAsync(server);

        Assert.All(reasons, reason => Assert.Equal(PanelRefusalReason.Other, reason));
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>
    /// A panel whose remote API refuses to run commands for the signed-in user makes every operation answer access
    /// denied, and nothing is changed.
    /// </summary>
    [Fact]
    public async Task Operations_RemoteCommandsDenied_AreRefusedAsAccessDenied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.DenyRemoteCommands = true;

        var reasons = await RefusalsOfEveryOperationAsync(_harness.Server);

        Assert.All(reasons, reason => Assert.Equal(PanelRefusalReason.AccessDenied, reason));
        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A password the panel rejects is a failure of the operation, not a refusal: the outcome is not a verdict on the
    /// request, so the call throws, and nothing is changed.
    /// </summary>
    [Fact]
    public async Task Operations_PanelRejectsThePassword_ThrowCredentialsRejected()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var server = PluginHarness.ServerWith(FakeVirtualminPanel.AdminUser, "wrong-password", null);
        var service = new PanelService(1, PluginHarness.Domain);

        var terminate = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.TerminateAccountAsync(
                new PanelTerminateContext(server, service, "r"),
                CancellationToken.None));
        var createContext = _harness.Create() with { Server = server };
        var create = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.CreateAccountAsync(createContext, CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.CredentialsRejected, terminate.Kind);
        Assert.Equal(VirtualminFailureKind.CredentialsRejected, create.Kind);
        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A panel that answers HTTP 403 is treated like one that answers 401: the credentials are wrong, and the operation
    /// fails instead of being refused.
    /// </summary>
    [Fact]
    public async Task Operations_PanelAnswersForbidden_ThrowCredentialsRejected()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.Forbidden;

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.CredentialsRejected, thrown.Kind);
    }

    /// <summary>
    /// A panel that cannot be reached makes an operation throw a transport failure, because the host must treat it as
    /// unfinished and retry; the transport's own fault is not carried along.
    /// </summary>
    [Fact]
    public async Task Operations_PanelOffline_ThrowTransportFailedSoTheHostRetries()
    {
        _harness.Panel.Offline = true;
        var terminate = new PanelTerminateContext(_harness.Server, new PanelService(1, PluginHarness.Domain), "r");

        var created = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None));
        var terminated = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.TerminateAccountAsync(terminate, CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.TransportFailed, created.Kind);
        Assert.Equal(VirtualminFailureKind.TransportFailed, terminated.Kind);
        Assert.Null(created.InnerException);
    }

    /// <summary>
    /// An address that answers something other than the remote API makes an operation throw, without the body in the
    /// message.
    /// </summary>
    [Fact]
    public async Task Operations_AddressThatIsNotThePanel_ThrowWithoutTheBody()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.OK;
        _harness.Panel.ForcedBody = "<html>sign in, exampleuser</html>";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.MalformedAnswer, thrown.Kind);
        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A body that stops arriving makes an operation throw once the deadline passes, so the host retries instead of
    /// waiting for ever.
    /// </summary>
    [Fact]
    public async Task Operations_BodyThatStopsArriving_ThrowTimedOutWhenTheDeadlinePasses()
    {
        var body = new ScriptedBodyStream(0, stallAtEnd: true);
        _harness.Panel.ForcedStream = body;
        var call = _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);
        await body.Stalled;

        _harness.Clock.Advance(TimeSpan.FromMinutes(5));

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(() => call);
        Assert.Equal(VirtualminFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>A cancelled call throws the cancellation, which the host treats like any unfinished call.</summary>
    [Fact]
    public async Task Operations_CancelledCall_ThrowsCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _harness.Plugin.GetUsageAsync(_harness.Account(), cancelled.Token));
    }

    /// <summary>Runs every operation of the plugin against a server and collects the refusal reason of each.</summary>
    /// <param name="server">The server to run the operations against.</param>
    /// <returns>The reasons, one per operation, in a fixed order.</returns>
    private async Task<List<PanelRefusalReason?>> RefusalsOfEveryOperationAsync(PanelServerConnection server)
    {
        var service = new PanelService(1, PluginHarness.Domain);
        var plugin = _harness.Plugin;

        var create = await plugin.CreateAccountAsync(
            _harness.Create() with { Server = server },
            CancellationToken.None);
        var suspend = await plugin.SuspendAccountAsync(
            new PanelSuspendContext(server, service, "r"),
            CancellationToken.None);
        var unsuspend = await plugin.UnsuspendAccountAsync(
            new PanelAccountContext(server, service),
            CancellationToken.None);
        var terminate = await plugin.TerminateAccountAsync(
            new PanelTerminateContext(server, service, "r"),
            CancellationToken.None);
        var package = await plugin.ChangePackageAsync(
            new PanelChangePackageContext(server, service, new PanelPackage("Pro")),
            CancellationToken.None);
        var password = await plugin.ChangePasswordAsync(
            new PanelChangePasswordContext(server, service, "N3w-secret-pass"),
            CancellationToken.None);
        var usage = await plugin.GetUsageAsync(new PanelAccountContext(server, service), CancellationToken.None);
        var list = await plugin.ListAccountsAsync(new PanelListAccountsContext(server, null), CancellationToken.None);
        var packages = await plugin.ListPackagesAsync(new PanelListPackagesContext(server), CancellationToken.None);

        return
        [
            create.Reason,
            suspend.Reason,
            unsuspend.Reason,
            terminate.Reason,
            package.Reason,
            password.Reason,
            usage.Reason,
            list.Reason,
            packages.Reason,
        ];
    }
}
