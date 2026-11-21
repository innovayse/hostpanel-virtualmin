using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// Everything the plugin reads from the panel: the servers (accounts) it holds and the plans it offers. Read only.
/// </summary>
internal sealed class VirtualminDirectory
{
    /// <summary>The port to the panel's remote API.</summary>
    private readonly IVirtualminApi _api;

    /// <summary>Initializes a new instance of the <see cref="VirtualminDirectory"/> class.</summary>
    /// <param name="api">The port to the panel's remote API.</param>
    public VirtualminDirectory(IVirtualminApi api)
    {
        _api = api;
    }

    /// <summary>Finds one server by its domain name.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="domain">The normalised domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, or <see langword="null"/> when the panel holds none under that name.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the read for any reason but not holding the domain.
    /// </exception>
    public async Task<VirtualminDomain?> FindDomainAsync(
        VirtualminEndpoint endpoint,
        string domain,
        CancellationToken ct)
    {
        var command = VirtualminCommands.FindDomain(domain);
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (!reply.Succeeded && VirtualminNoMatch.IsNoDomain(reply.Error, domain))
        {
            return null;
        }

        return EntriesOf(reply, command)
            .Select(VirtualminDomainReader.Read)
            .FirstOrDefault(found => found.Name == domain);
    }

    /// <summary>Finds the top-level server a Unix user owns.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="username">The owner's user name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, or <see langword="null"/> when that user owns none.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the read for any reason but the user owning nothing.
    /// </exception>
    public async Task<VirtualminDomain?> FindByUsernameAsync(
        VirtualminEndpoint endpoint,
        string username,
        CancellationToken ct)
    {
        var command = VirtualminCommands.FindDomainsOfUser(username);
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (!reply.Succeeded && VirtualminNoMatch.IsNoUser(reply.Error, username))
        {
            return null;
        }

        return EntriesOf(reply, command).Select(VirtualminDomainReader.Read).FirstOrDefault();
    }

    /// <summary>
    /// Lists the names of every top-level server the panel holds. The answer is names only, so it stays small however
    /// many servers the panel holds.
    /// </summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The names in ordinal order.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the read, or answered something that is not a list of domain names.
    /// </exception>
    public async Task<IReadOnlyList<string>> ListDomainNamesAsync(VirtualminEndpoint endpoint, CancellationToken ct)
    {
        var command = VirtualminCommands.ListTopLevelNames();
        var reply = await _api.SendAsync(endpoint, command, ct);
        EnsureRead(reply, command);
        return VirtualminDomainNames.Read(reply.Output)
            ?? throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.MalformedAnswer,
                null,
                "the answer is not a list of domain names");
    }

    /// <summary>Reads the details of several servers in one call.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="domains">The normalised domain names; the caller bounds how many.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The servers the panel listed, in the order it lists them.</returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<IReadOnlyList<VirtualminDomain>> FindDomainsAsync(
        VirtualminEndpoint endpoint,
        IReadOnlyList<string> domains,
        CancellationToken ct)
    {
        var command = VirtualminCommands.FindDomains(domains);
        var reply = await _api.SendAsync(endpoint, command, ct);
        return EntriesOf(reply, command).Select(VirtualminDomainReader.Read).ToList();
    }

    /// <summary>Reads the panel's version.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The version; null when the panel has no such program or states no version, which is not a failure: the version
    /// is a courtesy.
    /// </returns>
    public async Task<string?> ReadPanelVersionAsync(VirtualminEndpoint endpoint, CancellationToken ct)
    {
        var reply = await _api.SendAsync(endpoint, VirtualminCommands.PanelInfo(), ct);
        return reply.Succeeded ? VirtualminPanelVersion.Read(reply.Output) : null;
    }

    /// <summary>
    /// Reads the plans the panel offers, the one read and parser behind both the plan lookup and the package listing.
    /// </summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// One package per plan name, in the order the panel lists them; a plan that states no name is left out and a name
    /// the panel lists twice is kept once.
    /// </returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<IReadOnlyList<PanelPackageDetails>> ListPlansAsync(VirtualminEndpoint endpoint, CancellationToken ct)
    {
        var command = VirtualminCommands.ListPlans();
        var reply = await _api.SendAsync(endpoint, command, ct);

        // A plan listing names each entry by the plan's id; the plan's name is a labelled value.
        return EntriesOf(reply, command)
            .Select(VirtualminPlanReader.Read)
            .OfType<PanelPackageDetails>()
            .DistinctBy(package => package.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Finds a plan by name, so the name sent to the panel is spelled exactly as the panel spells it. A name that
    /// equals a plan's name exactly is that plan; otherwise a name that differs only in case matches when exactly one
    /// plan fits, so two plans that differ only in case are never confused with each other.
    /// </summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="plan">The plan name the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The panel's own spelling of the plan name, or <see langword="null"/> when the panel has no such plan or the name
    /// fits several plans.
    /// </returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<string?> ResolvePlanAsync(VirtualminEndpoint endpoint, string plan, CancellationToken ct)
    {
        var names = (await ListPlansAsync(endpoint, ct)).Select(package => package.Name).ToList();
        if (names.Contains(plan, StringComparer.Ordinal))
        {
            return plan;
        }

        var sameIgnoringCase = names
            .Where(name => string.Equals(name, plan, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return sameIgnoringCase.Count == 1 ? sameIgnoringCase[0] : null;
    }

    /// <summary>Takes the entries of a list answer.</summary>
    /// <param name="reply">The panel's answer.</param>
    /// <param name="command">The list call it answers.</param>
    /// <returns>The entries; empty when nothing matched.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The answer is a failure, so nothing can be said about what the panel holds.
    /// </exception>
    private static IReadOnlyList<VirtualminEntry> EntriesOf(VirtualminReply reply, VirtualminCommand command)
    {
        EnsureRead(reply, command);
        return reply.Entries;
    }

    /// <summary>Fails when the panel refused a read.</summary>
    /// <param name="reply">The panel's answer.</param>
    /// <param name="command">The read it answers.</param>
    /// <exception cref="VirtualminPanelException">
    /// The answer is a failure, so nothing can be said about what the panel holds.
    /// </exception>
    private static void EnsureRead(VirtualminReply reply, VirtualminCommand command)
    {
        if (!reply.Succeeded)
        {
            throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.ReadRefused,
                null,
                "the panel refused a read");
        }
    }
}
