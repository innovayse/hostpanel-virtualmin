using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// Creating an account through the plugin: what is sent, what is answered, and that a repeat is safe.
/// </summary>
public sealed class CreateAccountTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// A new account is created on the named plan; the domain is the reference and the panel's login address is
    /// returned.
    /// </summary>
    [Fact]
    public async Task CreateAccount_NewAccount_CreatesItAndAnswersTheDomainAsReference()
    {
        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(PluginHarness.Domain, result.ProvisioningRef);
        Assert.Equal("https://panel.example.test:10000/", result.ControlPanelUrl);
        Assert.Null(result.Reason);
        var account = Assert.Single(_harness.Panel.Accounts);
        Assert.Equal(PluginHarness.Username, account.Username);
        Assert.Equal("Basic", account.Plan);
    }

    /// <summary>
    /// The create call carries the owner, the plan, the plan's limits and default features, and the client's e-mail
    /// address and name.
    /// </summary>
    [Fact]
    public async Task CreateAccount_ValidInput_SendsTheOwnerThePlanAndTheClientDetails()
    {
        await _harness.Plugin.CreateAccountAsync(_harness.Create(domain: "Example.TEST"), CancellationToken.None);

        var form = Assert.Single(_harness.Panel.Requests, request => request.Program == "create-domain").Form;
        Assert.Equal("example.test", form["domain"]);
        Assert.Equal(PluginHarness.Username, form["user"]);
        Assert.Equal(PluginHarness.Password, form["pass"]);
        Assert.Equal("Basic", form["plan"]);
        Assert.Equal("owner@example.test", form["email"]);
        Assert.Equal("Example Owner", form["desc"]);
        Assert.Contains("limits-from-plan", form.Keys);
        Assert.Contains("default-features", form.Keys);
    }

    /// <summary>
    /// The SDK's own idempotency check passes: the first call creates, every repeat answers already applied with the
    /// same reference.
    /// </summary>
    [Fact]
    public async Task CreateAccount_Repeated_SatisfiesTheSdkContract()
    {
        var first = await ProvisioningContract.AssertCreateIsIdempotentAsync(
            _harness.Plugin,
            _harness.Create(),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("create-domain"));
    }

    /// <summary>
    /// When the panel made the account but the answer was lost, the call fails, and the host's retry finds the account
    /// instead of creating it again.
    /// </summary>
    [Fact]
    public async Task CreateAccount_AnswerLost_RetryFindsTheAccount()
    {
        _harness.Panel.LoseNextWriteAnswer = true;
        await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None));

        var retry = await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Equal(PluginHarness.Domain, retry.ProvisioningRef);
        Assert.Equal(PluginHarness.Domain, retry.ExistingDomain);
        Assert.Equal(1, _harness.Panel.CallsTo("create-domain"));
    }

    /// <summary>
    /// A reseller is refused with the other reason and the panel is not asked at all, so no user account is created in
    /// its place.
    /// </summary>
    [Fact]
    public async Task CreateAccount_ResellerLevel_IsRefusedWithoutAnyPanelCall()
    {
        var context = _harness.Create() with { Level = PanelAccountLevel.Reseller };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
        Assert.Empty(_harness.Panel.Accounts);
    }

    /// <summary>The user level and no level both create the ordinary account.</summary>
    /// <param name="level">The level of the create, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(PanelAccountLevel.User)]
    public async Task CreateAccount_UserLevelOrNone_CreatesTheAccount(PanelAccountLevel? level)
    {
        var context = _harness.Create() with { Level = level };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Single(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A user name that already owns the requested domain is the host's own earlier attempt: already applied, with that
    /// domain, and nothing is created.
    /// </summary>
    [Fact]
    public async Task CreateAccount_UserNameAlreadyOwnsTheRequestedDomain_AnswersAlreadyApplied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(PluginHarness.Domain, result.ProvisioningRef);
        Assert.Equal(PluginHarness.Domain, result.ExistingDomain);
        Assert.Equal(0, _harness.Panel.CallsTo("create-domain"));
    }

    /// <summary>
    /// A user name that already owns another domain belongs to a different account, so the create is refused as a user
    /// name problem and nothing is created or changed.
    /// </summary>
    [Fact]
    public async Task CreateAccount_UserNameOwnsAnotherDomain_IsRefusedAsUsernameInvalid()
    {
        _harness.Panel.AddAccount("other.test", PluginHarness.Username);

        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.UsernameInvalid, result.Reason);
        Assert.Null(result.ProvisioningRef);
        Assert.Equal(0, _harness.Panel.CallsTo("create-domain"));
        Assert.Equal("other.test", Assert.Single(_harness.Panel.Accounts).Domain);
    }

    /// <summary>A package name in another case is sent as the panel spells it.</summary>
    [Fact]
    public async Task CreateAccount_PackageNameInAnotherCase_UsesThePanelsSpelling()
    {
        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(package: "pro"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("Pro", Assert.Single(_harness.Panel.Accounts).Plan);
    }

    /// <summary>
    /// Two plans that differ only in case are told apart: a package that equals one of them exactly gets that plan,
    /// never the other.
    /// </summary>
    [Fact]
    public async Task CreateAccount_PlansDifferingOnlyInCase_UsesTheExactSpelling()
    {
        _harness.Panel.Plans.Add("pro");

        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(package: "pro"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("pro", Assert.Single(_harness.Panel.Accounts).Plan);
    }

    /// <summary>
    /// A package that matches several plans only when case is ignored is not guessed at: it is refused as unknown and
    /// nothing is created.
    /// </summary>
    [Fact]
    public async Task CreateAccount_PackageFittingSeveralPlansIgnoringCase_IsRefusedAsPackageUnknown()
    {
        _harness.Panel.Plans.Add("pro");

        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(package: "PRO"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(_harness.Panel.Accounts);
    }

    /// <summary>A package the panel does not have is refused with the package reason, and nothing is created.</summary>
    [Fact]
    public async Task CreateAccount_UnknownPackage_IsRefusedAsPackageUnknown()
    {
        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(package: "Gold"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Null(result.ProvisioningRef);
        Assert.Equal(0, _harness.Panel.CallsTo("create-domain"));
    }

    /// <summary>
    /// A malformed user name, domain or an empty password is refused before the panel is asked anything.
    /// </summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="username">The user name.</param>
    /// <param name="password">The password.</param>
    /// <param name="reason">The reason expected.</param>
    [Theory]
    [InlineData("example.test", "Bad User", "S3cret-pass-1", PanelRefusalReason.UsernameInvalid)]
    [InlineData("not a domain", "exampleuser", "S3cret-pass-1", PanelRefusalReason.DomainInvalid)]
    [InlineData("example.test", "exampleuser", "", PanelRefusalReason.PasswordRejected)]
    public async Task CreateAccount_MalformedInput_IsRefusedWithoutCallingThePanel(
        string domain,
        string username,
        string password,
        PanelRefusalReason reason)
    {
        var context = _harness.Create(domain, username, "Basic", password);

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(reason, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>A password the panel's policy rejects is refused with the password reason.</summary>
    [Fact]
    public async Task CreateAccount_PasswordRejectedByThePanel_IsRefusedAsPasswordRejected()
    {
        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(password: "abc"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A domain that another owner already holds is refused with the domain reason, and the other account is
    /// untouched.
    /// </summary>
    [Fact]
    public async Task CreateAccount_DomainHeldByAnotherOwner_IsRefusedAsDomainInvalid()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, "someoneelse");

        var result = await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Equal("someoneelse", Assert.Single(_harness.Panel.Accounts).Username);
    }

    /// <summary>
    /// A panel refusal the plugin does not recognise is an unknown outcome: the create throws, so the host retries, and
    /// the panel's text is not in the message.
    /// </summary>
    [Fact]
    public async Task CreateAccount_UnrecognisedRefusal_ThrowsSoTheHostRetries()
    {
        _harness.Panel.RefuseWritesWith = "Disk exploded for exampleuser";

        var thrown = await Assert.ThrowsAsync<VirtualminPanelException>(
            () => _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None));

        Assert.Equal(VirtualminFailureKind.UnrecognisedRefusal, thrown.Kind);
        Assert.DoesNotContain("exploded", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(_harness.Panel.Accounts);
    }

    /// <summary>
    /// A password with a line break is refused before the panel is asked, because the remote API would split it into
    /// arguments.
    /// </summary>
    [Fact]
    public async Task CreateAccount_PasswordWithALineBreak_IsRefusedWithoutCallingThePanel()
    {
        var context = _harness.Create(password: "line one\nline two");

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>
    /// An e-mail address that is clearly not one is left out of the call, and the account is still created.
    /// </summary>
    [Fact]
    public async Task CreateAccount_ClientWithAJunkEmail_CreatesWithoutIt()
    {
        var junk = new PanelClientRef("client-3", "not an address\n--pass x", "Example Owner");
        var context = _harness.Create() with { Client = junk };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var form = Assert.Single(_harness.Panel.Requests, request => request.Program == "create-domain").Form;
        Assert.DoesNotContain("email", form.Keys);
        Assert.Equal("Example Owner", form["desc"]);
    }

    /// <summary>
    /// A domain that holds a keyword the plugin looks for, such as password, is not mistaken for a password refusal
    /// when the panel echoes it.
    /// </summary>
    [Fact]
    public async Task CreateAccount_DomainThatContainsAKeywordAndExists_IsRefusedAsDomainInvalid()
    {
        _harness.Panel.AddAccount("mypassword.com", "someoneelse");
        var context = _harness.Create(domain: "mypassword.com");

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
    }

    /// <summary>A client with no e-mail address and no name creates the account without those details.</summary>
    [Fact]
    public async Task CreateAccount_ClientWithoutEmailAndName_SendsNeither()
    {
        var context = _harness.Create() with { Client = new PanelClientRef("client-2", null, null) };

        var result = await _harness.Plugin.CreateAccountAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var form = Assert.Single(_harness.Panel.Requests, request => request.Program == "create-domain").Form;
        Assert.DoesNotContain("email", form.Keys);
        Assert.DoesNotContain("desc", form.Keys);
    }
}
