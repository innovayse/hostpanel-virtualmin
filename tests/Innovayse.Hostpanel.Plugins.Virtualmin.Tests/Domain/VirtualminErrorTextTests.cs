using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Cleaning the panel's error text of the call's own values and of control characters.</summary>
public sealed class VirtualminErrorTextTests
{
    /// <summary>Builds a create call.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="username">The user name.</param>
    /// <param name="password">The password.</param>
    /// <returns>The call.</returns>
    private static VirtualminCommand CreateOf(string domain, string username, string password)
    {
        return VirtualminCommands.CreateDomain(
            domain,
            username,
            password,
            "Basic",
            "owner@example.test",
            "Example Owner");
    }

    /// <summary>
    /// Every value of the call that the text echoes is replaced: the domain, the user, the e-mail address and the
    /// description.
    /// </summary>
    [Fact]
    public void Scrub_EchoedValues_AreReplaced()
    {
        var command = CreateOf("shop.example.test", "exampleuser", "pw-1-secret");

        var text = VirtualminErrorText.Scrub(
            "Cannot make shop.example.test for exampleuser (owner@example.test, Example Owner)",
            command);

        Assert.Equal("Cannot make <value> for <value> (<value>, <value>)", text);
    }

    /// <summary>
    /// A secret is replaced wherever it occurs, whatever the case, even inside a longer word, and with the secret mask.
    /// </summary>
    [Fact]
    public void Scrub_EchoedSecret_IsMaskedEverywhere()
    {
        var command = CreateOf("example.test", "exampleuser", "pw-1-secret");

        var text = VirtualminErrorText.Scrub("Bad PW-1-SECRET and xpw-1-secretx", command);

        Assert.Equal("Bad *** and x***x", text);
    }

    /// <summary>
    /// A plain value inside a longer word is left alone, so a short user name does not turn the panel's words into
    /// noise.
    /// </summary>
    [Fact]
    public void Scrub_ShortValueInsideWords_IsNotReplaced()
    {
        var text = VirtualminErrorText.Scrub("The password is bad for a", CreateOf("example.test", "a", "pw-1-secret"));

        Assert.Equal("The password is bad for <value>", text);
    }

    /// <summary>A long value is replaced before a short one that it contains.</summary>
    [Fact]
    public void Scrub_LongValueBeforeItsPart_IsReplacedWhole()
    {
        var command = CreateOf("example.test.example", "example", "pw-1-secret");

        var text = VirtualminErrorText.Scrub("Domain example.test.example exists", command);

        Assert.Equal("Domain <value> exists", text);
    }

    /// <summary>Control characters, line breaks included, become spaces.</summary>
    [Fact]
    public void Scrub_ControlCharacters_BecomeSpaces()
    {
        var text = VirtualminErrorText.Scrub("first\nsecond\tthird\u0007", VirtualminCommands.ListPlans());

        Assert.Equal("first second third ", text);
    }

    /// <summary>No text gives an empty text.</summary>
    /// <param name="error">The panel's text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Scrub_NoText_IsEmpty(string? error)
    {
        Assert.Equal(string.Empty, VirtualminErrorText.Scrub(error, VirtualminCommands.ListPlans()));
    }
}
