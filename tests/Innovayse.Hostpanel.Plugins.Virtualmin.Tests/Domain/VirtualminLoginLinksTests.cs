using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Domain;

/// <summary>Reading the sign-in link a panel prints: only a link to the panel itself is accepted.</summary>
public sealed class VirtualminLoginLinksTests
{
    /// <summary>The address of the panel the calls go to.</summary>
    private static readonly Uri Panel = new("https://panel.example.test:10000/");

    /// <summary>A link on the panel's own scheme, host and port is returned, whatever the case of the host.</summary>
    [Fact]
    public void Read_LinkToThePanel_ReturnsIt()
    {
        var link = VirtualminLoginLinks.Read("Link:\nhttps://PANEL.example.test:10000/s.cgi?x=1\n", Panel);

        Assert.Equal("https://panel.example.test:10000/s.cgi?x=1", link?.AbsoluteUri);
    }

    /// <summary>A path is joined to the panel's address.</summary>
    [Fact]
    public void Read_PathOnThePanel_IsJoinedToThePanelAddress()
    {
        var link = VirtualminLoginLinks.Read("/session_login.cgi?x=1", Panel);

        Assert.Equal("https://panel.example.test:10000/session_login.cgi?x=1", link?.AbsoluteUri);
    }

    /// <summary>A link anywhere else, with user info, or in another form is not accepted.</summary>
    /// <param name="printed">What the panel printed.</param>
    [Theory]
    [InlineData("https://other.example.test:10000/x")]
    [InlineData("https://panel.example.test:10001/x")]
    [InlineData("http://panel.example.test:10000/x")]
    [InlineData("https://a:b@panel.example.test:10000/x")]
    [InlineData("//other.example.test/x")]
    [InlineData("/\\other.example.test/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    [InlineData(null)]
    public void Read_AnythingButALinkToThePanel_ReturnsNull(string? printed)
    {
        Assert.Null(VirtualminLoginLinks.Read(printed, Panel));
    }
}
