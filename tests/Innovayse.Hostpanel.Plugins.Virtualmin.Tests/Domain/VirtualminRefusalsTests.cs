using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>How the panel's error text becomes a reason the host understands.</summary>
public sealed class VirtualminRefusalsTests
{
    /// <summary>Known wordings map to their reason, whatever the case.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData("The password is too short", PanelRefusalReason.PasswordRejected)]
    [InlineData("PASSWORD must contain a digit", PanelRefusalReason.PasswordRejected)]
    [InlineData("The username x is already in use", PanelRefusalReason.UsernameInvalid)]
    [InlineData("Invalid domain name", PanelRefusalReason.DomainInvalid)]
    [InlineData("A virtual server named a.test already exists", PanelRefusalReason.DomainInvalid)]
    [InlineData("You have reached the maximum number of domains", PanelRefusalReason.LimitReached)]
    [InlineData("You cannot create any more virtual servers", PanelRefusalReason.LimitReached)]
    [InlineData("Quota limit exceeded", PanelRefusalReason.LimitReached)]
    public void Classify_KnownWording_GivesItsReason(string error, PanelRefusalReason expected)
    {
        Assert.Equal(expected, VirtualminRefusals.Classify(error));
    }

    /// <summary>No text, blank text and text with no known word are <c>Other</c>.</summary>
    /// <param name="error">The panel's error text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Something broke")]
    public void Classify_UnknownOrMissingText_IsOther(string? error)
    {
        Assert.Equal(PanelRefusalReason.Other, VirtualminRefusals.Classify(error));
    }

    /// <summary>When a text holds several words, the stronger rule listed first decides.</summary>
    [Fact]
    public void Classify_TextWithSeveralWords_UsesTheFirstRule()
    {
        Assert.Equal(PanelRefusalReason.PasswordRejected, VirtualminRefusals.Classify("The password for the username is too short"));
    }
}
