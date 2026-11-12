using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Moving an account to another package: the panel's plan change with the plan's limits applied.</summary>
public sealed class ChangePackageTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>Builds a package change of the default account.</summary>
    /// <param name="package">The package name.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <returns>The context.</returns>
    private PanelChangePackageContext Change(string package, string domain = PluginHarness.Domain)
    {
        var account = _harness.Account(domain);
        return new PanelChangePackageContext(account.Server, account.Service, new PanelPackage(package));
    }

    /// <summary>An account on one plan is moved to another, and the call applies the new plan's limits.</summary>
    [Fact]
    public async Task ChangePackage_ToAnotherPlan_MovesTheAccount()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var result = await _harness.Plugin.ChangePackageAsync(Change("Pro"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("Pro", _harness.Panel.Find(PluginHarness.Domain)!.Plan);
        var modify = Assert.Single(_harness.Panel.Requests, request => request.Program == "modify-domain");
        Assert.Equal("Pro", modify.Form["apply-plan"]);
    }

    /// <summary>Repeating a package change is a success every time and the panel is changed once.</summary>
    [Fact]
    public async Task ChangePackage_Repeated_SatisfiesTheSdkContract()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var first = await ProvisioningContract.AssertChangePackageIsIdempotentAsync(
            _harness.Plugin,
            Change("Pro"),
            3,
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, first.Outcome);
        Assert.Equal(1, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>
    /// An account already on the package, with the package named in another case, is already applied without a change.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AlreadyOnThePackage_IsAlreadyApplied()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Pro");

        var result = await _harness.Plugin.ChangePackageAsync(Change("pro"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>A package the panel does not have is refused as unknown and the account keeps its plan.</summary>
    [Fact]
    public async Task ChangePackage_UnknownPackage_IsRefusedAsPackageUnknown()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var result = await _harness.Plugin.ChangePackageAsync(Change("Gold"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal("Basic", _harness.Panel.Find(PluginHarness.Domain)!.Plan);
    }

    /// <summary>An account the panel does not hold is not found when the package is known.</summary>
    [Fact]
    public async Task ChangePackage_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.ChangePackageAsync(Change("Pro", "none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
    }

    /// <summary>
    /// Two plans that differ only in case are told apart: a package that equals one exactly moves the account to that
    /// plan, even though the other plan would also fit when case is ignored.
    /// </summary>
    [Fact]
    public async Task ChangePackage_PlansDifferingOnlyInCase_MovesToTheExactSpelling()
    {
        _harness.Panel.Plans.Add("pro");
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Pro");

        var result = await _harness.Plugin.ChangePackageAsync(Change("pro"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("pro", _harness.Panel.Find(PluginHarness.Domain)!.Plan);
    }

    /// <summary>
    /// A package that fits several plans only when case is ignored is not guessed at: it is refused as unknown and the
    /// account keeps its plan.
    /// </summary>
    [Fact]
    public async Task ChangePackage_PackageFittingSeveralPlansIgnoringCase_IsRefusedAsPackageUnknown()
    {
        _harness.Panel.Plans.Add("pro");
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Basic");

        var result = await _harness.Plugin.ChangePackageAsync(Change("PRO"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal("Basic", _harness.Panel.Find(PluginHarness.Domain)!.Plan);
    }

    /// <summary>
    /// An account already on a plan the panel no longer lists is a success: the plan list is not even read.
    /// </summary>
    [Fact]
    public async Task ChangePackage_AlreadyOnAPlanThePanelNoLongerLists_IsAlreadyAppliedWithoutReadingPlans()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username, "Retired");

        var result = await _harness.Plugin.ChangePackageAsync(Change("Retired"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("list-plans"));
        Assert.Equal(0, _harness.Panel.CallsTo("modify-domain"));
    }

    /// <summary>An account the panel does not hold is not found before the plan list is read.</summary>
    [Fact]
    public async Task ChangePackage_UnknownAccount_IsNotFoundWithoutReadingPlans()
    {
        var result = await _harness.Plugin.ChangePackageAsync(Change("Gold", "none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _harness.Panel.CallsTo("list-plans"));
    }

    /// <summary>The SDK's unknown-account check passes for every operation that takes an account.</summary>
    [Fact]
    public async Task Operations_UnknownAccount_SatisfyTheSdkContract()
    {
        await ProvisioningContract.AssertUnknownAccountIsNotFoundAsync(
            _harness.Plugin,
            _harness.Account("none.test"),
            new PanelPackage("Pro"),
            CancellationToken.None);
    }
}
