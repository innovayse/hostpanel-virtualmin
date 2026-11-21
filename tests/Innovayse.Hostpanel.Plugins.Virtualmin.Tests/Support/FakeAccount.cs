namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>One virtual server held by the fake panel.</summary>
internal sealed class FakeAccount
{
    /// <summary>Gets the domain name.</summary>
    public required string Domain { get; init; }

    /// <summary>Gets the owner's Unix user name.</summary>
    public required string Username { get; init; }

    /// <summary>Gets or sets the owner's password.</summary>
    public string Password { get; set; } = "initial-pass-1";

    /// <summary>Gets or sets the plan name.</summary>
    public string Plan { get; set; } = "Basic";

    /// <summary>Gets or sets a value indicating whether the server is disabled.</summary>
    public bool Disabled { get; set; }

    /// <summary>Gets or sets the disk quota in 1 KB blocks; zero is unlimited.</summary>
    public long QuotaBlocks { get; set; }

    /// <summary>Gets or sets the disk space in use in bytes.</summary>
    public long QuotaUsedBytes { get; set; }

    /// <summary>Gets or sets the traffic quota in bytes; zero is unlimited.</summary>
    public long BandwidthLimit { get; set; }

    /// <summary>Gets or sets the traffic used in bytes.</summary>
    public long BandwidthUsage { get; set; }

    /// <summary>Gets or sets the mailbox limit; zero is unlimited.</summary>
    public int MailboxesLimit { get; set; }

    /// <summary>Gets or sets the database limit; zero is unlimited.</summary>
    public int DatabasesLimit { get; set; }

    /// <summary>Gets or sets the limit of sub-servers and alias servers together; zero is unlimited.</summary>
    public int DomainsLimit { get; set; }
}
