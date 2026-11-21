using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>Reading the disk and traffic figures of an account.</summary>
public sealed class GetUsageTests
{
    /// <summary>The real plugin over the fake panel.</summary>
    private readonly PluginHarness _harness = new();

    /// <summary>
    /// The disk limit is converted from 1 KB blocks to bytes, the other figures are already in bytes, and the read time
    /// comes from the clock.
    /// </summary>
    [Fact]
    public async Task GetUsage_AccountWithQuotas_ReturnsBytesAndTheReadTime()
    {
        var account = _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        account.QuotaBlocks = 1048576;
        account.QuotaUsedBytes = 2097152;
        account.BandwidthLimit = 5_000_000;
        account.BandwidthUsage = 1234;

        var result = await _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.NotNull(result.Usage);
        Assert.Equal(1073741824L, result.Usage.DiskLimitBytes);
        Assert.Equal(2097152L, result.Usage.DiskUsedBytes);
        Assert.Equal(5_000_000L, result.Usage.BandwidthLimitBytes);
        Assert.Equal(1234L, result.Usage.BandwidthUsedBytes);
        Assert.Equal(PluginHarness.Now, result.Usage.ReadAt);
    }

    /// <summary>
    /// The mailbox, database and domain limits are reported; the counts in use and the inode figures are not in the
    /// listing, so they stay absent.
    /// </summary>
    [Fact]
    public async Task GetUsage_AccountWithCountLimits_ReportsTheLimitsOnly()
    {
        var account = _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        account.MailboxesLimit = 25;
        account.DatabasesLimit = 5;
        account.DomainsLimit = 10;

        var result = await _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Equal(25, result.Usage.MailboxesLimit);
        Assert.Equal(5, result.Usage.DatabasesLimit);
        Assert.Equal(10, result.Usage.DomainsLimit);
        Assert.Null(result.Usage.MailboxesUsed);
        Assert.Null(result.Usage.DatabasesUsed);
        Assert.Null(result.Usage.DomainsUsed);
        Assert.Null(result.Usage.InodesUsed);
        Assert.Null(result.Usage.InodesLimit);
    }

    /// <summary>An account with unlimited counts reports no count limits.</summary>
    [Fact]
    public async Task GetUsage_AccountWithUnlimitedCounts_HasNoCountLimits()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        var result = await _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.MailboxesLimit);
        Assert.Null(result.Usage.DatabasesLimit);
        Assert.Null(result.Usage.DomainsLimit);
    }

    /// <summary>An account with no quotas reports no limits and keeps its usage.</summary>
    [Fact]
    public async Task GetUsage_UnlimitedAccount_HasNoLimits()
    {
        var account = _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);
        account.QuotaUsedBytes = 10240;

        var result = await _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);

        Assert.NotNull(result.Usage);
        Assert.Null(result.Usage.DiskLimitBytes);
        Assert.Null(result.Usage.BandwidthLimitBytes);
        Assert.Equal(10240L, result.Usage.DiskUsedBytes);
    }

    /// <summary>An account the panel does not hold is not found.</summary>
    [Fact]
    public async Task GetUsage_UnknownAccount_IsNotFound()
    {
        var result = await _harness.Plugin.GetUsageAsync(_harness.Account("none.test"), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.NotFound, result.Outcome);
        Assert.Null(result.Usage);
    }

    /// <summary>Reading usage changes nothing on the panel: it only lists.</summary>
    [Fact]
    public async Task GetUsage_ExistingAccount_OnlyListsTheDomain()
    {
        _harness.Panel.AddAccount(PluginHarness.Domain, PluginHarness.Username);

        await _harness.Plugin.GetUsageAsync(_harness.Account(), CancellationToken.None);

        Assert.All(_harness.Panel.Requests, request => Assert.Equal("list-domains", request.Program));
    }
}
