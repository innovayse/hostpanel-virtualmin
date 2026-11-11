using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Setting the owner's password of an account.</summary>
public sealed class ChangePasswordTests
{
    /// <summary>A password the fake panel accepts; a synthetic value.</summary>
    private const string NewPassword = "N3w-secret-pass";

    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>The panel is given the new password for the account.</summary>
    [Fact]
    public async Task ChangePassword_ExistingAccount_SetsThePassword()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.ChangePasswordAsync(Change(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(NewPassword, _harness.Panel.Find(PluginHarness.Domain)!.Password);
    }

    /// <summary>
    /// Repeating the same change keeps answering a success, because a panel never reveals a stored password.
    /// </summary>
    [Fact]
    public async Task ChangePassword_Repeated_SatisfiesTheSdkContract()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var first = await ProvisioningContract.AssertChangePasswordIsIdempotentAsync(
            _harness.Plugin,
            Change(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
    }

    /// <summary>An account the panel does not hold is not found.</summary>
    [Fact]
    public async Task ChangePassword_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.ChangePasswordAsync(Change(domain: "none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// A password the panel's policy rejects is refused with the password reason and the old one stays.
    /// </summary>
    [Fact]
    public async Task ChangePassword_WeakPassword_IsRefusedAsPasswordRejected()
    {
        var account = _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var before = account.Password;

        var result = await _harness.Plugin.ChangePasswordAsync(Change("abc"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal(before, account.Password);
    }

    /// <summary>
    /// An empty password is refused for an account that exists, and nothing is changed: the account is only read.
    /// </summary>
    [Fact]
    public async Task ChangePassword_EmptyPassword_IsRefusedWithoutChangingThePanel()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.ChangePasswordAsync(Change(string.Empty), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>
    /// The account is looked up before the password is judged: an unusable password for an account the panel does not
    /// hold is not found, not a password refusal.
    /// </summary>
    [Fact]
    public async Task ChangePassword_EmptyPasswordForUnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.ChangePasswordAsync(
            Change(string.Empty, "none.test"),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>
    /// A password with a line break is refused before it is sent, because the remote API would split it into
    /// arguments.
    /// </summary>
    [Fact]
    public async Task ChangePassword_PasswordWithALineBreak_IsRefusedWithoutChangingThePanel()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.ChangePasswordAsync(
            Change("good-pass\n--domain other.test"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>
    /// Neither the new password nor the panel password appears in a log line, and the context prints the password
    /// masked.
    /// </summary>
    [Fact]
    public async Task ChangePassword_Secrets_NeverReachTheLogOrThePrintedForm()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.RefuseWritesWith = "Cannot set the password " + NewPassword;
        var context = Change();

        var result = await _harness.Plugin.ChangePasswordAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.DoesNotContain(
            _harness.Logs.Lines,
            line => line.Contains(NewPassword, StringComparison.Ordinal));
        Assert.DoesNotContain(
            _harness.Logs.Lines,
            line => line.Contains(FakeVirtualminPanel.AdminPassword, StringComparison.Ordinal));
        ProvisioningContract.AssertHidesSecrets(context, NewPassword, FakeVirtualminPanel.AdminPassword);
        ProvisioningContract.AssertHidesSecrets(result, NewPassword, FakeVirtualminPanel.AdminPassword);
    }

    /// <summary>Builds a password change of an account.</summary>
    /// <param name="password">The new password.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <returns>The context.</returns>
    private PanelChangePasswordContext Change(string password = NewPassword, string domain = PluginHarness.Domain)
    {
        var account = _harness.Account(domain);
        return new PanelChangePasswordContext(account.Server, account.Service, password);
    }
}
