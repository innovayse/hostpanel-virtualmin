using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// The operations that change the panel: create, suspend, unsuspend, terminate, change package and change password. Each one
/// reads the account first, so a repeat after a lost answer ends in the same state and answers a success, as the contract asks.
/// </summary>
internal sealed class VirtualminAccountWriter
{
    /// <summary>The port to the panel's remote API.</summary>
    private readonly IVirtualminApi _api;

    /// <summary>Reads the panel's accounts and plans.</summary>
    private readonly VirtualminDirectory _directory;

    /// <summary>Initializes a new instance of the <see cref="VirtualminAccountWriter"/> class.</summary>
    /// <param name="api">The port to the panel's remote API.</param>
    /// <param name="directory">Reads the panel's accounts and plans.</param>
    public VirtualminAccountWriter(IVirtualminApi api, VirtualminDirectory directory)
    {
        _api = api;
        _directory = directory;
    }

    /// <summary>Creates an account, or recognises the one an earlier attempt created under the same user name.</summary>
    /// <param name="context">The server, client, package, domain, user name and password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Created, already existing or refused.</returns>
    public Task<PanelCreateResult> CreateAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(context.Server, endpoint => CreateOnAsync(endpoint, context, ct), PanelCreateResult.Refused);
    }

    /// <summary>Disables an account.</summary>
    /// <param name="context">The server, the account and the host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused.</returns>
    public Task<PanelActionResult> SuspendAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            (endpoint, domain) => MoveToStateAsync(endpoint, domain, VirtualminCommands.DisableDomain(domain, context.Reason), found => found.IsDisabled, ct));
    }

    /// <summary>Enables a disabled account.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused.</returns>
    public Task<PanelActionResult> UnsuspendAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            (endpoint, domain) => MoveToStateAsync(endpoint, domain, VirtualminCommands.EnableDomain(domain), found => !found.IsDisabled, ct));
    }

    /// <summary>Moves an account to another plan.</summary>
    /// <param name="context">The server, the account and the new package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused (package unknown).</returns>
    public Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, context.Service, (endpoint, domain) => ChangePlanOnAsync(endpoint, domain, context.Package.Name, ct));
    }

    /// <summary>Deletes an account and its data.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied (it is gone) or refused.</returns>
    public Task<PanelActionResult> TerminateAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, context.Service, (endpoint, domain) => TerminateOnAsync(endpoint, domain, ct));
    }

    /// <summary>Sets the owner's password of an account.</summary>
    /// <param name="context">The server, the account and the new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, not found or refused.</returns>
    public Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, context.Service, (endpoint, domain) => ChangePasswordOnAsync(endpoint, domain, context.NewPassword, ct));
    }

    /// <summary>Runs an operation on the account a service names, after the account reference has been checked.</summary>
    /// <param name="server">The server of the call.</param>
    /// <param name="service">The service whose reference is the account's domain name.</param>
    /// <param name="run">The operation, given the endpoint and the normalised domain name.</param>
    /// <returns>The operation's result, or a refusal when the reference is not a domain name or the credentials are rejected.</returns>
    private static Task<PanelActionResult> OnAccountAsync(
        PanelServerConnection server,
        PanelService service,
        Func<VirtualminEndpoint, string, Task<PanelActionResult>> run)
    {
        return VirtualminAccess.RunAsync(
            server,
            endpoint => VirtualminDomainRules.TryNormalizeDomain(service.ProvisioningRef, out var domain)
                ? run(endpoint, domain)
                : Task.FromResult(PanelActionResult.Refused(PanelRefusalReason.DomainInvalid)),
            PanelActionResult.Refused);
    }

    /// <summary>The create, after the access check.</summary>
    /// <param name="endpoint">The panel to create on.</param>
    /// <param name="context">The create to carry out.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Created, already existing or refused.</returns>
    private async Task<PanelCreateResult> CreateOnAsync(VirtualminEndpoint endpoint, PanelCreateAccountContext context, CancellationToken ct)
    {
        if (!VirtualminDomainRules.IsUsername(context.Username))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
        }

        if (!VirtualminDomainRules.TryNormalizeDomain(context.DomainName, out var domain))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        if (string.IsNullOrEmpty(context.Password))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        var existing = await _directory.FindByUsernameAsync(endpoint, context.Username, ct);
        if (existing is not null)
        {
            return PanelCreateResult.AlreadyExists(existing.Name, existing.Name, endpoint.ControlPanelUrl);
        }

        var plan = await _directory.ResolvePlanAsync(endpoint, context.Package.Name, ct);
        if (plan is null)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        var command = VirtualminCommands.CreateDomain(domain, context.Username, context.Password, plan, context.Client.Email, context.Client.Name);
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (reply.Succeeded)
        {
            return PanelCreateResult.Created(domain, endpoint.ControlPanelUrl);
        }

        // The panel may have created the account and still refused the repeat of a call whose answer was lost.
        existing = await _directory.FindByUsernameAsync(endpoint, context.Username, ct);
        return existing is not null
            ? PanelCreateResult.AlreadyExists(existing.Name, existing.Name, endpoint.ControlPanelUrl)
            : PanelCreateResult.Refused(VirtualminRefusals.Classify(reply.Error));
    }

    /// <summary>The package change, after the access check and the reference check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="package">The package name the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused (package unknown).</returns>
    private async Task<PanelActionResult> ChangePlanOnAsync(VirtualminEndpoint endpoint, string domain, string package, CancellationToken ct)
    {
        var plan = await _directory.ResolvePlanAsync(endpoint, package, ct);
        if (plan is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        return await MoveToStateAsync(
            endpoint,
            domain,
            VirtualminCommands.ChangePlan(domain, plan),
            found => string.Equals(found.PlanName, plan, StringComparison.OrdinalIgnoreCase),
            ct);
    }

    /// <summary>
    /// Brings an account to a wanted state with one call. An account already in the state is a success without a call; when the
    /// call is refused the account is read again, because a lost answer or a concurrent call may have reached the state anyway.
    /// </summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="command">The call that reaches the state.</param>
    /// <param name="isInState">Tells whether an account is already in the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused.</returns>
    private async Task<PanelActionResult> MoveToStateAsync(
        VirtualminEndpoint endpoint,
        string domain,
        VirtualminCommand command,
        Func<VirtualminDomain, bool> isInState,
        CancellationToken ct)
    {
        var current = await _directory.FindDomainAsync(endpoint, domain, ct);
        if (current is null)
        {
            return PanelActionResult.NotFound();
        }

        if (isInState(current))
        {
            return PanelActionResult.AlreadyDone();
        }

        var reply = await _api.SendAsync(endpoint, command, ct);
        if (reply.Succeeded)
        {
            return PanelActionResult.Done();
        }

        var after = await _directory.FindDomainAsync(endpoint, domain, ct);
        return after is not null && isInState(after)
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Refused(VirtualminRefusals.Classify(reply.Error));
    }

    /// <summary>The terminate, after the access check and the reference check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded when removed now, already applied when it is gone, refused when it stays.</returns>
    private async Task<PanelActionResult> TerminateOnAsync(VirtualminEndpoint endpoint, string domain, CancellationToken ct)
    {
        if (await _directory.FindDomainAsync(endpoint, domain, ct) is null)
        {
            return PanelActionResult.AlreadyDone();
        }

        var reply = await _api.SendAsync(endpoint, VirtualminCommands.DeleteDomain(domain), ct);
        if (reply.Succeeded)
        {
            return PanelActionResult.Done();
        }

        // Gone after a refusal means an earlier call or a concurrent one removed it: the wanted state is reached.
        return await _directory.FindDomainAsync(endpoint, domain, ct) is null
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Refused(VirtualminRefusals.Classify(reply.Error));
    }

    /// <summary>The password change, after the access check and the reference check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="newPassword">The password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, not found or refused.</returns>
    private async Task<PanelActionResult> ChangePasswordOnAsync(VirtualminEndpoint endpoint, string domain, string newPassword, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(newPassword))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        if (await _directory.FindDomainAsync(endpoint, domain, ct) is null)
        {
            return PanelActionResult.NotFound();
        }

        var reply = await _api.SendAsync(endpoint, VirtualminCommands.ChangePassword(domain, newPassword), ct);
        return reply.Succeeded
            ? PanelActionResult.Done()
            : PanelActionResult.Refused(VirtualminRefusals.Classify(reply.Error));
    }
}
