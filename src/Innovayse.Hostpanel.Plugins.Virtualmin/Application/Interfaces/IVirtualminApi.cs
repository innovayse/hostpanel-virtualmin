using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application.Interfaces;

/// <summary>
/// The port to the panel's remote API: one call in, one answer out. The adapter lives in Infrastructure.
/// </summary>
internal interface IVirtualminApi
{
    /// <summary>Sends one call to the panel and reads its answer.</summary>
    /// <param name="endpoint">Where the panel is and who signs in.</param>
    /// <param name="command">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The panel's answer. A call the panel refused is a failed reply, not an exception.</returns>
    /// <exception cref="VirtualminPanelException">
    /// The panel rejected the credentials, does not let the user run remote commands, or answered something that is not
    /// its remote API, so the outcome is unknown; the exception's kind says which.
    /// </exception>
    /// <exception cref="HttpRequestException">The panel could not be reached.</exception>
    Task<VirtualminReply> SendAsync(VirtualminEndpoint endpoint, VirtualminCommand command, CancellationToken ct);
}
