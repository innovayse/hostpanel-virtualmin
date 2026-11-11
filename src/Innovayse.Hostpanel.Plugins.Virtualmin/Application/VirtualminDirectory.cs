using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>Everything the plugin reads from the panel: the servers (accounts) it holds and the plans it offers. Read only.</summary>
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
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<VirtualminDomain?> FindDomainAsync(VirtualminEndpoint endpoint, string domain, CancellationToken ct)
    {
        var entries = await ReadAsync(endpoint, VirtualminCommands.FindDomain(domain), ct);
        return entries.Select(VirtualminDomainReader.Read).FirstOrDefault(found => found.Name == domain);
    }

    /// <summary>Finds the top-level server a Unix user owns.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="username">The owner's user name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, or <see langword="null"/> when that user owns none.</returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<VirtualminDomain?> FindByUsernameAsync(VirtualminEndpoint endpoint, string username, CancellationToken ct)
    {
        var entries = await ReadAsync(endpoint, VirtualminCommands.FindDomainsOfUser(username), ct);
        return entries.Select(VirtualminDomainReader.Read).FirstOrDefault();
    }

    /// <summary>Lists every top-level server the panel holds.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The servers, in the order the panel lists them.</returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<IReadOnlyList<VirtualminDomain>> ListDomainsAsync(VirtualminEndpoint endpoint, CancellationToken ct)
    {
        var entries = await ReadAsync(endpoint, VirtualminCommands.ListTopLevelDomains(), ct);
        return entries.Select(VirtualminDomainReader.Read).ToList();
    }

    /// <summary>Finds a plan by name, so the name sent to the panel is spelled exactly as the panel spells it.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="plan">The plan name the host holds; compared without regard to case.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The panel's own spelling of the plan name, or <see langword="null"/> when the panel has no such plan.</returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read.</exception>
    public async Task<string?> ResolvePlanAsync(VirtualminEndpoint endpoint, string plan, CancellationToken ct)
    {
        var entries = await ReadAsync(endpoint, VirtualminCommands.ListPlans(), ct);
        return entries.Select(entry => entry.Name).FirstOrDefault(name => string.Equals(name, plan, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Sends a list call and returns its entries.</summary>
    /// <param name="endpoint">The panel to ask.</param>
    /// <param name="command">The list call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The entries; empty when nothing matched.</returns>
    /// <exception cref="VirtualminPanelException">The panel refused the read, so nothing can be said about what it holds.</exception>
    private async Task<IReadOnlyList<VirtualminEntry>> ReadAsync(VirtualminEndpoint endpoint, VirtualminCommand command, CancellationToken ct)
    {
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (!reply.Succeeded)
        {
            throw new VirtualminPanelException(command.Program, null, "the panel refused a read");
        }

        return reply.Entries;
    }
}
