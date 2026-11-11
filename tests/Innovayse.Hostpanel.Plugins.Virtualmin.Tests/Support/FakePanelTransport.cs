using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>The host's transport as a test sees it: a client with no base address that sends to the fake panel.</summary>
internal sealed class FakePanelTransport : IPanelTransport
{
    /// <summary>The fake panel every client sends to.</summary>
    private readonly HttpMessageHandler _handler;

    /// <summary>Initializes the transport.</summary>
    /// <param name="handler">The fake panel every client sends to.</param>
    public FakePanelTransport(HttpMessageHandler handler)
    {
        _handler = handler;
    }

    /// <inheritdoc/>
    public HttpClient CreateClient()
    {
        // The handler is the test's, shared by every client, so a client must not dispose it.
        return new HttpClient(_handler, disposeHandler: false);
    }
}
