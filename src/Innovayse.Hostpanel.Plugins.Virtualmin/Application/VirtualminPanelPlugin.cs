using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Virtualmin.Domain;
using Innovayse.Hostpanel.Plugins.Virtualmin.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Virtualmin.Application;

/// <summary>
/// The Virtualmin provisioning plugin: the host's account operations carried out through the panel's remote API. One
/// instance serves every Virtualmin server; the address and credentials of the server arrive in each call. The panel is
/// reached only through the host's <see cref="IPanelTransport"/>. The server's <c>Username</c> and <c>ApiToken</c> are
/// the panel user and its password, and its <c>Port</c> is the web interface port (10000 when empty).
/// </summary>
public sealed class VirtualminPanelPlugin : ProvisioningProviderBase, IProvisioningPanelLoginPlugin,
    IProvisioningPanelPackagesPlugin,
    IProvisioningPanelAccountPlugin,
    IProvisioningPanelAccountRulesPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "virtualmin";

    /// <summary>The operations that change the panel.</summary>
    private readonly VirtualminAccountWriter _writer;

    /// <summary>The operations that only read the panel.</summary>
    private readonly VirtualminAccountReader _reader;

    /// <summary>The operations that show a client how to enter the panel.</summary>
    private readonly VirtualminAccountLogins _logins;

    /// <summary>The connection test.</summary>
    private readonly VirtualminConnectionTester _tester;

    /// <summary>
    /// Initializes a new instance of the <see cref="VirtualminPanelPlugin"/> class; the host calls this one.
    /// </summary>
    /// <param name="configuration">The plugin's own configuration, handed to the SDK base class.</param>
    /// <param name="loggerFactory">Creates the loggers of the plugin's parts.</param>
    /// <param name="transport">The host's way to reach a panel; every request is sent on a client it creates.</param>
    public VirtualminPanelPlugin(IConfiguration configuration, ILoggerFactory loggerFactory, IPanelTransport transport)
        : this(configuration, loggerFactory, transport, TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VirtualminPanelPlugin"/> class with a clock the caller controls.
    /// </summary>
    /// <param name="configuration">The plugin's own configuration, handed to the SDK base class.</param>
    /// <param name="loggerFactory">Creates the loggers of the plugin's parts.</param>
    /// <param name="transport">The host's way to reach a panel; every request is sent on a client it creates.</param>
    /// <param name="timeProvider">The clock that stamps the usage figures and runs the answer deadline.</param>
    internal VirtualminPanelPlugin(
        IConfiguration configuration,
        ILoggerFactory loggerFactory,
        IPanelTransport transport,
        TimeProvider timeProvider)
        : base(PluginId, configuration, loggerFactory.CreateLogger<VirtualminPanelPlugin>())
    {
        var api = new VirtualminApiClient(
            transport,
            timeProvider,
            loggerFactory.CreateLogger<VirtualminApiClient>());
        var directory = new VirtualminDirectory(api);
        _writer = new VirtualminAccountWriter(api, directory);
        _reader = new VirtualminAccountReader(directory, timeProvider);
        _logins = new VirtualminAccountLogins(api, directory);
        _tester = new VirtualminConnectionTester(
            directory,
            loggerFactory.CreateLogger<VirtualminConnectionTester>());
    }

    /// <inheritdoc/>
    public Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        return _writer.CreateAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return _writer.SuspendAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        return _writer.UnsuspendAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return _writer.TerminateAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return _writer.ChangePackageAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        return _writer.ChangePasswordAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Asks the panel's <c>create-login-link</c> program for a link that signs a browser in as the owner of the
    /// account. A link is passed on only when it leads to the panel the plugin itself reached; anything else the panel
    /// prints is refused.
    /// </remarks>
    public Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        return _logins.CreateSsoLinkAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> GetLoginDetailsAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return _logins.GetLoginDetailsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        return _reader.GetUsageAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        return _tester.TestAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Reads the panel's plans with <c>list-plans</c>. The disk quota, the mailbox, database and domain limits are
    /// reported when the plan states them; the traffic and inode limits never are.
    /// </remarks>
    public Task<ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>> ListPackagesAsync(
        PanelListPackagesContext context,
        CancellationToken ct)
    {
        return _reader.ListPackagesAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<PanelAccount, PanelRefusalReason>> GetAccountAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return _reader.GetAccountAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The rules are the ones the create applies before it sends anything. No remote program states the panel's own
    /// name policy, so a name accepted here can still be refused by the panel, which the create answers.
    /// </remarks>
    public Task<PanelAccountNamesCheck> CheckAccountNamesAsync(PanelAccountNamesContext context, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(new PanelAccountNamesCheck(
            context.Username is null || VirtualminDomainRules.IsUsername(context.Username),
            context.DomainName is null || VirtualminDomainRules.TryNormalizeDomain(context.DomainName, out _)));
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return _reader.ListAccountsAsync(context, ct);
    }
}
