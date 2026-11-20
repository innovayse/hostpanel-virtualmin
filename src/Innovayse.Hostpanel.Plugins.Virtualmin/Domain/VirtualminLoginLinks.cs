namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Reads the link the panel prints for a browser to sign in with. The link goes to a client, so only one that leads to
/// the panel the plugin itself reached is accepted: a link to anywhere else is never passed on.
/// </summary>
internal static class VirtualminLoginLinks
{
    /// <summary>Finds the sign-in link in what the call printed.</summary>
    /// <param name="output">The text the call printed.</param>
    /// <param name="panel">The address of the panel's web interface the call was sent to.</param>
    /// <returns>
    /// The absolute link. An address the panel prints in full is accepted only when its scheme, host and port are the
    /// panel's own and it carries no user info; a path the panel prints on its own is joined to the panel's address. Null
    /// when the text holds no such link.
    /// </returns>
    public static Uri? Read(string? output, Uri panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        foreach (var line in (output ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var text = line.Trim();
            if (IsPath(text))
            {
                return new Uri(panel, text);
            }

            if (Uri.TryCreate(text, UriKind.Absolute, out var link) && IsPanelLink(link, panel))
            {
                return link;
            }
        }

        return null;
    }

    /// <summary>Tells whether a printed line is a path on the panel itself.</summary>
    /// <param name="text">The trimmed line.</param>
    /// <returns>
    /// <see langword="true"/> for one slash and then a path; not for two slashes, which would make the text an address of
    /// another host.
    /// </returns>
    private static bool IsPath(string text)
    {
        return text.Length > 1 && text[0] == '/' && text[1] is not ('/' or '\\');
    }

    /// <summary>Tells whether an address is a link to the panel the call was sent to.</summary>
    /// <param name="link">The address.</param>
    /// <param name="panel">The panel's address.</param>
    /// <returns><see langword="true"/> when scheme, host and port equal the panel's and there is no user info.</returns>
    private static bool IsPanelLink(Uri link, Uri panel)
    {
        return link.UserInfo.Length == 0
            && string.Equals(link.Scheme, panel.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(link.Host, panel.Host, StringComparison.OrdinalIgnoreCase)
            && link.Port == panel.Port;
    }
}
