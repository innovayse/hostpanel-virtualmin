using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Listing the plans the panel offers as packages.</summary>
public sealed class ListPackagesTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>The SDK's own check of a package listing passes for the panel's default plans.</summary>
    [Fact]
    public async Task ListPackages_DefaultPlans_SatisfiesTheSdkContract()
    {
        var packages = await ProvisioningContract.AssertPackagesAreWellFormedAsync(
            _harness.Plugin,
            _harness.Server,
            CancellationToken.None);

        Assert.Equal(new[] { "Basic", "Pro" }, packages.Select(package => package.Name).ToArray());
    }

    /// <summary>The limits a plan states are reported, and the ones it does not state are absent.</summary>
    [Fact]
    public async Task ListPackages_PlanWithLimits_ReportsThemInBytesAndCounts()
    {
        _harness.Panel.PlanLimits["Basic"] = new Dictionary<string, string>
        {
            ["server_block_quota"] = "1048576",
            ["maximum_mailbox"] = "25",
            ["maximum_dbs"] = "5",
            ["maximum_doms"] = "Unlimited",
        };

        var result = await _harness.Plugin.ListPackagesAsync(
            new PanelListPackagesContext(_harness.Server),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        var basic = result.Value.Single(package => package.Name == "Basic");
        Assert.Equal(1073741824L, basic.DiskLimitBytes);
        Assert.Equal(25, basic.MailboxesLimit);
        Assert.Equal(5, basic.DatabasesLimit);
        Assert.Null(basic.DomainsLimit);
        Assert.Null(basic.BandwidthLimitBytes);
        Assert.Null(basic.InodesLimit);
        var pro = result.Value.Single(package => package.Name == "Pro");
        Assert.Null(pro.DiskLimitBytes);
    }

    /// <summary>A panel with no plans lists an empty list, which is a success and not an absent operation.</summary>
    [Fact]
    public async Task ListPackages_NoPlans_ListsNothing()
    {
        _harness.Panel.Plans.Clear();

        var result = await _harness.Plugin.ListPackagesAsync(
            new PanelListPackagesContext(_harness.Server),
            CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    /// <summary>A plan name the panel lists twice is listed once, because package names are unique.</summary>
    [Fact]
    public async Task ListPackages_PlanListedTwice_IsListedOnce()
    {
        _harness.Panel.Plans.Add("Basic");

        var result = await _harness.Plugin.ListPackagesAsync(
            new PanelListPackagesContext(_harness.Server),
            CancellationToken.None);

        Assert.NotNull(result.Value);
        Assert.Equal(new[] { "Basic", "Pro" }, result.Value.Select(package => package.Name).ToArray());
    }

    /// <summary>The listing only reads: it asks the plan listing and nothing else.</summary>
    [Fact]
    public async Task ListPackages_AnyPanel_OnlyListsThePlans()
    {
        await _harness.Plugin.ListPackagesAsync(new PanelListPackagesContext(_harness.Server), CancellationToken.None);

        Assert.All(_harness.Panel.Requests, request => Assert.Equal("list-plans", request.Program));
    }
}
