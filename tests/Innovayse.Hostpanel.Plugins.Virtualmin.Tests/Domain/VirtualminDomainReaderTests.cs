using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading a listing entry into a domain: the labels, the units and the words of the listing.</summary>
public sealed class VirtualminDomainReaderTests
{
    /// <summary>
    /// An active server is read with the disk limit scaled from 1 KB blocks to bytes and the other figures kept in
    /// bytes.
    /// </summary>
    [Fact]
    public void Read_ActiveServer_ScalesTheBlockQuotaAndKeepsByteFigures()
    {
        var entry = ListingEntries.Of(
            "Example.Test",
            ("plan", "Basic"),
            ("server_block_quota", "1048576"),
            ("server_byte_quota_used", "2097152"),
            ("bandwidth_byte_limit", "5000000"),
            ("bandwidth_byte_usage", "1234"));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Equal("example.test", domain.Name);
        Assert.Equal("Basic", domain.PlanName);
        Assert.False(domain.IsDisabled);
        Assert.Equal(1073741824L, domain.DiskLimitBytes);
        Assert.Equal(2097152L, domain.DiskUsedBytes);
        Assert.Equal(5000000L, domain.BandwidthLimitBytes);
        Assert.Equal(1234L, domain.BandwidthUsedBytes);
    }

    /// <summary>
    /// A zero limit or a limit written in words means no limit, so the limit is absent; zero usage is a real figure.
    /// </summary>
    [Fact]
    public void Read_UnlimitedQuotas_AreNullAndZeroUsageIsKept()
    {
        var entry = ListingEntries.Of(
            "example.test",
            ("server_block_quota", "Unlimited"),
            ("server_byte_quota_used", "0"),
            ("bandwidth_byte_limit", "0"),
            ("bandwidth_byte_usage", "0"));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Null(domain.DiskLimitBytes);
        Assert.Equal(0L, domain.DiskUsedBytes);
        Assert.Null(domain.BandwidthLimitBytes);
        Assert.Equal(0L, domain.BandwidthUsedBytes);
    }

    /// <summary>A listing that states none of the figures gives a domain with every figure absent.</summary>
    [Fact]
    public void Read_NoFigures_AreAllNull()
    {
        var domain = VirtualminDomainReader.Read(ListingEntries.Of("example.test"));

        Assert.Null(domain.PlanName);
        Assert.Null(domain.DiskLimitBytes);
        Assert.Null(domain.DiskUsedBytes);
        Assert.Null(domain.BandwidthLimitBytes);
        Assert.Null(domain.BandwidthUsedBytes);
    }

    /// <summary>A negative or non-numeric figure is not a figure.</summary>
    /// <param name="text">The value in the listing.</param>
    [Theory]
    [InlineData("-5")]
    [InlineData("1.5 GB")]
    [InlineData("many")]
    public void Read_FigureThatIsNotAWholeNumber_IsNull(string text)
    {
        var domain = VirtualminDomainReader.Read(ListingEntries.Of("example.test", ("bandwidth_byte_usage", text)));

        Assert.Null(domain.BandwidthUsedBytes);
    }

    /// <summary>
    /// A block quota too large to be counted in bytes is no figure, instead of wrapping into a wrong one.
    /// </summary>
    [Fact]
    public void Read_BlockQuotaThatOverflowsInBytes_IsNull()
    {
        var entry = ListingEntries.Of("example.test", ("server_block_quota", long.MaxValue.ToString()));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Null(domain.DiskLimitBytes);
    }

    /// <summary>The largest block quota that still fits in bytes is read exactly.</summary>
    [Fact]
    public void Read_LargestBlockQuotaThatFits_IsExact()
    {
        var blocks = long.MaxValue / VirtualminFigures.QuotaBlockBytes;

        var domain = VirtualminDomainReader.Read(ListingEntries.Of("example.test", ("server_block_quota", blocks.ToString())));

        Assert.Equal(blocks * VirtualminFigures.QuotaBlockBytes, domain.DiskLimitBytes);
    }

    /// <summary>A disabled label with any value but a refusal word means the server is disabled.</summary>
    /// <param name="value">The value of the label.</param>
    /// <param name="expected">Whether the server counts as disabled.</param>
    [Theory]
    [InlineData("Manually", true)]
    [InlineData("Manually (unpaid)", true)]
    [InlineData("For exceeding bandwidth limit", true)]
    [InlineData("No", false)]
    [InlineData("false", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    public void Read_DisabledLabel_DecidesTheStatus(string value, bool expected)
    {
        var domain = VirtualminDomainReader.Read(ListingEntries.Of("example.test", ("disabled", value)));

        Assert.Equal(expected, domain.IsDisabled);
    }

    /// <summary>Labels are matched without regard to case.</summary>
    [Fact]
    public void Read_LabelsOfAnotherCase_AreFound()
    {
        var domain = VirtualminDomainReader.Read(ListingEntries.Of("example.test", ("PLAN", "Pro"), ("Disabled", "Manually")));

        Assert.Equal("Pro", domain.PlanName);
        Assert.True(domain.IsDisabled);
    }

    /// <summary>The mailbox, database and sub-server limits are read as counts.</summary>
    [Fact]
    public void Read_CountLimits_AreCounts()
    {
        var entry = ListingEntries.Of(
            "example.test",
            ("maximum_mailboxes", "25"),
            ("maximum_databases", "5"),
            ("maximum_sub-servers", "10"));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Equal(25, domain.MailboxesLimit);
        Assert.Equal(5, domain.DatabasesLimit);
        Assert.Equal(10, domain.DomainsLimit);
    }

    /// <summary>
    /// A count limit written in words, zero, negative, larger than a count can be or missing is no limit, never a made
    /// up one.
    /// </summary>
    /// <param name="text">The value in the listing.</param>
    [Theory]
    [InlineData("Unlimited")]
    [InlineData("Cannot create")]
    [InlineData("0")]
    [InlineData("-3")]
    [InlineData("2147483648")]
    [InlineData("")]
    public void Read_CountLimitThatIsNotACount_IsNull(string text)
    {
        var entry = ListingEntries.Of(
            "example.test",
            ("maximum_mailboxes", text),
            ("maximum_databases", text),
            ("maximum_sub-servers", text));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Null(domain.MailboxesLimit);
        Assert.Null(domain.DatabasesLimit);
        Assert.Null(domain.DomainsLimit);
    }

    /// <summary>The largest count a limit can hold is read exactly.</summary>
    [Fact]
    public void Read_LargestCountLimit_IsExact()
    {
        var domain = VirtualminDomainReader.Read(
            ListingEntries.Of("example.test", ("maximum_mailboxes", int.MaxValue.ToString())));

        Assert.Equal(int.MaxValue, domain.MailboxesLimit);
    }
}
