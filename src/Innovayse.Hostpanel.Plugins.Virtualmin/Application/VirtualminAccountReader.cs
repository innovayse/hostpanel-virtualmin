using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>The operations that only read the panel: resource usage and the listing of accounts and packages.</summary>
internal sealed class VirtualminAccountReader
{
    /// <summary>
    /// How many accounts one page of the listing holds. The details of a page are read in one call, so this bounds the
    /// size of that answer as well as what the host reconciles at once.
    /// </summary>
    public const int ListPageSize = 100;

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
    /// Lists the accounts the panel holds, one page at a time. The names of every server are read first (a small
    /// answer however many there are), then the details of one page of them, so no answer grows with the server.
    /// </summary>
    /// <param name="context">The server and the cursor: the last domain name of the previous page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page or a refusal.</returns>
    public Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => ListOnAsync(endpoint, context, ct),
            PanelAccountListResult.Refused);
    }

    /// <summary>Lists the plans the panel offers as packages, with the limits the panel states for them.</summary>
    /// <param name="context">The server whose plans are wanted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The packages, one per plan name, or a refusal.</returns>
    public Task<ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>> ListPackagesAsync(
        PanelListPackagesContext context,
        CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            async endpoint => ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Done(
                await _directory.ListPlansAsync(endpoint, ct)),
            ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Refused);
    }

    /// <summary>Reads one account by its reference.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account, not found or refused.</returns>
    public Task<ValueResult<PanelAccount, PanelRefusalReason>> GetAccountAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            async endpoint =>
            {
                if (!VirtualminDomainRules.TryNormalizeDomain(context.Service.ProvisioningRef, out var domain))
                {
                    return ValueResult<PanelAccount, PanelRefusalReason>.Refused(PanelRefusalReason.DomainInvalid);
                }

                var found = await _directory.FindDomainAsync(endpoint, domain, ct);
                return found is null
                    ? ValueResult<PanelAccount, PanelRefusalReason>.NotFound()
                    : ValueResult<PanelAccount, PanelRefusalReason>.Done(ToAccount(endpoint, found));
            },
            ValueResult<PanelAccount, PanelRefusalReason>.Refused);
    }

    /// <summary>Describes a virtual server as the host's account record, the one shape the listing and the single read share.</summary>
    /// <param name="endpoint">The panel the server lives on.</param>
    /// <param name="domain">The server as the panel holds it.</param>
    /// <returns>The account: reference and domain are the domain name.</returns>
    private static PanelAccount ToAccount(VirtualminEndpoint endpoint, VirtualminDomain domain)
    {
        return new PanelAccount(
            domain.Name,
            domain.Name,
            domain.IsDisabled ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
            domain.PlanName,
            endpoint.ControlPanelUrl);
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

        // The listing states limits only; the counts in use and the inode quota are not in it, so they stay absent.
        return PanelUsageResult.Read(new PanelUsage(
            found.DiskUsedBytes,
            found.DiskLimitBytes,
            found.BandwidthUsedBytes,
            found.BandwidthLimitBytes,
            _timeProvider.GetUtcNow())
        {
            MailboxesLimit = found.MailboxesLimit,
            DatabasesLimit = found.DatabasesLimit,
            DomainsLimit = found.DomainsLimit,
        });
    }

    /// <summary>The listing, after the access check.</summary>
    /// <param name="endpoint">The panel to list.</param>
    /// <param name="context">
    /// The listing asked for: its cursor is the last domain name of the previous page, or <see langword="null"/> for
    /// the first page, and its level is the kind of account wanted.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The page of the accounts that sort after the cursor, with the last name as the next cursor when more follow; a
    /// refusal for a reseller level, which the plugin does not serve, and for a cursor that is not a domain name, which
    /// the plugin never returned.
    /// </returns>
    private async Task<PanelAccountListResult> ListOnAsync(
        VirtualminEndpoint endpoint,
        PanelListAccountsContext context,
        CancellationToken ct)
    {
        if (!VirtualminAccountLevels.IsSupported(context.Level))
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var after = string.Empty;
        if (context.Cursor is not null && !VirtualminDomainRules.TryNormalizeDomain(context.Cursor, out after))
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var names = (await _directory.ListDomainNamesAsync(endpoint, ct))
            .Where(name => string.CompareOrdinal(name, after) > 0)
            .ToList();
        var page = names.Take(ListPageSize).ToList();
        if (page.Count == 0)
        {
            return PanelAccountListResult.Page([], null);
        }

        var accounts = (await _directory.FindDomainsAsync(endpoint, page, ct))
            .OrderBy(domain => domain.Name, StringComparer.Ordinal)
            .Select(domain => ToAccount(endpoint, domain))
            .ToList();
        return PanelAccountListResult.Page(accounts, names.Count > page.Count ? page[^1] : null);
    }
}
