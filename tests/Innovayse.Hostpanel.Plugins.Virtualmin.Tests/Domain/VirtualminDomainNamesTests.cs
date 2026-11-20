using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading the names-only answer of a list call.</summary>
public sealed class VirtualminDomainNamesTests
{
    /// <summary>Names come back lower case, without repeats, in ordinal order, whatever the line endings.</summary>
    [Fact]
    public void Read_SeveralLines_ReturnsSortedLowerCaseNamesWithoutRepeats()
    {
        var names = VirtualminDomainNames.Read("b.test\r\nA.test\n\n  c.test  \nb.test\n");

        Assert.Equal(new[] { "a.test", "b.test", "c.test" }, names);
    }

    /// <summary>Empty text and blank text are an empty list, not a failure.</summary>
    /// <param name="output">The text.</param>
    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    public void Read_NothingPrinted_ReturnsAnEmptyList(string? output)
    {
        Assert.Empty(VirtualminDomainNames.Read(output)!);
    }

    /// <summary>An answer with no output at all is not the list that was asked for.</summary>
    [Fact]
    public void Read_NoOutput_ReturnsNull()
    {
        Assert.Null(VirtualminDomainNames.Read(null));
    }

    /// <summary>A line that is not a domain name means the answer is not the one asked for.</summary>
    [Fact]
    public void Read_ALineThatIsNotADomain_ReturnsNull()
    {
        Assert.Null(VirtualminDomainNames.Read("a.test\nError: something went wrong\n"));
    }
}
