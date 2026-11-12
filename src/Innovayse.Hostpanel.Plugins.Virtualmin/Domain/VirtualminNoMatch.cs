namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Recognises the one failure of a list call that means "nothing matches" rather than "the call failed". The panel's
/// <c>list-domains</c> does not answer an empty list for a name or user it does not hold: it fails, with the text its
/// source prints. In the panel's <c>virtual-server-lib-funcs.pl</c>, <c>get_domains_by_names_users</c> calls the usage
/// function with <c>Virtual server $domain does not exist</c> for a missing domain and
/// <c>No top-level domain owned by $uname exists</c> for a missing user; the remote API reports the first non-blank
/// line of the output as the error. Every other failure stays a failure.
/// </summary>
internal static class VirtualminNoMatch
{
    /// <summary>Tells whether an error is the panel's answer for a domain it does not hold.</summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <param name="domain">The domain name that was asked for.</param>
    /// <returns>
    /// <see langword="true"/> when the text is exactly the panel's missing-domain sentence for that domain.
    /// </returns>
    public static bool IsNoDomain(string? error, string domain)
    {
        return Matches(error, $"Virtual server {domain} does not exist");
    }

    /// <summary>Tells whether an error is the panel's answer for a user that owns no top-level domain.</summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <param name="username">The user name that was asked for.</param>
    /// <returns>
    /// <see langword="true"/> when the text is exactly the panel's missing-owner sentence for that user.
    /// </returns>
    public static bool IsNoUser(string? error, string username)
    {
        return Matches(error, $"No top-level domain owned by {username} exists");
    }

    /// <summary>Compares an error with an expected sentence, ignoring surrounding blanks.</summary>
    /// <param name="error">The panel's error text, or <see langword="null"/>.</param>
    /// <param name="expected">The sentence the panel prints.</param>
    /// <returns><see langword="true"/> when they are the same sentence.</returns>
    private static bool Matches(string? error, string expected)
    {
        return string.Equals(error?.Trim(), expected, StringComparison.Ordinal);
    }
}
