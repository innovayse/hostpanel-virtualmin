using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>Checks that the host can sign in to a panel and read its accounts. A panel that cannot be reached is an answer here, not an exception.</summary>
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

    /// <summary>Signs in with the saved credentials and counts the accounts. Changes nothing on the panel.</summary>
    /// <param name="context">The server to test.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Connected with the account count (the panel reports no version this plugin reads), or why it did not connect.</returns>
    public async Task<PanelConnectionTestResult> TestAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var endpoint = VirtualminEndpoints.From(context.Server);
        if (endpoint is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var domains = await _directory.ListDomainsAsync(endpoint, ct);
            return PanelConnectionTestResult.Connected(null, domains.Count);
        }
        catch (VirtualminAccessDeniedException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (Exception ex) when (ex is VirtualminPanelException or HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            // The exception type only: its text could name the request, and the panel's own text never reaches the host.
            _logger.LogWarning("Connection test failed for server {ServerId} ({ErrorType}).", context.Server.ServerId, ex.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }
}
