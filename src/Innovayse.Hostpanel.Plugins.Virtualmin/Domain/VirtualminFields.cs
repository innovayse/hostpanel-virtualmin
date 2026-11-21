namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// The labels of a multi-line listing that this plugin reads, as the JSON form of the remote API spells them: the
/// panel's printed label in lower case with each space replaced by an underscore (<c>convert_remote_format</c> in the
/// panel's <c>json-lib.pl</c>). The printed labels come from <c>list-domains.pl</c> and <c>list-plans.pl</c> of the
/// panel's source.
/// </summary>
internal static class VirtualminFields
{
    /// <summary>The name of the plan a server is on (printed as <c>Plan</c>).</summary>
    public const string PlanName = "plan";

    /// <summary>Present, with a text that says why, on a disabled server (printed as <c>Disabled</c>).</summary>
    public const string Disabled = "disabled";

    /// <summary>
    /// The disk quota of a server or of a plan in quota blocks, or the word <c>Unlimited</c> (printed as
    /// <c>Server block quota</c> in both listings).
    /// </summary>
    public const string QuotaBlocks = "server_block_quota";

    /// <summary>The disk space a server uses, in bytes (printed as <c>Server byte quota used</c>).</summary>
    public const string QuotaUsedBytes = "server_byte_quota_used";

    /// <summary>
    /// The traffic quota of a server in bytes, or the word <c>Unlimited</c> (printed as <c>Bandwidth byte limit</c>).
    /// </summary>
    public const string BandwidthByteLimit = "bandwidth_byte_limit";

    /// <summary>
    /// The traffic a server used in the current period, in bytes (printed as <c>Bandwidth byte usage</c>).
    /// </summary>
    public const string BandwidthByteUsage = "bandwidth_byte_usage";

    /// <summary>
    /// The name of a plan; a plan listing names each entry by the plan's id (printed as <c>Name</c>).
    /// </summary>
    public const string PlanEntryName = "name";

    /// <summary>The owner's Unix user name, the one the owner signs in with (printed as <c>Username</c>).</summary>
    public const string Username = "username";

    /// <summary>
    /// The mailbox limit of a server, the number of mailboxes its owner may have, or the word <c>Unlimited</c> (printed
    /// as <c>Maximum mailboxes</c>). Only a top-level server states it.
    /// </summary>
    public const string MaximumMailboxes = "maximum_mailboxes";

    /// <summary>
    /// The database limit of a server, or the word <c>Unlimited</c> (printed as <c>Maximum databases</c>). Only a
    /// top-level server states it.
    /// </summary>
    public const string MaximumDatabases = "maximum_databases";

    /// <summary>
    /// The limit of sub-servers and alias servers a server's owner may create together, which is the domain limit the
    /// panel's forms call "sub-servers and aliases"; a number, <c>Unlimited</c> or <c>Cannot create</c> (printed as
    /// <c>Maximum sub-servers</c>). Only a top-level server states it.
    /// </summary>
    public const string MaximumSubServers = "maximum_sub-servers";

    /// <summary>
    /// The mailbox limit of a plan, or the word <c>Unlimited</c> (printed as <c>Maximum mailbox</c>, the plan's limit
    /// kind <c>mailbox</c> in <c>list-plans.pl</c>).
    /// </summary>
    public const string PlanMaximumMailboxes = "maximum_mailbox";

    /// <summary>
    /// The database limit of a plan, or the word <c>Unlimited</c> (printed as <c>Maximum dbs</c>, the plan's limit kind
    /// <c>dbs</c> in <c>list-plans.pl</c>).
    /// </summary>
    public const string PlanMaximumDatabases = "maximum_dbs";

    /// <summary>
    /// The limit of sub-servers and alias servers of a plan together, or the word <c>Unlimited</c> (printed as
    /// <c>Maximum doms</c>, the plan's limit kind <c>doms</c> in <c>list-plans.pl</c>).
    /// </summary>
    public const string PlanMaximumDomains = "maximum_doms";
}
