namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>The argument names of the remote API programs this plugin calls.</summary>
internal static class VirtualminParameterNames
{
    /// <summary>The virtual server's domain name.</summary>
    public const string Domain = "domain";

    /// <summary>The owner's Unix user name; for a list it selects the servers that user owns.</summary>
    public const string User = "user";

    /// <summary>The owner's password.</summary>
    public const string Password = "pass";

    /// <summary>The plan a new server is created on.</summary>
    public const string Plan = "plan";

    /// <summary>Takes the quotas and limits of the chosen plan for a new server.</summary>
    public const string LimitsFromPlan = "limits-from-plan";

    /// <summary>Switches on the features the plan enables by default.</summary>
    public const string DefaultFeatures = "default-features";

    /// <summary>The contact e-mail address of the owner.</summary>
    public const string Email = "email";

    /// <summary>A free-text description of the server.</summary>
    public const string Description = "desc";

    /// <summary>The reason shown for a disabled server.</summary>
    public const string Why = "why";

    /// <summary>Moves an existing server to another plan and applies that plan's limits.</summary>
    public const string ApplyPlan = "apply-plan";

    /// <summary>Asks a list program for the full details of each entry.</summary>
    public const string Multiline = "multiline";

    /// <summary>Limits a list to servers that are not sub-servers of another.</summary>
    public const string TopLevel = "toplevel";

    /// <summary>Asks a list program for the names only, one to a line.</summary>
    public const string NameOnly = "name-only";

    /// <summary>Limits the answer of the info program to one section.</summary>
    public const string Search = "search";

    /// <summary>The disk quota of a server, in quota blocks.</summary>
    public const string Quota = "quota";

    /// <summary>The traffic quota of a server, in bytes.</summary>
    public const string Bandwidth = "bw";

    /// <summary>Renews a certificate automatically as it nears expiry.</summary>
    public const string Renew = "renew";

    /// <summary>Checks that the domain is reachable from the Internet before a certificate is requested.</summary>
    public const string CheckFirst = "check-first";
}
