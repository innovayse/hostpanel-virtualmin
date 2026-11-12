using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Recognising the panel's one "nothing matches" failure, and nothing else.</summary>
public sealed class VirtualminNoMatchTests
{
    /// <summary>The panel's sentence for a missing domain is recognised, with or without surrounding blanks.</summary>
    /// <param name="error">The text.</param>
    [Theory]
    [InlineData("Virtual server example.test does not exist")]
    [InlineData("  Virtual server example.test does not exist\n")]
    public void IsNoDomain_TheMissingDomainSentence_IsRecognised(string error)
    {
        Assert.True(VirtualminNoMatch.IsNoDomain(error, "example.test"));
    }

    /// <summary>A different domain, another sentence, or no text is not the missing-domain answer.</summary>
    /// <param name="error">The text.</param>
    [Theory]
    [InlineData("Virtual server other.test does not exist")]
    [InlineData("Virtual server example.test is not disabled")]
    [InlineData("Permission denied")]
    [InlineData("")]
    [InlineData(null)]
    public void IsNoDomain_AnythingElse_IsNotRecognised(string? error)
    {
        Assert.False(VirtualminNoMatch.IsNoDomain(error, "example.test"));
    }

    /// <summary>The panel's sentence for a user that owns nothing is recognised for that user only.</summary>
    [Fact]
    public void IsNoUser_TheMissingOwnerSentence_IsRecognisedForThatUserOnly()
    {
        Assert.True(VirtualminNoMatch.IsNoUser("No top-level domain owned by exampleuser exists", "exampleuser"));
        Assert.False(VirtualminNoMatch.IsNoUser("No top-level domain owned by someone exists", "exampleuser"));
        Assert.False(VirtualminNoMatch.IsNoUser("Virtual server example.test does not exist", "exampleuser"));
    }
}
