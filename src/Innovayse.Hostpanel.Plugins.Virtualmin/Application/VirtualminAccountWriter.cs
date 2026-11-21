using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// The operations that change the panel: create, suspend, unsuspend, terminate, change package and change password.
/// Each one reads the account first, so a repeat after a lost answer ends in the same state and answers a success, as
/// the contract asks. A refusal is reported only when the plugin recognises it as final; any other refusal is an
/// unknown outcome and throws, so the host retries instead of being told something the plugin guessed.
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

    /// <summary>
    /// Creates an account, or recognises the one an earlier attempt created. An account the owner already holds under
    /// another domain than the requested one is not the host's earlier attempt, so that create is refused as a user
    /// name problem.
    /// </summary>
    /// <param name="context">The server, client, package, domain, user name and password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Created, already existing or refused.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the create for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelCreateResult> CreateAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        return VirtualminAccess.RunAsync(
            context.Server,
            endpoint => CreateOnAsync(endpoint, context, ct),
            PanelCreateResult.Refused);
    }

    /// <summary>Disables an account.</summary>
    /// <param name="context">The server, the account and the host's reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the call for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelActionResult> SuspendAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return OnExistingAccountAsync(
            context.Server,
            context.Service,
            (endpoint, current) => MoveToStateAsync(
                endpoint,
                current,
                VirtualminCommands.DisableDomain(current.Name, context.Reason),
                found => found.IsDisabled,
                ct),
            ct);
    }

    /// <summary>Enables a disabled account.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the call for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelActionResult> UnsuspendAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnExistingAccountAsync(
            context.Server,
            context.Service,
            (endpoint, current) => MoveToStateAsync(
                endpoint,
                current,
                VirtualminCommands.EnableDomain(current.Name),
                found => !found.IsDisabled,
                ct),
            ct);
    }

    /// <summary>
    /// Moves an account to another plan. The account is read first: one already on the plan is a success even when the
    /// panel no longer offers that plan, and the plan list is read only for an account that has to move.
    /// </summary>
    /// <param name="context">The server, the account and the new package.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, not found or refused (package unknown).</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the call for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnExistingAccountAsync(
            context.Server,
            context.Service,
            (endpoint, current) => ChangePlanOnAsync(endpoint, current, context.Package.Name, ct),
            ct);
    }

    /// <summary>Deletes an account and its data.</summary>
    /// <param name="context">The server and the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied (it is gone) or refused.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the delete for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelActionResult> TerminateAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            (endpoint, domain) => TerminateOnAsync(endpoint, domain, ct));
    }

    /// <summary>Sets the owner's password of an account.</summary>
    /// <param name="context">The server, the account and the new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, not found or refused.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel refused the call for a reason the plugin does not recognise.
    /// </exception>
    public Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            context.Service,
            (endpoint, domain) => ChangePasswordOnAsync(endpoint, domain, context.NewPassword, ct));
    }

    /// <summary>
    /// Builds the reason of a refusal, or fails when the plugin does not recognise the panel's text as a final refusal.
    /// </summary>
    /// <param name="reply">The panel's failed answer.</param>
    /// <param name="command">The call that was refused.</param>
    /// <returns>The reason to report to the host.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The refusal is not recognised, so the outcome is unknown and the host must retry.
    /// </exception>
    private static PanelRefusalReason Refusal(VirtualminReply reply, VirtualminCommand command)
    {
        return VirtualminRefusals.Classify(reply.Error, command)
            ?? throw new VirtualminPanelException(
                command.Program,
                VirtualminFailureKind.UnrecognisedRefusal,
                null,
                "the panel refused the call for a reason the plugin does not recognise");
    }

    /// <summary>
    /// Runs an operation on the account a service names, after the account reference has been checked.
    /// </summary>
    /// <param name="server">The server of the call.</param>
    /// <param name="service">The service whose reference is the account's domain name.</param>
    /// <param name="run">The operation, given the endpoint and the normalised domain name.</param>
    /// <returns>
    /// The operation's result, or a refusal when the reference is not a domain name or the server cannot be used.
    /// </returns>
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

    /// <summary>Answers a create for a user name that already owns an account.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="existing">The account the user name owns.</param>
    /// <param name="requestedDomain">The domain the create asked for.</param>
    /// <returns>
    /// Already existing when the account is for the requested domain, which is the host's own earlier attempt;
    /// otherwise refused as a user name problem, because the name belongs to another account.
    /// </returns>
    private static PanelCreateResult OwnedAccount(
        VirtualminEndpoint endpoint,
        VirtualminDomain existing,
        string requestedDomain)
    {
        return existing.Name == requestedDomain
            ? PanelCreateResult.AlreadyExists(existing.Name, existing.Name, endpoint.ControlPanelUrl)
            : PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
    }

    /// <summary>
    /// Tells whether an account is on a plan. The names are compared exactly: the plan name the caller holds is either
    /// the panel's own spelling or has been resolved to it.
    /// </summary>
    /// <param name="account">The account as the panel holds it.</param>
    /// <param name="plan">The plan name.</param>
    /// <returns><see langword="true"/> when the account's plan has exactly that name.</returns>
    private static bool IsOnPlan(VirtualminDomain account, string plan)
    {
        return string.Equals(account.PlanName, plan, StringComparison.Ordinal);
    }

    /// <summary>
    /// Reads the account a service names and runs an operation on it; an account the panel does not hold is not found.
    /// </summary>
    /// <param name="server">The server of the call.</param>
    /// <param name="service">The service whose reference is the account's domain name.</param>
    /// <param name="run">The operation, given the endpoint and the account as the panel holds it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The operation's result, not found, or a refusal when the reference is not a domain name or the server cannot be
    /// used.
    /// </returns>
    private Task<PanelActionResult> OnExistingAccountAsync(
        PanelServerConnection server,
        PanelService service,
        Func<VirtualminEndpoint, VirtualminDomain, Task<PanelActionResult>> run,
        CancellationToken ct)
    {
        return OnAccountAsync(
            server,
            service,
            async (endpoint, domain) =>
            {
                var current = await _directory.FindDomainAsync(endpoint, domain, ct);
                return current is null ? PanelActionResult.NotFound() : await run(endpoint, current);
            });
    }

    /// <summary>The create, after the access check.</summary>
    /// <param name="endpoint">The panel to create on.</param>
    /// <param name="context">The create to carry out.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Created, already existing or refused.</returns>
    private async Task<PanelCreateResult> CreateOnAsync(
        VirtualminEndpoint endpoint,
        PanelCreateAccountContext context,
        CancellationToken ct)
    {
        // A reseller is not an account the plugin can create; the contract forbids a user account in its place.
        if (!VirtualminAccountLevels.IsSupported(context.Level))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        if (!VirtualminDomainRules.IsUsername(context.Username))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.UsernameInvalid);
        }

        if (!VirtualminDomainRules.TryNormalizeDomain(context.DomainName, out var domain))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.DomainInvalid);
        }

        if (!VirtualminDomainRules.IsPassword(context.Password))
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        var existing = await _directory.FindByUsernameAsync(endpoint, context.Username, ct);
        if (existing is not null)
        {
            return OwnedAccount(endpoint, existing, domain);
        }

        var plan = await _directory.ResolvePlanAsync(endpoint, context.Package.Name, ct);
        if (plan is null)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        // The e-mail address is optional contact data: an address that is clearly not one is left out.
        var email = VirtualminDomainRules.IsEmail(context.Client.Email) ? context.Client.Email : null;
        var command = VirtualminCommands.CreateDomain(
            domain,
            context.Username,
            context.Password,
            plan,
            email,
            context.Client.Name);
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (reply.Succeeded)
        {
            return PanelCreateResult.Created(domain, endpoint.ControlPanelUrl);
        }

        // The panel may have created the account and still refused the repeat of a call whose answer was lost.
        existing = await _directory.FindByUsernameAsync(endpoint, context.Username, ct);
        return existing is not null
            ? OwnedAccount(endpoint, existing, domain)
            : PanelCreateResult.Refused(Refusal(reply, command));
    }

    /// <summary>The package change for an account that exists.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="current">The account as the panel holds it.</param>
    /// <param name="package">The package name the host holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied, or refused (package unknown).</returns>
    private async Task<PanelActionResult> ChangePlanOnAsync(
        VirtualminEndpoint endpoint,
        VirtualminDomain current,
        string package,
        CancellationToken ct)
    {
        if (IsOnPlan(current, package))
        {
            return PanelActionResult.AlreadyDone();
        }

        var plan = await _directory.ResolvePlanAsync(endpoint, package, ct);
        if (plan is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.PackageUnknown);
        }

        return await MoveToStateAsync(
            endpoint,
            current,
            VirtualminCommands.ChangePlan(current.Name, plan),
            found => IsOnPlan(found, plan),
            ct);
    }

    /// <summary>
    /// Brings an account to a wanted state with one call. An account already in the state is a success without a call;
    /// when the call is refused the account is read again, because a lost answer or a concurrent call may have reached
    /// the state anyway.
    /// </summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="current">The account as the panel holds it.</param>
    /// <param name="command">The call that reaches the state.</param>
    /// <param name="isInState">Tells whether an account is already in the wanted state.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, already applied or refused.</returns>
    private async Task<PanelActionResult> MoveToStateAsync(
        VirtualminEndpoint endpoint,
        VirtualminDomain current,
        VirtualminCommand command,
        Func<VirtualminDomain, bool> isInState,
        CancellationToken ct)
    {
        if (isInState(current))
        {
            return PanelActionResult.AlreadyDone();
        }

        var reply = await _api.SendAsync(endpoint, command, ct);
        if (reply.Succeeded)
        {
            return PanelActionResult.Done();
        }

        var after = await _directory.FindDomainAsync(endpoint, current.Name, ct);
        return after is not null && isInState(after)
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Refused(Refusal(reply, command));
    }

    /// <summary>The terminate, after the access check and the reference check.</summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Succeeded when removed now, already applied when it is gone, refused when it stays for a recognised reason.
    /// </returns>
    private async Task<PanelActionResult> TerminateOnAsync(
        VirtualminEndpoint endpoint,
        string domain,
        CancellationToken ct)
    {
        if (await _directory.FindDomainAsync(endpoint, domain, ct) is null)
        {
            return PanelActionResult.AlreadyDone();
        }

        var command = VirtualminCommands.DeleteDomain(domain);
        var reply = await _api.SendAsync(endpoint, command, ct);
        if (reply.Succeeded)
        {
            return PanelActionResult.Done();
        }

        // Gone after a refusal means an earlier call or a concurrent one removed it: the wanted state is reached.
        return await _directory.FindDomainAsync(endpoint, domain, ct) is null
            ? PanelActionResult.AlreadyDone()
            : PanelActionResult.Refused(Refusal(reply, command));
    }

    /// <summary>
    /// The password change, after the access check and the reference check. The account is looked up before the
    /// password is judged, so an account the panel does not hold is not found whatever password was sent.
    /// </summary>
    /// <param name="endpoint">The panel the account lives on.</param>
    /// <param name="domain">The account's domain name.</param>
    /// <param name="newPassword">The password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Succeeded, not found or refused.</returns>
    private async Task<PanelActionResult> ChangePasswordOnAsync(
        VirtualminEndpoint endpoint,
        string domain,
        string newPassword,
        CancellationToken ct)
    {
        if (await _directory.FindDomainAsync(endpoint, domain, ct) is null)
        {
            return PanelActionResult.NotFound();
        }

        if (!VirtualminDomainRules.IsPassword(newPassword))
        {
            return PanelActionResult.Refused(PanelRefusalReason.PasswordRejected);
        }

        var command = VirtualminCommands.ChangePassword(domain, newPassword);
        var reply = await _api.SendAsync(endpoint, command, ct);
        return reply.Succeeded
            ? PanelActionResult.Done()
            : PanelActionResult.Refused(Refusal(reply, command));
    }
}
