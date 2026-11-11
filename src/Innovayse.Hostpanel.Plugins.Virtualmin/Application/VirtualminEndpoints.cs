using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>Builds the endpoint of a call from the server the host names, the one place the host's connection record is read.</summary>
internal static class VirtualminEndpoints
{
    /// <summary>The port the panel's web interface answers on when the server has none saved.</summary>
    public const int DefaultPort = 10000;

    /// <summary>The highest valid TCP port.</summary>
    private const int MaxPort = 65535;

    /// <summary>
    /// Builds the endpoint. The panel user is the server's <c>Username</c> and its password is the server's <c>ApiToken</c>;
    /// the scheme follows <c>UseSsl</c> and the host is the server's host name, so a certificate is checked against the name.
    /// </summary>
    /// <param name="server">The server of the call.</param>
    /// <returns>The endpoint, or <see langword="null"/> when the user, the password, the host name or the port is missing or unusable.</returns>
    public static VirtualminEndpoint? From(PanelServerConnection server)
    {
        if (string.IsNullOrWhiteSpace(server.Username) || string.IsNullOrWhiteSpace(server.ApiToken))
        {
            return null;
        }

        var port = server.Port ?? DefaultPort;
        if (port is < 1 or > MaxPort || Uri.CheckHostName(server.Hostname) == UriHostNameType.Unknown)
        {
            return null;
        }

        var address = new UriBuilder(server.UseSsl ? Uri.UriSchemeHttps : Uri.UriSchemeHttp, server.Hostname, port).Uri;
        return new VirtualminEndpoint(address, server.Username, server.ApiToken);
    }
}
