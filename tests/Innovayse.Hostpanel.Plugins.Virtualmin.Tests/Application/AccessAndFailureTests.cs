using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>What every operation does when the credentials are missing or rejected and when the panel does not answer as its API.</summary>
public sealed class AccessAndFailureTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Server records the plugin cannot sign in with.</summary>
    /// <returns>The records, each as a one-element argument list.</returns>
    public static TheoryData<string?, string?> UnusableCredentials()
    {
        return new TheoryData<string?, string?> { { null, "pw" }, { "admin", null }, { "admin", string.Empty }, { "ad:min", "pw" }, { "admin", "pw\nx" }, { "ad\nmin", "pw" } };
    }

    /// <summary>With no usable credentials every operation is refused as access denied without calling the panel.</summary>
    /// <param name="username">The panel user.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [MemberData(nameof(UnusableCredentials))]
    public async Task Operations_MissingCredentials_AreRefusedAsAccessDenied(string? username, string? password)
    {
        var server = PluginHarness.ServerWith(username, password, null);
        var service = new PanelService(1, PluginHarness.Domain);
        var plugin = _harness.Plugin;

        var create = await plugin.CreateAccountAsync(_harness.Create() with { Server = server }, CancellationToken.None);
        var suspend = await plugin.SuspendAccountAsync(new PanelSuspendContext(server, service, "r"), CancellationToken.None);
        var unsuspend = await plugin.UnsuspendAccountAsync(new PanelAccountContext(server, service), CancellationToken.None);
        var terminate = await plugin.TerminateAccountAsync(new PanelTerminateContext(server, service, "r"), CancellationToken.None);
        var package = await plugin.ChangePackageAsync(new PanelChangePackageContext(server, service, new PanelPackage("Pro")), CancellationToken.None);
        var password2 = await plugin.ChangePasswordAsync(new PanelChangePasswordContext(server, service, "N3w-secret-pass"), CancellationToken.None);
        var usage = await plugin.GetUsageAsync(new PanelAccountContext(server, service), CancellationToken.None);
        var list = await plugin.ListAccountsAsync(new PanelListAccountsContext(server, null), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, create.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, suspend.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, unsuspend.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, terminate.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, package.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, password2.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, usage.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, list.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>A password the panel rejects is an access-denied refusal, not an exception, and nothing is changed.</summary>
    [Fact]
    public async Task Operations_PanelRejectsThePassword_AreRefusedAsAccessDenied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var server = PluginHarness.ServerWith(FakeVirtualminPanel.AdminUser, "wrong-password", null);
        var service = new PanelService(1, PluginHarness.Domain);

        var terminate = await _harness.Plugin.TerminateAccountAsync(new PanelTerminateContext(server, service, "r"), CancellationToken.None);
        var create = await _harness.Plugin.CreateAccountAsync(_harness.Create() with { Server = server }, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, terminate.Outcome);
        Assert.Equal(PanelRefusalReason.AccessDenied, terminate.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, create.Reason);
        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>A panel that cannot be reached makes an operation throw, because the host must treat it as unfinished and retry.</summary>
    [Fact]
    public async Task Operations_PanelOffline_ThrowSoTheHostRetries()
    {
        _harness.Panel.Offline = true;

        await Assert.ThrowsAsync<HttpRequestException>(() => _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(() => _harness.Plugin.TerminateAccountAsync(
            new PanelTerminateContext(_harness.Server, new PanelService(1, PluginHarness.Domain), "r"), CancellationToken.None));
    }

    /// <summary>An address that answers something other than the remote API makes an operation throw, without the body in the message.</summary>
    [Fact]
    public async Task Operations_AddressThatIsNotThePanel_ThrowWithoutTheBody()
    {
        _harness.Panel.ForcedStatus = HttpStatusCode.OK;
        _harness.Panel.ForcedBody = "<html>sign in, exampleuser</html>";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(() => _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None));

        Assert.DoesNotContain("exampleuser", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>A cancelled call throws the cancellation, which the host treats like any unfinished call.</summary>
    [Fact]
    public async Task Operations_CancelledCall_ThrowsCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _harness.Plugin.GetUsageAsync(_harness.Account(), cancelled.Token));
    }
}
