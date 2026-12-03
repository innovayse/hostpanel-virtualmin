using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// The per product choices of a create and a package change: quotas set over the plan's, and the certificate request.
/// </summary>
public sealed class ProductOptionsTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds a create that carries product options.</summary>
    /// <param name="options">The options the host stored.</param>
    /// <returns>The context.</returns>
    private PanelCreateAccountContext CreateWith(Dictionary<string, string> options)
    {
        return _harness.Create() with { ProductOptions = options };
    }

    /// <summary>Builds a package change that carries product options.</summary>
    /// <param name="package">The package name.</param>
    /// <param name="options">The options the host stored.</param>
    /// <returns>The context.</returns>
    private PanelChangePackageContext ChangeWith(string package, Dictionary<string, string> options)
    {
        var account = _harness.Account();
        return new PanelChangePackageContext(account.Server, account.Service, new PanelPackage(package))
        {
            ProductOptions = options,
        };
    }

    /// <summary>A create with a disk and a traffic quota sets both on the new account, in blocks and in bytes.</summary>
    [Fact]
    public async Task CreateAccount_WithQuotas_SetsThemOverThePlan()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            CreateWith(new() { ["diskQuotaMb"] = "2", ["bandwidthMb"] = "3" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var account = _harness.Panel.Find(PluginHarness.Domain)!;
        Assert.Equal(2048, account.QuotaBlocks);
        Assert.Equal(3 * 1024 * 1024, account.BandwidthLimit);
    }

    /// <summary>A create without options sends no quota call.</summary>
    [Fact]
    public async Task CreateAccount_WithoutOptions_SendsNoLimitCall()
    {
        await _harness.Plugin.CreateAccountAsync(_harness.Create(), CancellationToken.None);

        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
        Assert.Equal(0, _harness.Panel.CallsTo("generate-letsencrypt-cert"));
    }

    /// <summary>A repeat of a create whose quota call was cut off finishes the quotas and answers already applied.</summary>
    [Fact]
    public async Task CreateAccount_RepeatedAfterTheQuotaCallWasLost_FinishesTheQuotas()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.CreateAccountAsync(
            CreateWith(new() { ["diskQuotaMb"] = "5" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(5120, _harness.Panel.Find(PluginHarness.Domain)!.QuotaBlocks);
    }

    /// <summary>A repeat whose account already has the quotas sends nothing more.</summary>
    [Fact]
    public async Task CreateAccount_RepeatedWithQuotasAlreadySet_SendsNoLimitCall()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username).QuotaBlocks = 1024;

        await _harness.Plugin.CreateAccountAsync(CreateWith(new() { ["diskQuotaMb"] = "1" }), CancellationToken.None);

        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>The certificate is requested for the new domain, with renewal and the reachability check.</summary>
    [Fact]
    public async Task CreateAccount_WithLetsEncrypt_RequestsTheCertificate()
    {
        await _harness.Plugin.CreateAccountAsync(CreateWith(new() { ["letsEncrypt"] = "true" }), CancellationToken.None);

        Assert.Equal(PluginHarness.Domain, Assert.Single(_harness.Panel.CertificateRequests));
        var request = Assert.Single(_harness.Panel.Requests, found => found.Program == "generate-letsencrypt-cert");
        Assert.True(request.Form.ContainsKey("renew"));
        Assert.True(request.Form.ContainsKey("check-first"));
    }

    /// <summary>A domain the panel cannot reach yet does not undo the created account.</summary>
    [Fact]
    public async Task CreateAccount_CertificateRefused_StillCreatesTheAccount()
    {
        _harness.Panel.RefuseCertificates = true;

        var result = await _harness.Plugin.CreateAccountAsync(
            CreateWith(new() { ["letsEncrypt"] = "true" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(_harness.Panel.Find(PluginHarness.Domain));
    }

    /// <summary>An option that is not usable is refused before the panel is touched.</summary>
    /// <param name="key">The option name.</param>
    /// <param name="value">The unusable value.</param>
    [Theory]
    [InlineData("diskQuotaMb", "0")]
    [InlineData("diskQuotaMb", "-5")]
    [InlineData("diskQuotaMb", "ten")]
    [InlineData("bandwidthMb", "99999999999")]
    [InlineData("letsEncrypt", "maybe")]
    public async Task CreateAccount_UnusableOption_IsRefusedWithoutAnyCall(string key, string value)
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            CreateWith(new() { [key] = value }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Equal(0, _harness.Panel.CallsTo("create-domain"));
    }

    /// <summary>An option the plugin does not know is ignored.</summary>
    [Fact]
    public async Task CreateAccount_UnknownOption_IsIgnored()
    {
        var result = await _harness.Plugin.CreateAccountAsync(
            CreateWith(new() { ["somethingElse"] = "x" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
    }

    /// <summary>A package change puts the product's quotas back over the new plan, which resets them.</summary>
    [Fact]
    public async Task ChangePackage_WithQuotas_AppliesThemAfterThePlan()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var result = await _harness.Plugin.ChangePackageAsync(
            ChangeWith("Pro", new() { ["diskQuotaMb"] = "4" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var account = _harness.Panel.Find(PluginHarness.Domain)!;
        Assert.Equal("Pro", account.Plan);
        Assert.Equal(4096, account.QuotaBlocks);
    }

    /// <summary>An account already on the plan gets only the quotas it lacks, and a repeat is already applied.</summary>
    [Fact]
    public async Task ChangePackage_AlreadyOnThePlan_AppliesOnlyMissingQuotas()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Pro");
        var change = ChangeWith("Pro", new() { ["bandwidthMb"] = "1" });

        var first = await _harness.Plugin.ChangePackageAsync(change, CancellationToken.None);
        var second = await _harness.Plugin.ChangePackageAsync(change, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(PanelOperationOutcome.AlreadyApplied, second.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>An unusable option on a package change is refused and the plan is not touched.</summary>
    [Fact]
    public async Task ChangePackage_UnusableOption_IsRefusedWithoutAnyCall()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var result = await _harness.Plugin.ChangePackageAsync(
            ChangeWith("Pro", new() { ["diskQuotaMb"] = "x" }),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }
}
