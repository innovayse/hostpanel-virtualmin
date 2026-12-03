using System.Globalization;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>
/// Builds every remote API call the plugin makes, so the arguments of a call are spelled in exactly one place.
/// </summary>
internal static class VirtualminCommands
{
    /// <summary>The section of the info program that holds the panel's version.</summary>
    private const string HostSection = "host";

    /// <summary>Lists the names of every top-level virtual server, and nothing else about them.</summary>
    /// <returns>The call. The answer is small however many servers the panel holds, so it is the way to count them and to
    /// page through them.</returns>
    public static VirtualminCommand ListTopLevelNames()
    {
        return new VirtualminCommand(
            VirtualminProgram.ListDomains,
            [
                VirtualminParameter.Flag(VirtualminParameterNames.NameOnly),
                VirtualminParameter.Flag(VirtualminParameterNames.TopLevel),
            ]);
    }

    /// <summary>Lists several virtual servers by their domain names, with their details.</summary>
    /// <param name="domains">The domain names; the argument is repeated once for each.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand FindDomains(IReadOnlyList<string> domains)
    {
        var parameters = new List<VirtualminParameter> { VirtualminParameter.Flag(VirtualminParameterNames.Multiline) };
        parameters.AddRange(domains.Select(domain => VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)));
        return new VirtualminCommand(VirtualminProgram.ListDomains, parameters);
    }

    /// <summary>Makes a link that signs a browser in as the owner of a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand CreateLoginLink(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.CreateLoginLink,
            [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
    }

    /// <summary>Asks for the facts about the panel's host, among them the panel's version.</summary>
    /// <returns>The call.</returns>
    public static VirtualminCommand PanelInfo()
    {
        return new VirtualminCommand(
            VirtualminProgram.Info,
            [VirtualminParameter.Text(VirtualminParameterNames.Search, HostSection)]);
    }

    /// <summary>Lists one virtual server by its domain name.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand FindDomain(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.ListDomains,
            [
                VirtualminParameter.Flag(VirtualminParameterNames.Multiline),
                VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
            ]);
    }

    /// <summary>Lists the top-level virtual servers a Unix user owns.</summary>
    /// <param name="username">The owner's user name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand FindDomainsOfUser(string username)
    {
        return new VirtualminCommand(
            VirtualminProgram.ListDomains,
            [
                VirtualminParameter.Flag(VirtualminParameterNames.Multiline),
                VirtualminParameter.Flag(VirtualminParameterNames.TopLevel),
                VirtualminParameter.Text(VirtualminParameterNames.User, username),
            ]);
    }

    /// <summary>Lists the plans the panel offers.</summary>
    /// <returns>The call.</returns>
    public static VirtualminCommand ListPlans()
    {
        return new VirtualminCommand(
            VirtualminProgram.ListPlans,
            [VirtualminParameter.Flag(VirtualminParameterNames.Multiline)]);
    }

    /// <summary>
    /// Creates a top-level virtual server with its owner, on a plan, with the plan's default features and limits.
    /// </summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="username">The owner's Unix user name.</param>
    /// <param name="password">The owner's initial password.</param>
    /// <param name="plan">The plan name exactly as the panel spells it.</param>
    /// <param name="email">The owner's contact e-mail address, or <see langword="null"/> to send none.</param>
    /// <param name="description">
    /// A description of the server, or <see langword="null"/> to send none; control characters are replaced.
    /// </param>
    /// <returns>The call.</returns>
    public static VirtualminCommand CreateDomain(
        string domain,
        string username,
        string password,
        string plan,
        string? email,
        string? description)
    {
        var parameters = new List<VirtualminParameter>
        {
            VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
            VirtualminParameter.Text(VirtualminParameterNames.User, username),
            VirtualminParameter.Secret(VirtualminParameterNames.Password, password),
            VirtualminParameter.Text(VirtualminParameterNames.Plan, plan),
            VirtualminParameter.Flag(VirtualminParameterNames.LimitsFromPlan),
            VirtualminParameter.Flag(VirtualminParameterNames.DefaultFeatures),
        };

        if (!string.IsNullOrWhiteSpace(email))
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Email, email));
        }

        var cleanDescription = Clean(description);
        if (cleanDescription.Length > 0)
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Description, cleanDescription));
        }

        return new VirtualminCommand(VirtualminProgram.CreateDomain, parameters);
    }

    /// <summary>Disables a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="reason">
    /// The reason to record; control characters are replaced and a blank reason is left out.
    /// </param>
    /// <returns>The call.</returns>
    public static VirtualminCommand DisableDomain(string domain, string reason)
    {
        var parameters = new List<VirtualminParameter>
        {
            VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
        };
        var cleanReason = Clean(reason);
        if (cleanReason.Length > 0)
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Why, cleanReason));
        }

        return new VirtualminCommand(VirtualminProgram.DisableDomain, parameters);
    }

    /// <summary>Enables a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand EnableDomain(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.EnableDomain,
            [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
    }

    /// <summary>Deletes a virtual server and its data.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand DeleteDomain(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.DeleteDomain,
            [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
    }

    /// <summary>Moves a virtual server to another plan and applies that plan's limits.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="plan">The plan name exactly as the panel spells it.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand ChangePlan(string domain, string plan)
    {
        return new VirtualminCommand(
            VirtualminProgram.ModifyDomain,
            [
                VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
                VirtualminParameter.Text(VirtualminParameterNames.ApplyPlan, plan),
            ]);
    }

    /// <summary>Sets the disk and traffic quotas of a virtual server, over the limits its plan gave it.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="quotaBlocks">The disk quota in quota blocks, or <see langword="null"/> to leave it.</param>
    /// <param name="bandwidthBytes">The traffic quota in bytes, or <see langword="null"/> to leave it.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand ChangeLimits(string domain, long? quotaBlocks, long? bandwidthBytes)
    {
        var parameters = new List<VirtualminParameter>
        {
            VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
        };
        if (quotaBlocks is { } quota)
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Quota, quota.ToString(CultureInfo.InvariantCulture)));
        }

        if (bandwidthBytes is { } bandwidth)
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Bandwidth, bandwidth.ToString(CultureInfo.InvariantCulture)));
        }

        return new VirtualminCommand(VirtualminProgram.ModifyDomain, parameters);
    }

    /// <summary>Requests a Let's Encrypt certificate for a virtual server and keeps it renewed.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call. The panel checks that the domain is reachable first, so a domain that does not resolve yet does not use up the certificate authority's quota.</returns>
    public static VirtualminCommand GenerateLetsEncryptCert(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.GenerateLetsEncryptCert,
            [
                VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
                VirtualminParameter.Flag(VirtualminParameterNames.Renew),
                VirtualminParameter.Flag(VirtualminParameterNames.CheckFirst),
            ]);
    }

    /// <summary>Sets the owner's password of a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="password">The new password.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand ChangePassword(string domain, string password)
    {
        return new VirtualminCommand(
            VirtualminProgram.ModifyDomain,
            [
                VirtualminParameter.Text(VirtualminParameterNames.Domain, domain),
                VirtualminParameter.Secret(VirtualminParameterNames.Password, password),
            ]);
    }

    /// <summary>
    /// Makes a free text safe to send: control characters, line breaks included, become spaces, because the remote API
    /// turns a line break into a separate argument.
    /// </summary>
    /// <param name="text">The text from the host, or <see langword="null"/>.</param>
    /// <returns>The cleaned, trimmed text; empty when nothing is left.</returns>
    private static string Clean(string? text)
    {
        return text is null ? string.Empty : new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
    }
}
