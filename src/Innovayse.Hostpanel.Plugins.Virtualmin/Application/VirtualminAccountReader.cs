using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>The operations that only read the panel: resource usage and the listing of accounts.</summary>
internal sealed class VirtualminAccountReader
{
    /// <summary>Reads the panel's accounts and plans.</summary>
    private readonly VirtualminDirectory _directory;

    /// <summary>Stamps the moment the usage figures were read.</summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="VirtualminAccountReader"/> class.</summary>
    /// <param name="directory">Reads the panel's accounts and plans.</param>
    /// <param name="timeProvider">Stamps the moment the usage figures were read.</param>
    public VirtualminAccountReader(VirtualminDirectory directory, TimeProvider timeProvider)
    {
        _directory = directory;
        _timeProvider = timeProvider;
    }

    /// <summary>Reads the disk and traffic figures of an account.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, not found or refused.</returns>
    public Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => GetUsageOnAsync(endpoint, context.Service, ct),
            PanelUsageResult.Refused);
    }

    /// <summary>
    /// Lists the accounts the panel holds. The panel answers them all at once, so there is one page and no cursor.
    /// </summary>
    /// <param name="context">
    /// The server and the cursor; a cursor can only be a stale one, because no page ever names a next one.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page or a refusal.</returns>
    public Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => ListOnAsync(endpoint, context.Cursor, ct),
            PanelAccountListResult.Refused);
    }

    /// <summary>The usage read, after the access check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="service">The service whose reference is the account's domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, not found or refused.</returns>
    private async Task<PanelUsageResult> GetUsageOnAsync(
        VirtualminEndpoint endpoint,
        PanelService service,
        CancellationToken ct)
    {
        if (!VirtualminDomainRules.TryNormalizeDomain(service.ProvisioningRef, out var domain))
        {
            return PanelUsageResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        var found = await _directory.FindDomainAsync(endpoint, domain, ct);
        if (found is null)
        {
            return PanelUsageResult.NotFound();
        }

        return PanelUsageResult.Read(new PanelUsage(
            found.DiskUsedBytes,
            found.DiskLimitBytes,
            found.BandwidthUsedBytes,
            found.BandwidthLimitBytes,
            _timeProvider.GetUtcNow()));
    }

    /// <summary>The listing, after the access check.</summary>
    /// <param name="endpoint">The panel to list.</param>
    /// <param name="cursor">The cursor of the request; any value means every account was already returned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The only page, or an empty last page for a cursor.</returns>
    private async Task<PanelAccountListResult> ListOnAsync(
        VirtualminEndpoint endpoint,
        string? cursor,
        CancellationToken ct)
    {
        if (cursor is not null)
        {
            return PanelAccountListResult.Page([], null);
        }

        var domains = await _directory.ListDomainsAsync(endpoint, ct);
        var accounts = domains
            .Select(domain => new PanelAccount(
                domain.Name,
                domain.Name,
                domain.IsDisabled ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
                domain.PlanName,
                endpoint.ControlPanelUrl))
            .ToList();
        return PanelAccountListResult.Page(accounts, null);
    }
}
