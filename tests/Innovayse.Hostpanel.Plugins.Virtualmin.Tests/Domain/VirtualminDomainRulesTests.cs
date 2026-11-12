using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>The name rules checked before anything is sent to the panel.</summary>
public sealed class VirtualminDomainRulesTests
{
    /// <summary>
    /// A well formed domain name is accepted and returned in lower case, with surrounding blanks removed.
    /// </summary>
    /// <param name="input">The name as the host holds it.</param>
    /// <param name="expected">The normalised name.</param>
    [Theory]
    [InlineData("example.test", "example.test")]
    [InlineData("  Example.TEST ", "example.test")]
    [InlineData("shop.my-site.example.test", "shop.my-site.example.test")]
    [InlineData("a1.b2", "a1.b2")]
    public void TryNormalizeDomain_WellFormedName_ReturnsLowerCase(string input, string expected)
    {
        var accepted = VirtualminDomainRules.TryNormalizeDomain(input, out var domain);

        Assert.True(accepted);
        Assert.Equal(expected, domain);
    }

    /// <summary>
    /// A name that is empty, has one label, an empty label, a bad character or a hyphen at an edge is refused.
    /// </summary>
    /// <param name="input">The name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("localhost")]
    [InlineData("example..test")]
    [InlineData(".example.test")]
    [InlineData("example.test.")]
    [InlineData("-example.test")]
    [InlineData("example-.test")]
    [InlineData("exa mple.test")]
    [InlineData("exam_ple.test")]
    [InlineData("example.test; rm -rf /")]
    [InlineData("example.test/../etc")]
    public void TryNormalizeDomain_MalformedName_IsRefusedAndReturnsNothing(string? input)
    {
        var accepted = VirtualminDomainRules.TryNormalizeDomain(input, out var domain);

        Assert.False(accepted);
        Assert.Equal(string.Empty, domain);
    }

    /// <summary>A label of 64 characters, or a name of more than 253, is too long.</summary>
    [Fact]
    public void TryNormalizeDomain_TooLongLabelOrName_IsRefused()
    {
        var longLabel = new string('a', VirtualminDomainRules.MaxLabelLength + 1) + ".test";
        var longName = string.Join('.', Enumerable.Repeat(new string('a', 50), 6));
        var longestLabel = new string('a', VirtualminDomainRules.MaxLabelLength) + ".test";

        Assert.False(VirtualminDomainRules.TryNormalizeDomain(longLabel, out _));
        Assert.False(VirtualminDomainRules.TryNormalizeDomain(longName, out _));
        Assert.True(VirtualminDomainRules.TryNormalizeDomain(longestLabel, out _));
    }

    /// <summary>
    /// A user name starting with a lower-case letter or underscore and holding the allowed characters is accepted.
    /// </summary>
    /// <param name="username">The user name.</param>
    [Theory]
    [InlineData("exampleuser")]
    [InlineData("_svc")]
    [InlineData("user.name-1_x")]
    [InlineData("a")]
    public void IsUsername_AllowedName_IsAccepted(string username)
    {
        Assert.True(VirtualminDomainRules.IsUsername(username));
    }

    /// <summary>
    /// A user name that is empty, starts with a digit, has an upper-case letter, a blank or a shell character is
    /// refused.
    /// </summary>
    /// <param name="username">The user name.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1user")]
    [InlineData("User")]
    [InlineData("us er")]
    [InlineData("user;ls")]
    [InlineData("user/../x")]
    public void IsUsername_DisallowedName_IsRefused(string? username)
    {
        Assert.False(VirtualminDomainRules.IsUsername(username));
    }

    /// <summary>A user name of 33 characters is too long; 32 is the limit.</summary>
    [Fact]
    public void IsUsername_LongerThanTheLimit_IsRefused()
    {
        Assert.True(VirtualminDomainRules.IsUsername(new string('a', VirtualminDomainRules.MaxUsernameLength)));
        Assert.False(VirtualminDomainRules.IsUsername(new string('a', VirtualminDomainRules.MaxUsernameLength + 1)));
    }

    /// <summary>
    /// A password with text and no control character can be sent; an empty one or one with a line break, which the
    /// remote API would split into arguments, cannot.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <param name="expected">Whether it can be sent.</param>
    [Theory]
    [InlineData("S3cret-pass-1", true)]
    [InlineData("pass word with spaces", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("two\nlines", false)]
    [InlineData("tab\there", false)]
    public void IsPassword_AnyText_DecidesWhatCanBeSent(string? password, bool expected)
    {
        Assert.Equal(expected, VirtualminDomainRules.IsPassword(password));
    }

    /// <summary>A plain address is accepted.</summary>
    /// <param name="email">The address.</param>
    [Theory]
    [InlineData("owner@example.test")]
    [InlineData("first.last+tag@mail.example.test")]
    public void IsEmail_PlainAddress_IsAccepted(string email)
    {
        Assert.True(VirtualminDomainRules.IsEmail(email));
    }

    /// <summary>Text that is clearly not an address is refused, so it is never sent.</summary>
    /// <param name="email">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("two@@example.test")]
    [InlineData("a@b@example.test")]
    [InlineData("@example.test")]
    [InlineData("owner@localhost")]
    [InlineData("owner@.example.test")]
    [InlineData("owner@example.test.")]
    [InlineData("own er@example.test")]
    [InlineData("owner@example.test\n--pass x")]
    public void IsEmail_NotAnAddress_IsRefused(string? email)
    {
        Assert.False(VirtualminDomainRules.IsEmail(email));
    }

    /// <summary>Control characters are found anywhere in a text.</summary>
    [Fact]
    public void HasControlCharacters_TextWithControlCharacters_FindsThem()
    {
        Assert.True(VirtualminDomainRules.HasControlCharacters("a\nb"));
        Assert.True(VirtualminDomainRules.HasControlCharacters("a\u0000"));
        Assert.False(VirtualminDomainRules.HasControlCharacters("plain text"));
    }
}
