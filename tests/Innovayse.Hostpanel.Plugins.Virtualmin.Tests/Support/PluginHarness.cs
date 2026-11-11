using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Virtualmin.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Tests.Support;

/// <summary>The real plugin wired to the fake panel, with the contexts the tests send it.</summary>
internal sealed class PluginHarness
{
    /// <summary>The domain the tests use unless they say otherwise.</summary>
    public const string Domain = "example.test";

    /// <summary>The user name the tests use unless they say otherwise.</summary>
    public const string Username = "exampleuser";

    /// <summary>A password the fake panel accepts; a synthetic value.</summary>
    public const string Password = "S3cret-pass-1";

    /// <summary>The moment the clock shows when a test starts.</summary>
    public static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Initializes the harness: a fresh fake panel and a plugin that reaches it through the fake transport.
    /// </summary>
    public PluginHarness()
    {
        Panel = new FakeVirtualminPanel();
        Logs = new RecordingLoggerFactory();
        Clock = new FakeTimeProvider(Now);
        Plugin = new VirtualminPanelPlugin(
            new ConfigurationBuilder().Build(),
            Logs,
            new FakePanelTransport(Panel),
            Clock);
    }

    /// <summary>Gets the fake panel.</summary>
    public FakeVirtualminPanel Panel { get; }

    /// <summary>Gets the log lines the plugin wrote.</summary>
    public RecordingLoggerFactory Logs { get; }

    /// <summary>Gets the clock the plugin runs on; a test moves it to make a deadline pass.</summary>
    public FakeTimeProvider Clock { get; }

    /// <summary>Gets the plugin under test.</summary>
    public VirtualminPanelPlugin Plugin { get; }

    /// <summary>
    /// Gets the server the tests talk to: reached over HTTPS on the default port, with the fake panel's credentials.
    /// </summary>
    public PanelServerConnection Server { get; } = ServerWith(
        FakeVirtualminPanel.AdminUser,
        FakeVirtualminPanel.AdminPassword,
        null);

    /// <summary>Builds a server record.</summary>
    /// <param name="username">The panel user, or <see langword="null"/>.</param>
    /// <param name="password">The panel user's password, or <see langword="null"/>.</param>
    /// <param name="port">The web interface port, or <see langword="null"/> for the default.</param>
    /// <returns>The server.</returns>
    public static PanelServerConnection ServerWith(string? username, string? password, int? port)
    {
        return new PanelServerConnection(
            7,
            "test-server",
            "panel.example.test",
            null,
            port,
            true,
            username,
            null,
            password);
    }

    /// <summary>Builds a create for the default server.</summary>
    /// <param name="domain">The domain name.</param>
    /// <param name="username">The user name.</param>
    /// <param name="package">The package name.</param>
    /// <param name="password">The initial password.</param>
    /// <returns>The context.</returns>
    public PanelCreateAccountContext Create(
        string domain = Domain,
        string username = Username,
        string package = "Basic",
        string password = Password)
    {
        return new PanelCreateAccountContext(
            Server,
            new PanelService(1, null),
            new PanelClientRef("client-1", "owner@example.test", "Example Owner"),
            new PanelPackage(package),
            domain,
            username,
            password);
    }

    /// <summary>Builds the context of an operation on one account of the default server.</summary>
    /// <param name="domain">The account's domain name, the reference the plugin returned from the create.</param>
    /// <returns>The context.</returns>
    public PanelAccountContext Account(string domain = Domain)
    {
        return new PanelAccountContext(Server, new PanelService(1, domain));
    }
}
