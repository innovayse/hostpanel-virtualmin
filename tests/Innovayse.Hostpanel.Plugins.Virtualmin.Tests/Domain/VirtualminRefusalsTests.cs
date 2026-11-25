using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>How the panel's error text becomes a reason the host understands, and when it does not.</summary>
public sealed class VirtualminRefusalsTests
{
    /// <summary>A create call with a password.</summary>
    private static readonly VirtualminCommand Create =
        VirtualminCommands.CreateDomain("shop.example.test", "exampleuser", "pw-1-secret", "Basic", null, null);

    /// <summary>Known wordings on a call that carries a password map to their reason, whatever the case.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <param name="expected">The reason.</param>
    [Theory]
    [InlineData("The password is too short", PanelRefusalReason.PasswordRejected)]
    [InlineData("PASSWORD must contain a digit", PanelRefusalReason.PasswordRejected)]
    [InlineData("The username is already in use", PanelRefusalReason.UsernameInvalid)]
    [InlineData("Invalid domain name", PanelRefusalReason.DomainInvalid)]
    [InlineData("A virtual server named something already exists", PanelRefusalReason.DomainInvalid)]
    [InlineData("You have reached the maximum number of domains", PanelRefusalReason.LimitReached)]
    [InlineData("You cannot create any more virtual servers", PanelRefusalReason.LimitReached)]
    [InlineData("Quota limit exceeded", PanelRefusalReason.LimitReached)]
    public void Classify_KnownWordingOnACallWithAPassword_GivesItsReason(string error, PanelRefusalReason expected)
    {
        Assert.Equal(expected, VirtualminRefusals.Classify(error, Create));
    }

    /// <summary>No text, blank text and text with no known word are not recognised.</summary>
    /// <param name="error">The panel's error text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Something broke")]
    public void Classify_UnknownOrMissingText_IsNotRecognised(string? error)
    {
        Assert.Null(VirtualminRefusals.Classify(error, Create));
    }

    /// <summary>
    /// Wording that says only that something already exists names no domain, so it is not taken for a domain refusal.
    /// </summary>
    [Fact]
    public void Classify_AlreadyExistsWithoutAVirtualServer_IsNotRecognised()
    {
        Assert.Null(VirtualminRefusals.Classify("The mail alias already exists", Create));
    }

    /// <summary>The permission sentence of the remote program is found in a longer text, whatever the case.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <param name="expected">Whether it is the permission sentence.</param>
    [Theory]
    [InlineData("You are not allowed to run remote commands", true)]
    [InlineData("Error: YOU ARE NOT ALLOWED TO RUN REMOTE COMMANDS.", true)]
    [InlineData("You are not allowed to run this command", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsRemoteAccessDenied_AnyText_RecognisesOnlyThePermissionSentence(string? error, bool expected)
    {
        Assert.Equal(expected, VirtualminRefusals.IsRemoteAccessDenied(error));
    }

    /// <summary>Only the unknown program sentence of the remote program is taken for a missing program.</summary>
    /// <param name="error">The panel's error text.</param>
    /// <param name="expected">Whether the text is the unknown program sentence.</param>
    [Theory]
    [InlineData("Remote program create-login-link does not exist", true)]
    [InlineData("ERROR: remote program CREATE-LOGIN-LINK DOES NOT EXIST", true)]
    [InlineData("Virtual server example.test does not exist", false)]
    [InlineData("Invalid remote program name", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsProgramMissing_AnyText_RecognisesOnlyTheUnknownProgramSentence(string? error, bool expected)
    {
        Assert.Equal(expected, VirtualminRefusals.IsProgramMissing(error));
    }

    /// <summary>
    /// A domain the panel echoes back is not the panel's own words: <c>mypassword.com</c> is not a password refusal.
    /// </summary>
    [Fact]
    public void Classify_EchoedDomainThatContainsAKeyword_IsNotTakenForTheKeyword()
    {
        var command = VirtualminCommands.EnableDomain("mypassword.com");

        Assert.Null(VirtualminRefusals.Classify("Virtual server mypassword.com is not disabled", command));
    }

    /// <summary>
    /// On a create that carries a password and a domain, an echoed domain is removed first, so the panel's real words
    /// decide.
    /// </summary>
    [Fact]
    public void Classify_EchoedDomainOnACreate_LetsThePanelsWordsDecide()
    {
        var command = VirtualminCommands.CreateDomain(
            "mypassword.com",
            "exampleuser",
            "pw-1-secret",
            "Basic",
            null,
            null);

        var reason = VirtualminRefusals.Classify("A virtual server named mypassword.com already exists", command);

        Assert.Equal(PanelRefusalReason.DomainInvalid, reason);
    }

    /// <summary>A user name the panel echoes back that holds a keyword decides nothing either.</summary>
    [Fact]
    public void Classify_EchoedUserNameThatContainsAKeyword_IsIgnored()
    {
        var command = VirtualminCommands.CreateDomain("example.test", "limit.user", "pw-1-secret", "Basic", null, null);

        Assert.Null(VirtualminRefusals.Classify("The user limit.user could not be made", command));
    }

    /// <summary>A password reason is only possible for a call that carries a password.</summary>
    [Fact]
    public void Classify_PasswordWordOnACallWithoutAPassword_IsNotRecognised()
    {
        var command = VirtualminCommands.DisableDomain("example.test", "late");

        Assert.Null(VirtualminRefusals.Classify("Password policy blocked this", command));
    }

    /// <summary>When a text holds several words, the stronger rule listed first decides.</summary>
    [Fact]
    public void Classify_TextWithSeveralWords_UsesTheFirstRule()
    {
        var reason = VirtualminRefusals.Classify("The password for the username is too short", Create);

        Assert.Equal(PanelRefusalReason.PasswordRejected, reason);
    }
}
