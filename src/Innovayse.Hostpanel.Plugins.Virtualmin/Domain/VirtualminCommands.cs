using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

/// <summary>Builds every remote API call the plugin makes, so the arguments of a call are spelled in exactly one place.</summary>
internal static class VirtualminCommands
{
    /// <summary>Lists every top-level virtual server with its details.</summary>
    /// <returns>The call.</returns>
    public static VirtualminCommand ListTopLevelDomains()
    {
        return new VirtualminCommand(
            VirtualminProgram.ListDomains,
            [VirtualminParameter.Flag(VirtualminParameterNames.Multiline), VirtualminParameter.Flag(VirtualminParameterNames.TopLevel)]);
    }

    /// <summary>Lists one virtual server by its domain name.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand FindDomain(string domain)
    {
        return new VirtualminCommand(
            VirtualminProgram.ListDomains,
            [VirtualminParameter.Flag(VirtualminParameterNames.Multiline), VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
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
        return new VirtualminCommand(VirtualminProgram.ListPlans, [VirtualminParameter.Flag(VirtualminParameterNames.Multiline)]);
    }

    /// <summary>Creates a top-level virtual server with its owner, on a plan, with the plan's default features and limits.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="username">The owner's Unix user name.</param>
    /// <param name="password">The owner's initial password.</param>
    /// <param name="plan">The plan name exactly as the panel spells it.</param>
    /// <param name="email">The owner's contact e-mail address, or <see langword="null"/> to send none.</param>
    /// <param name="description">A description of the server, or <see langword="null"/> to send none.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand CreateDomain(string domain, string username, string password, string plan, string? email, string? description)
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

        if (!string.IsNullOrWhiteSpace(description))
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Description, description));
        }

        return new VirtualminCommand(VirtualminProgram.CreateDomain, parameters);
    }

    /// <summary>Disables a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="reason">The reason to record, or an empty text to record none.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand DisableDomain(string domain, string reason)
    {
        var parameters = new List<VirtualminParameter> { VirtualminParameter.Text(VirtualminParameterNames.Domain, domain) };
        if (!string.IsNullOrWhiteSpace(reason))
        {
            parameters.Add(VirtualminParameter.Text(VirtualminParameterNames.Why, reason));
        }

        return new VirtualminCommand(VirtualminProgram.DisableDomain, parameters);
    }

    /// <summary>Enables a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand EnableDomain(string domain)
    {
        return new VirtualminCommand(VirtualminProgram.EnableDomain, [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
    }

    /// <summary>Deletes a virtual server and its data.</summary>
    /// <param name="domain">The domain name.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand DeleteDomain(string domain)
    {
        return new VirtualminCommand(VirtualminProgram.DeleteDomain, [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain)]);
    }

    /// <summary>Moves a virtual server to another plan and applies that plan's limits.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="plan">The plan name exactly as the panel spells it.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand ChangePlan(string domain, string plan)
    {
        return new VirtualminCommand(
            VirtualminProgram.ModifyDomain,
            [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain), VirtualminParameter.Text(VirtualminParameterNames.ApplyPlan, plan)]);
    }

    /// <summary>Sets the owner's password of a virtual server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="password">The new password.</param>
    /// <returns>The call.</returns>
    public static VirtualminCommand ChangePassword(string domain, string password)
    {
        return new VirtualminCommand(
            VirtualminProgram.ModifyDomain,
            [VirtualminParameter.Text(VirtualminParameterNames.Domain, domain), VirtualminParameter.Secret(VirtualminParameterNames.Password, password)]);
    }
}
