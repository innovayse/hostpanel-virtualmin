using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// The operations that show a client how to enter the panel: the single sign-on link and the login details. Both only
/// read: nothing on the panel changes.
/// </summary>
internal sealed class VirtualminAccountLogins
{
    /// <summary>The port to the panel's remote API.</summary>
    private readonly IVirtualminApi _api;

    /// <summary>Reads the panel's accounts.</summary>
    private readonly VirtualminDirectory _directory;

    /// <summary>Initializes a new instance of the <see cref="VirtualminAccountLogins"/> class.</summary>
    /// <param name="api">The port to the panel's remote API.</param>
    /// <param name="directory">Reads the panel's accounts.</param>
    public VirtualminAccountLogins(IVirtualminApi api, VirtualminDirectory directory)
    {
        _api = api;
        _directory = directory;
    }

    /// <summary>Asks the panel for a link that signs a browser in as the owner of the account.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The link; not found for an account the panel does not hold; not supported when the panel has no
    /// <c>create-login-link</c> program (an older Virtualmin); refused when the panel refuses the call or prints no link
    /// that leads to itself.
    /// </returns>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => CreateLinkOnAsync(endpoint, context.Service, ct),
            PanelSsoResult.Refused);
    }

    /// <summary>Reads how the client signs in to the panel for an account.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The owner's user name, the domain, the server's address and the panel's sign-in address; no password, because
    /// the panel never reveals one. Not found for an account the panel does not hold.
    /// </returns>
    public Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> GetLoginDetailsAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => LoginDetailsOnAsync(endpoint, context, ct),
            ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused);
    }

    /// <summary>The link, after the access check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="service">The service whose reference is the account's domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link, not found, not supported or refused.</returns>
    private async Task<PanelSsoResult> CreateLinkOnAsync(
        VirtualminEndpoint endpoint,
        PanelService service,
        CancellationToken ct)
    {
        if (!VirtualminDomainRules.TryNormalizeDomain(service.ProvisioningRef, out var domain))
        {
            return PanelSsoResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        if (await _directory.FindDomainAsync(endpoint, domain, ct) is null)
        {
            return PanelSsoResult.NotFound();
        }

        // The panel's own text of a refusal is not read: only a link that leads to the panel itself is passed on.
        VirtualminReply reply;
        try
        {
            reply = await _api.SendAsync(endpoint, VirtualminCommands.CreateLoginLink(domain), ct);
        }
        catch (VirtualminPanelException ex) when (ex.Kind == VirtualminFailureKind.ProgramMissing)
        {
            // A Virtualmin older than the program cannot sign anyone in: the host shows the login address instead.
            return PanelSsoResult.NotSupported();
        }

        return reply.Succeeded && VirtualminLoginLinks.Read(reply.Output, endpoint.BaseAddress) is { } link
            ? PanelSsoResult.Issued(link.AbsoluteUri)
            : PanelSsoResult.Refused(PanelRefusalReason.Other);
    }

    /// <summary>The login details, after the access check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The details, not found or refused.</returns>
    private async Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> LoginDetailsOnAsync(
        VirtualminEndpoint endpoint,
        PanelAccountContext context,
        CancellationToken ct)
    {
        if (!VirtualminDomainRules.TryNormalizeDomain(context.Service.ProvisioningRef, out var domain))
        {
            return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(PanelRefusalReason.DomainInvalid);
        }

        var found = await _directory.FindDomainAsync(endpoint, domain, ct);
        if (found is null)
        {
            return ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound();
        }

        // The details name the user the owner signs in with; a listing that does not say has none to show.
        return string.IsNullOrWhiteSpace(found.OwnerName)
            ? ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(PanelRefusalReason.Other)
            : ValueResult<PanelLoginDetails, PanelRefusalReason>.Done(new PanelLoginDetails(
                found.OwnerName,
                null,
                found.Name,
                context.Server.IpAddress,
                endpoint.ControlPanelUrl));
    }
}
