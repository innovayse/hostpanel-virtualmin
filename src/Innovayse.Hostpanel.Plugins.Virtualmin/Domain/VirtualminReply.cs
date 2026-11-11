namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>What the panel answered to one call it understood.</summary>
/// <param name="Succeeded"><see langword="true"/> when the panel carried the call out.</param>
/// <param name="Error">
/// The panel's own error text for a failed call. For the log only: it may name a user or a domain, so it is never
/// returned to the host.
/// </param>
/// <param name="Entries">
/// The entries a list call returned; empty for any other call and for a list with no match.
/// </param>
internal sealed record VirtualminReply(bool Succeeded, string? Error, IReadOnlyList<VirtualminEntry> Entries)
{
    /// <summary>Builds the answer for a call the panel carried out.</summary>
    /// <param name="entries">The entries the call returned.</param>
    /// <returns>A succeeded reply.</returns>
    public static VirtualminReply Success(IReadOnlyList<VirtualminEntry> entries)
    {
        return new VirtualminReply(true, null, entries);
    }

    /// <summary>Builds the answer for a call the panel refused.</summary>
    /// <param name="error">The panel's error text, or <see langword="null"/> when it gave none.</param>
    /// <returns>A failed reply with no entries.</returns>
    public static VirtualminReply Failure(string? error)
    {
        return new VirtualminReply(false, error, []);
    }
}
