using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Application;

/// <summary>
/// Building the endpoint of a call from the server record: what is accepted, and what is refused before anything is
/// sent.
/// </summary>
public sealed class VirtualminEndpointsTests
{
    /// <summary>Builds a server record.</summary>
    /// <param name="hostname">The host name.</param>
    /// <param name="port">The port, or <see langword="null"/>.</param>
    /// <param name="useSsl">Whether HTTPS is used.</param>
    /// <param name="username">The panel user.</param>
    /// <param name="password">The panel user's password.</param>
    /// <returns>The server.</returns>
    private static PanelServerConnection Server(
        string hostname,
        int? port = null,
        bool useSsl = true,
        string? username = "admin",
        string? password = "pw")
    {
        return new PanelServerConnection(1, "server", hostname, null, port, useSsl, username, null, password);
    }

    /// <summary>With no port the default web interface port is used, over HTTPS when the server says so.</summary>
    [Fact]
    public void From_NoPort_UsesTheDefaultPort()
    {
        var endpoint = VirtualminEndpoints.From(Server("panel.example.test"));

        Assert.NotNull(endpoint);
        Assert.Equal("https://panel.example.test:10000/", endpoint.ControlPanelUrl);
        Assert.Equal("admin", endpoint.UserName);
    }

    /// <summary>A saved port and plain HTTP are used as saved.</summary>
    [Fact]
    public void From_SavedPortAndPlainHttp_AreUsed()
    {
        var endpoint = VirtualminEndpoints.From(Server("panel.example.test", 8443, useSsl: false));

        Assert.NotNull(endpoint);
        Assert.Equal("http://panel.example.test:8443/", endpoint.ControlPanelUrl);
    }

    /// <summary>The lowest and highest valid ports are accepted.</summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(65535)]
    public void From_PortAtTheLimits_IsAccepted(int port)
    {
        Assert.NotNull(VirtualminEndpoints.From(Server("panel.example.test", port)));
    }

    /// <summary>A port outside 1 to 65535 gives no endpoint.</summary>
    /// <param name="port">The port.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void From_PortOutsideTheRange_GivesNoEndpoint(int port)
    {
        Assert.Null(VirtualminEndpoints.From(Server("panel.example.test", port)));
    }

    /// <summary>
    /// A host name that is blank, has blanks, a path, a port, a scheme, user information or control characters gives no
    /// endpoint.
    /// </summary>
    /// <param name="hostname">The host name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad host")]
    [InlineData("host/../x")]
    [InlineData("host:80")]
    [InlineData("https://panel.example.test")]
    [InlineData("user@panel.example.test")]
    [InlineData("panel.example.test?x=1")]
    [InlineData("panel.example.test\nevil")]
    [InlineData("panel.example.test\u0000")]
    public void From_HostNameThatIsNotAName_GivesNoEndpoint(string hostname)
    {
        Assert.Null(VirtualminEndpoints.From(Server(hostname)));
    }

    /// <summary>
    /// A user name with a colon would move the split of the basic authentication credentials, so it gives no endpoint.
    /// </summary>
    [Fact]
    public void From_UserNameWithAColon_GivesNoEndpoint()
    {
        Assert.Null(VirtualminEndpoints.From(Server("panel.example.test", username: "ad:min")));
    }

    /// <summary>A control character in the user name or the password gives no endpoint.</summary>
    /// <param name="username">The user name.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData("ad\nmin", "pw")]
    [InlineData("admin", "p\tw")]
    [InlineData("admin", "pw\r")]
    public void From_ControlCharacterInTheCredentials_GivesNoEndpoint(string username, string password)
    {
        Assert.Null(VirtualminEndpoints.From(Server("panel.example.test", username: username, password: password)));
    }

    /// <summary>An IPv6 address as the host name is put in brackets, so the colons do not read as a port.</summary>
    [Fact]
    public void From_IpV6HostName_IsBracketed()
    {
        var endpoint = VirtualminEndpoints.From(Server("2001:db8::7", 8443));

        Assert.NotNull(endpoint);
        Assert.Equal("https://[2001:db8::7]:8443/", endpoint.ControlPanelUrl);
    }

    /// <summary>A password that holds a colon is fine: only the first colon splits the credentials.</summary>
    [Fact]
    public void From_PasswordWithAColon_IsAccepted()
    {
        Assert.NotNull(VirtualminEndpoints.From(Server("panel.example.test", password: "pw:with:colons")));
    }

    /// <summary>A missing or blank user name or password gives no endpoint.</summary>
    /// <param name="username">The user name.</param>
    /// <param name="password">The password.</param>
    [Theory]
    [InlineData(null, "pw")]
    [InlineData("admin", null)]
    [InlineData(" ", "pw")]
    [InlineData("admin", " ")]
    public void From_MissingCredentials_GivesNoEndpoint(string? username, string? password)
    {
        Assert.Null(VirtualminEndpoints.From(Server("panel.example.test", username: username, password: password)));
    }
}
