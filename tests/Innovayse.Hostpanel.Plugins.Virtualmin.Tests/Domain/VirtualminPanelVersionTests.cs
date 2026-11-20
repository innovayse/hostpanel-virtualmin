using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading the panel's version from the text of the info program.</summary>
public sealed class VirtualminPanelVersionTests
{
    /// <summary>The version line is found among the other facts, whatever its case and separator.</summary>
    /// <param name="output">The text the program printed.</param>
    [Theory]
    [InlineData("host name: a\nvirtualmin version: 7.9.0.pro-1\nwebmin version: 2.105\n")]
    [InlineData("Virtualmin Version = 7.9.0.pro-1")]
    [InlineData("  virtualmin version:7.9.0.pro-1  ")]
    public void Read_VersionLine_ReturnsTheVersion(string output)
    {
        Assert.Equal("7.9.0.pro-1", VirtualminPanelVersion.Read(output));
    }

    /// <summary>No version line, or a value that is not shaped like a version, is no version.</summary>
    /// <param name="output">The text the program printed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("webmin version: 2.105")]
    [InlineData("virtualmin version:")]
    [InlineData("virtualmin version: <script>alert(1)</script>")]
    public void Read_NoUsableVersion_ReturnsNull(string? output)
    {
        Assert.Null(VirtualminPanelVersion.Read(output));
    }

    /// <summary>A version over the length cap is not passed on.</summary>
    [Fact]
    public void Read_VersionTooLong_ReturnsNull()
    {
        Assert.Null(VirtualminPanelVersion.Read("virtualmin version: " + new string('1', 65)));
    }
}
