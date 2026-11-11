namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>The labels of a multi-line domain listing that this plugin reads. They are the panel's own words, so a change of wording is a change here only.</summary>
internal static class VirtualminFields
{
    /// <summary>The name of the plan the server is on.</summary>
    public const string PlanName = "Plan name";

    /// <summary>Present, with a value other than a refusal word, on a disabled server.</summary>
    public const string Disabled = "Disabled";

    /// <summary>The disk quota of the server, in quota blocks; zero or a word means unlimited.</summary>
    public const string QuotaBlocks = "Server block quota";

    /// <summary>The disk space the server uses, in quota blocks.</summary>
    public const string QuotaUsedBlocks = "Server quota used";

    /// <summary>The traffic quota of the server, in bytes; zero or a word means unlimited.</summary>
    public const string BandwidthLimit = "Bandwidth limit";

    /// <summary>The traffic the server used in the current period, in bytes.</summary>
    public const string BandwidthUsage = "Bandwidth usage";
}
