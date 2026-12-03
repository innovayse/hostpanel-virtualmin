using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Terminating an account: the panel's delete, made idempotent by the plugin.</summary>
public sealed class TerminateAccountTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds a terminate of the default account.</summary>
    /// <param name="domain">The account's domain name.</param>
    /// <returns>The context.</returns>
    private PanelTerminateContext Terminate(string domain = PluginHarness.Domain)
    {
        var account = _harness.Account(domain);
        return new PanelTerminateContext(account.Server, account.Service, "cancelled by the client");
    }

    /// <summary>An existing account is deleted and the answer is a success.</summary>
    [Fact]
    public async Task Terminate_ExistingAccount_DeletesIt()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Empty(_harness.Panel.Accounts);
    }

    /// <summary>Repeating a terminate is a success every time and the panel deletes once.</summary>
    [Fact]
    public async Task Terminate_Repeated_SatisfiesTheSdkContract()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var first = await ProvisioningContract.AssertTerminateIsIdempotentAsync(
            _harness.Plugin,
            Terminate(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.True(_harness.Panel.CallsTo("delete-domain") >= 1);
    }

    /// <summary>An account that is already gone is already applied, never not found, and the refused delete is the only call that changes anything.</summary>
    [Fact]
    public async Task Terminate_AccountAlreadyGone_IsAlreadyApplied()
    {
        var result = await _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("delete-domain"));
    }

    /// <summary>
    /// When the answer of a delete is lost, the retry finds the account gone and answers already applied.
    /// </summary>
    [Fact]
    public async Task Terminate_AnswerLost_RetryAnswersAlreadyApplied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.LoseNextWriteAnswer = true;
        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None));

        var retry = await _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
    }

    /// <summary>
    /// A delete the panel refuses for a reason the plugin does not recognise, while the account stays, throws so the
    /// host retries; it is never reported as applied.
    /// </summary>
    [Fact]
    public async Task Terminate_UnrecognisedRefusalWhileTheAccountStays_Throws()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.RefuseWritesWith = "The server has dependent servers";

        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None));

        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A delete the panel refuses with a recognised final reason, while the account stays, is refused with that reason.
    /// </summary>
    [Fact]
    public async Task Terminate_RecognisedRefusalWhileTheAccountStays_IsRefused()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.RefuseWritesWith = "Cannot delete: limit of the plan";

        var result = await _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.LimitReached, result.Reason);
        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>Only the named account is deleted.</summary>
    [Fact]
    public async Task Terminate_OneOfSeveralAccounts_LeavesTheOthers()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.AddAccount("other.test", "otheruser");

        await _harness.Plugin.TerminateAccountAsync(Terminate(), CancellationToken.None);

        Assert.Equal("other.test", Assert.Single(_harness.Panel.Accounts).Domain);
    }
}
