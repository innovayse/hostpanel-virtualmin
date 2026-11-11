using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// Runs an operation against a server and turns "the plugin cannot act on this server" into the refusal the contract
/// names, in one place for every operation, so no operation repeats the check or the catch.
/// </summary>
internal static class VirtualminAccess
{
    /// <summary>
    /// Builds the endpoint and runs the operation. A server record the plugin cannot sign in with is a refusal for
    /// another reason, because nothing was wrong with the user's rights. A panel whose remote API refuses to run
    /// commands for the user is an access-denied refusal. Rejected credentials are not a refusal: they leave the
    /// operation unfinished and the failure reaches the host.
    /// </summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="server">The server of the call.</param>
    /// <param name="run">The operation, given the endpoint it runs against.</param>
    /// <param name="refuse">Builds the operation's refused result for a reason.</param>
    /// <returns>The operation's result, or the refusal.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel rejected the credentials or answered something that is not its remote API.
    /// </exception>
    public static async Task<TResult> RunAsync<TResult>(
        PanelServerConnection server,
        Func<VirtualminEndpoint, Task<TResult>> run,
        Func<PanelRefusalReason, TResult> refuse)
    {
        var endpoint = VirtualminEndpoints.From(server);
        if (endpoint is null)
        {
            return refuse(PanelRefusalReason.Other);
        }

        try
        {
            return await run(endpoint);
        }
        catch (VirtualminPanelException ex) when (ex.Kind == VirtualminFailureKind.AccessDenied)
        {
            return refuse(PanelRefusalReason.AccessDenied);
        }
    }
}
