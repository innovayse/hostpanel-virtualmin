using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading a listing entry into a domain: the labels, the units and the words of the listing.</summary>
public sealed class VirtualminDomainReaderTests
{
    /// <summary>Builds an entry from label and value pairs.</summary>
    /// <param name="name">The entry's name.</param>
    /// <param name="values">The labelled values.</param>
    /// <returns>The entry.</returns>
    private static VirtualminEntry EntryOf(string name, params (string Label, string Value)[] values)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var (label, value) in values)
        {
            map[label] = [value];
        }

        return new VirtualminEntry(name, map);
    }

    /// <summary>An active server with figures in the listing's units is read with disk figures scaled from 1 KB blocks to bytes.</summary>
    [Fact]
    public void Read_ActiveServer_ScalesBlocksToBytesAndKeepsBandwidthInBytes()
    {
        var entry = EntryOf(
            "Example.Test",
            ("Plan name", "Basic"),
            ("Server block quota", "1048576"),
            ("Server quota used", "2048"),
            ("Bandwidth limit", "5000000"),
            ("Bandwidth usage", "1234"));

        var domain = VirtualminDomainReader.Read(entry);

        Assert.Equal("example.test", domain.Name);
        Assert.Equal("Basic", domain.PlanName);
        Assert.False(domain.IsDisabled);
        Assert.Equal(1073741824L, domain.DiskLimitBytes);
        Assert.Equal(2097152L, domain.DiskUsedBytes);
        Assert.Equal(5000000L, domain.BandwidthLimitBytes);
        Assert.Equal(1234L, domain.BandwidthUsedBytes);
    }

    /// <summary>A zero limit or a limit written in words means no limit, so the limit is absent; zero usage is a real figure.</summary>
    [Fact]
    public void Read_UnlimitedQuotas_AreNullAndZeroUsageIsKept()
    {
        var entry = EntryOf(
            "example.test",
            ("Server block quota", "0"),
            ("Server quota used", "0"),
            ("Bandwidth limit", "Unlimited"),
            ("Bandwidth usage", "0"));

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
        var domain = VirtualminDomainReader.Read(EntryOf("example.test"));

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
        var domain = VirtualminDomainReader.Read(EntryOf("example.test", ("Bandwidth usage", text)));

        Assert.Null(domain.BandwidthUsedBytes);
    }

    /// <summary>A disabled label with any value but a refusal word means the server is disabled.</summary>
    /// <param name="value">The value of the label.</param>
    /// <param name="expected">Whether the server counts as disabled.</param>
    [Theory]
    [InlineData("Yes", true)]
    [InlineData("Manually disabled", true)]
    [InlineData("No", false)]
    [InlineData("false", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    public void Read_DisabledLabel_DecidesTheStatus(string value, bool expected)
    {
        var domain = VirtualminDomainReader.Read(EntryOf("example.test", ("Disabled", value)));

        Assert.Equal(expected, domain.IsDisabled);
    }

    /// <summary>Labels are matched without regard to case.</summary>
    [Fact]
    public void Read_LabelsOfAnotherCase_AreFound()
    {
        var domain = VirtualminDomainReader.Read(EntryOf("example.test", ("PLAN NAME", "Pro"), ("disabled", "Yes")));

        Assert.Equal("Pro", domain.PlanName);
        Assert.True(domain.IsDisabled);
    }
}
