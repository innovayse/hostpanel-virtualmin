using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// Checks that the host can sign in to a panel and read its accounts. A panel that cannot be reached is an answer here,
/// not an exception.
/// </summary>
internal sealed class VirtualminConnectionTester
{
    /// <summary>Reads the panel's accounts.</summary>
    private readonly VirtualminDirectory _directory;

    /// <summary>Records why a test failed; the host shows a fixed sentence and never the panel's text.</summary>
    private readonly ILogger<VirtualminConnectionTester> _logger;

    /// <summary>Initializes a new instance of the <see cref="VirtualminConnectionTester"/> class.</summary>
    /// <param name="directory">Reads the panel's accounts.</param>
    /// <param name="logger">Records why a test failed.</param>
    public VirtualminConnectionTester(VirtualminDirectory directory, ILogger<VirtualminConnectionTester> logger)
    {
        _directory = directory;
        _logger = logger;
    }

    /// <summary>
    /// Signs in with the saved credentials, counts the accounts and reads the panel's version. Changes nothing on the
    /// panel.
    /// </summary>
    /// <param name="context">The server to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Connected with the account count and the panel's version (none when the panel does not state one), or why it did
    /// not connect.
    /// </returns>
    public async Task<PanelConnectionTestResult> TestAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var endpoint = VirtualminEndpoints.From(context.Server);
        if (endpoint is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var names = await _directory.ListDomainNamesAsync(endpoint, ct);
            var version = await _directory.ReadPanelVersionAsync(endpoint, ct);
            return PanelConnectionTestResult.Connected(version, names.Count);
        }
        catch (VirtualminPanelException ex) when (IsRefusedSignIn(ex))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (VirtualminPanelException ex) when (IsUnreachable(ex))
        {
            // The exception type only: its text could name the request, and the panel's text never reaches the host.
            _logger.LogWarning(
                "Connection test failed for server {ServerId} ({ErrorType}).",
                context.Server.ServerId,
                ex.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <summary>
    /// Tells whether the panel answered and turned the user away: wrong credentials, or a user without the right to run
    /// remote commands.
    /// </summary>
    /// <param name="ex">The failure.</param>
    /// <returns><see langword="true"/> when the failure is a refused sign in.</returns>
    private static bool IsRefusedSignIn(VirtualminPanelException ex)
    {
        return ex.Kind is VirtualminFailureKind.CredentialsRejected or VirtualminFailureKind.AccessDenied;
    }

    /// <summary>
    /// Tells whether a failure means the panel gave no usable answer: it did not answer, answered too slowly, or
    /// answered something that is not its remote API. The client reports every one of these as a panel failure, and a
    /// cancellation the caller asked for is not one.
    /// </summary>
    /// <param name="ex">The failure.</param>
    /// <returns><see langword="true"/> when the test reports the panel as unreachable.</returns>
    private static bool IsUnreachable(VirtualminPanelException ex)
    {
        return !IsRefusedSignIn(ex);
    }
}
