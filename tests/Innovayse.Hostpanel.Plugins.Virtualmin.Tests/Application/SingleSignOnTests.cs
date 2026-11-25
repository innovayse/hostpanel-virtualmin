using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// Single sign on: the panel's <c>create-login-link</c> program makes the link, and the plugin passes on only a link
/// that leads to the panel it reached itself.
/// </summary>
public sealed class SingleSignOnTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds the sign-on context of an account of the default server.</summary>
    /// <param name="domain">The account's domain name.</param>
    /// <returns>The context.</returns>
    private PanelSsoContext Context(string domain = PluginHarness.Domain)
    {
        var account = _harness.Account(domain);
        return new PanelSsoContext(account.Server, account.Service, "203.0.113.5");
    }

    /// <summary>For an existing account the panel's link to itself is returned.</summary>
    [Fact]
    public async Task CreateSsoLink_ExistingAccount_ReturnsThePanelsLink()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("https://panel.example.test:10000/session_login.cgi?login=example.test&once=1", result.Url);
        Assert.Equal(1, _harness.Panel.CallsTo("create-login-link"));
    }

    /// <summary>The call names the account's domain and carries no password.</summary>
    [Fact]
    public async Task CreateSsoLink_ExistingAccount_AsksForTheDomainsLink()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        var call = Assert.Single(_harness.Panel.Requests, request => request.Program == "create-login-link");
        Assert.Equal(PluginHarness.Domain, call.Form["domain"]);
        Assert.False(call.Form.ContainsKey("pass"));
    }

    /// <summary>A path the panel prints on its own is joined to the panel's address.</summary>
    [Fact]
    public async Task CreateSsoLink_PanelPrintsAPath_JoinsItToThePanelAddress()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.LoginLinkOutput = "/session_login.cgi?once=abc\n";

        var result = await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        Assert.Equal("https://panel.example.test:10000/session_login.cgi?once=abc", result.Url);
    }

    /// <summary>
    /// A deep link target is ignored: the landing link is returned, the same as with no target, and the panel is asked
    /// the same question. The panel's one time link is never extended with a path.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_TargetPathGiven_ReturnsTheLandingLinkUnchanged()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        var context = Context() with { TargetPath = "/mail/index.cgi" };

        var result = await _harness.Plugin.CreateSsoLinkAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("https://panel.example.test:10000/session_login.cgi?login=example.test&once=1", result.Url);
        var call = Assert.Single(_harness.Panel.Requests, request => request.Program == "create-login-link");
        Assert.DoesNotContain(call.Form, field => field.Value.Contains("/mail/index.cgi", StringComparison.Ordinal));
    }

    /// <summary>A link to another host is never passed on to a client.</summary>
    /// <param name="printed">What the panel prints.</param>
    [Theory]
    [InlineData("https://evil.example.org/session_login.cgi?once=abc\n")]
    [InlineData("http://panel.example.test:10000/session_login.cgi\n")]
    [InlineData("https://panel.example.test:9999/session_login.cgi\n")]
    [InlineData("https://user:pass@panel.example.test:10000/x\n")]
    [InlineData("//evil.example.org/x\n")]
    [InlineData("no link here\n")]
    [InlineData("")]
    public async Task CreateSsoLink_PanelPrintsNoLinkToItself_IsRefused(string printed)
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.LoginLinkOutput = printed;

        var result = await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Null(result.Url);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>An unknown account is not found, and no link is asked for.</summary>
    [Fact]
    public async Task CreateSsoLink_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.CreateSsoLinkAsync(Context("none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("create-login-link"));
    }

    /// <summary>A reference that is not a domain name is refused as one, and nothing is sent.</summary>
    [Fact]
    public async Task CreateSsoLink_ReferenceIsNotADomain_IsRefusedWithoutACall()
    {
        var result = await _harness.Plugin.CreateSsoLinkAsync(Context("not a domain"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.DomainInvalid, result.Reason);
        Assert.Empty(_harness.Panel.Requests);
    }

    /// <summary>
    /// A Virtualmin without the program answers the unknown program sentence: the plugin says the operation is not
    /// supported, so the host shows the login address instead of a generic refusal.
    /// </summary>
    [Fact]
    public async Task CreateSsoLink_PanelHasNoLoginLinkProgram_IsNotSupported()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        _harness.Panel.LoginLinkProgramMissing = true;

        var result = await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotSupported, result.Outcome);
        Assert.Null(result.Url);
    }

    /// <summary>The link is a secret of a kind: it is never written to the plugin's log.</summary>
    [Fact]
    public async Task CreateSsoLink_ExistingAccount_KeepsTheLinkOutOfTheLog()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.CreateSsoLinkAsync(Context(), CancellationToken.None);

        Assert.DoesNotContain(_harness.Logs.Lines, line => line.Contains("session_login", StringComparison.Ordinal));
        Assert.NotNull(result.Url);
    }
}
