namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>A top-level virtual server as the panel reports it, reduced to what the host needs.</summary>
/// <param name="Name">The domain name, lower case. It is also the account reference the host stores.</param>
/// <param name="PlanName">The plan the server is on, or <see langword="null"/> when the panel does not say.</param>
/// <param name="IsDisabled"><see langword="true"/> when the server is disabled (suspended).</param>
/// <param name="DiskUsedBytes">The disk space in use in bytes, or <see langword="null"/> when not reported.</param>
/// <param name="DiskLimitBytes">
/// The disk quota in bytes, or <see langword="null"/> when unlimited or not reported.
/// </param>
/// <param name="BandwidthUsedBytes">
/// The traffic used in the current period in bytes, or <see langword="null"/> when not reported.
/// </param>
/// <param name="BandwidthLimitBytes">
/// The traffic quota in bytes, or <see langword="null"/> when unlimited or not reported.
/// </param>
/// <param name="OwnerName">The owner's Unix user name, or <see langword="null"/> when the panel does not say.</param>
/// <param name="MailboxesLimit">The mailbox limit, or <see langword="null"/> when unlimited or not reported.</param>
/// <param name="DatabasesLimit">The database limit, or <see langword="null"/> when unlimited or not reported.</param>
/// <param name="DomainsLimit">
/// The limit of sub-servers and alias servers together, or <see langword="null"/> when unlimited or not reported.
/// </param>
internal sealed record VirtualminDomain(
    string Name,
    string? PlanName,
    bool IsDisabled,
    long? DiskUsedBytes,
    long? DiskLimitBytes,
    long? BandwidthUsedBytes,
    long? BandwidthLimitBytes,
    string? OwnerName = null,
    int? MailboxesLimit = null,
    int? DatabasesLimit = null,
    int? DomainsLimit = null);
