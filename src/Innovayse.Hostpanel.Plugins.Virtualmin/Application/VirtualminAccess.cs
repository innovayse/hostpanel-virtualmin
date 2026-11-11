using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// Runs an operation against a server and turns "the plugin cannot sign in" into the refusal the contract names, in one
/// place for every operation, so no operation repeats the check or the catch.
/// </summary>
internal static class VirtualminAccess
{
    /// <summary>Builds the endpoint, runs the operation and answers an access-denied refusal when there is no usable endpoint or the panel rejects the credentials.</summary>
    /// <typeparam name="TResult">The result type of the operation.</typeparam>
    /// <param name="server">The server of the call.</param>
    /// <param name="run">The operation, given the endpoint it runs against.</param>
    /// <param name="refuse">Builds the operation's refused result for a reason.</param>
    /// <returns>The operation's result, or the access-denied refusal.</returns>
    public static async Task<TResult> RunAsync<TResult>(
        PanelServerConnection server,
        Func<VirtualminEndpoint, Task<TResult>> run,
        Func<PanelRefusalReason, TResult> refuse)
    {
        var endpoint = VirtualminEndpoints.From(server);
        if (endpoint is null)
        {
            return refuse(PanelRefusalReason.AccessDenied);
        }

        try
        {
            return await run(endpoint);
        }
        catch (VirtualminAccessDeniedException)
        {
            return refuse(PanelRefusalReason.AccessDenied);
        }
    }
}
