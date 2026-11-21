using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading a plan listing entry into a package: the labels, the units and the words of the listing.</summary>
public sealed class VirtualminPlanReaderTests
{
    /// <summary>
    /// A plan that states its limits is read with the disk quota scaled from 1 KB blocks to bytes and the counts as they
    /// are; the traffic and inode limits are never reported.
    /// </summary>
    [Fact]
    public void Read_PlanWithLimits_ScalesTheQuotaAndKeepsTheCounts()
    {
        var entry = ListingEntries.Of(
            "1",
            ("name", "Basic"),
            ("server_block_quota", "1048576"),
            ("maximum_mailbox", "25"),
            ("maximum_dbs", "5"),
            ("maximum_doms", "10"));

        var package = VirtualminPlanReader.Read(entry);

        Assert.NotNull(package);
        Assert.Equal("Basic", package.Name);
        Assert.Equal(1073741824L, package.DiskLimitBytes);
        Assert.Equal(25, package.MailboxesLimit);
        Assert.Equal(5, package.DatabasesLimit);
        Assert.Equal(10, package.DomainsLimit);
        Assert.Null(package.BandwidthLimitBytes);
        Assert.Null(package.InodesLimit);
    }

    /// <summary>A limit the plan states as unlimited, or does not state, is absent.</summary>
    [Fact]
    public void Read_UnlimitedAndMissingLimits_AreNull()
    {
        var entry = ListingEntries.Of(
            "2",
            ("name", "Open"),
            ("server_block_quota", "Unlimited"),
            ("maximum_mailbox", "Unlimited"),
            ("maximum_dbs", "Unlimited"));

        var package = VirtualminPlanReader.Read(entry);

        Assert.NotNull(package);
        Assert.Null(package.DiskLimitBytes);
        Assert.Null(package.MailboxesLimit);
        Assert.Null(package.DatabasesLimit);
        Assert.Null(package.DomainsLimit);
    }

    /// <summary>A block quota too large to be counted in bytes is absent instead of wrapping into a wrong figure.</summary>
    [Fact]
    public void Read_BlockQuotaThatOverflowsInBytes_IsNull()
    {
        var entry = ListingEntries.Of("3", ("name", "Huge"), ("server_block_quota", long.MaxValue.ToString()));

        var package = VirtualminPlanReader.Read(entry);

        Assert.NotNull(package);
        Assert.Null(package.DiskLimitBytes);
    }

    /// <summary>An entry that states no plan name, or a blank one, is not a package.</summary>
    /// <param name="name">The value of the name label, or an empty text for none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Read_EntryWithoutAName_IsNotAPackage(string name)
    {
        Assert.Null(VirtualminPlanReader.Read(ListingEntries.Of("4", ("name", name))));
        Assert.Null(VirtualminPlanReader.Read(ListingEntries.Of("5")));
    }
}
