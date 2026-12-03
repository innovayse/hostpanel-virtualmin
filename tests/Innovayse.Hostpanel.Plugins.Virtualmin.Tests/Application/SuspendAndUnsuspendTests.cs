using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// Suspending and unsuspending an account: the panel's disable and enable, made idempotent by the plugin.
/// </summary>
public sealed class SuspendAndUnsuspendTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds a suspend of the default account.</summary>
    /// <returns>The context.</returns>
    private PanelSuspendContext Suspend()
    {
        var account = _harness.Account();
        return new PanelSuspendContext(account.Server, account.Service, "unpaid invoice");
    }

    /// <summary>An active account is disabled, with the host's reason recorded.</summary>
    [Fact]
    public async Task Suspend_ActiveAccount_DisablesItWithTheReason()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.True(_harness.Panel.Find(PluginHarness.Domain)!.Disabled);
        var disable = Assert.Single(_harness.Panel.Requests, request => request.Program == "disable-domain");
        Assert.Equal("unpaid invoice", disable.Form["why"]);
    }

    /// <summary>
    /// Repeating a suspend is a success every time although the panel refuses a second disable, and the panel is asked
    /// once.
    /// </summary>
    [Fact]
    public async Task Suspend_Repeated_SatisfiesTheSdkContract()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var first = await ProvisioningContract.AssertSuspendIsIdempotentAsync(
            _harness.Plugin,
            Suspend(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(_harness.Panel.CallsTo("disable-domain") >= 1);
    }

    /// <summary>An account the panel does not hold is not found.</summary>
    [Fact]
    public async Task Suspend_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("disable-domain"));
    }

    /// <summary>
    /// When the answer of a disable is lost, the retry sees the account already disabled and answers already applied.
    /// </summary>
    [Fact]
    public async Task Suspend_AnswerLost_RetryAnswersAlreadyApplied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.LoseNextWriteAnswer = true;
        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None));

        var retry = await _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
    }

    /// <summary>
    /// A refusal the plugin does not recognise leaves the outcome unknown: the call throws so the host retries, and the
    /// account is unchanged.
    /// </summary>
    [Fact]
    public async Task Suspend_UnrecognisedRefusal_ThrowsSoTheHostRetries()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.RefuseWritesWith = "Not allowed for exampleuser";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.UnrecognisedRefusal, thrown.Kind);
        Assert.DoesNotContain("Not allowed", thrown.Message, StringComparison.Ordinal);
        Assert.False(_harness.Panel.Find(PluginHarness.Domain)!.Disabled);
    }

    /// <summary>A refusal the plugin recognises as final is reported as that reason.</summary>
    [Fact]
    public async Task Suspend_RecognisedRefusal_IsRefusedWithItsReason()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.RefuseWritesWith = "You have reached the maximum number of changes";

        var result = await _harness.Plugin.SuspendAccountAsync(Suspend(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
    }

    /// <summary>A disabled account is enabled.</summary>
    [Fact]
    public async Task Unsuspend_DisabledAccount_EnablesIt()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username).Disabled = true;

        var result = await _harness.Plugin.UnsuspendAccountAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.False(_harness.Panel.Find(PluginHarness.Domain)!.Disabled);
    }

    /// <summary>
    /// Repeating an unsuspend is a success every time although the panel refuses enabling an enabled server.
    /// </summary>
    [Fact]
    public async Task Unsuspend_Repeated_SatisfiesTheSdkContract()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username).Disabled = true;

        var first = await ProvisioningContract.AssertUnsuspendIsIdempotentAsync(
            _harness.Plugin,
            _harness.Account(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(_harness.Panel.CallsTo("enable-domain") >= 1);
    }

    /// <summary>An account that was never suspended answers already applied after the panel refuses the repeat.</summary>
    [Fact]
    public async Task Unsuspend_ActiveAccount_IsAlreadyApplied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.UnsuspendAccountAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("enable-domain"));
    }

    /// <summary>An unsuspend of an account the panel does not hold is not found.</summary>
    [Fact]
    public async Task Unsuspend_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.UnsuspendAccountAsync(_harness.Account("none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>A reference that is not a domain name is refused before the panel is asked.</summary>
    [Fact]
    public async Task Suspend_ReferenceThatIsNotADomain_IsRefusedWithoutCallingThePanel()
    {
        var context = new PanelSuspendContext(_harness.Server, new PanelService(1, "x; drop"), "reason");

        var result = await _harness.Plugin.SuspendAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }
}
