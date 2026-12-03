using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Application;

/// <summary>
/// DigitalOcean as a Hostpanel virtual server plugin (<see cref="IVirtualServerPlugin"/>, with the server listing of
/// <see cref="IVirtualServerListPlugin"/>, the snapshots of <see cref="IVirtualServerSnapshotPlugin"/> and the firewall
/// rules of <see cref="IVirtualServerFirewallPlugin"/>). One instance serves every DigitalOcean account: each call
/// carries its server record, whose API token is the account token, and the plugin keeps no state in memory between
/// calls; what it must remember about a service (suspended, powered off by a plan change, a snapshot or a restore in
/// progress, a firewall of its own) is in its own store. The provisioning reference of a virtual server is its droplet
/// id. A create is keyed on the droplet name the host chose and stored before the first call, together with a tag
/// that names the service, so a repeated create finds the droplet and answers
/// <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// </summary>
/// <remarks>
/// DigitalOcean bills a droplet by the hour until it is deleted, so a terminate deletes the droplet for good. Every
/// change that starts an action waits for the action for about three minutes and throws when it has not ended, so the
/// host retries. An answer that is not a clear, final refusal (a rate limit, a server error, a droplet in the middle of
/// another change) is thrown too. The platform's own sentences are never read, returned or logged. DigitalOcean offers
/// no console session over its API, so a console is not supported. It cannot apply a chosen password to a droplet that
/// exists either: the rebuild action takes no first boot configuration and the password reset action mails a password
/// nobody can read back. A rebuild and a root password reset answer <c>NotSupported</c> for a droplet that exists and
/// change nothing, so the host never believes a password was set that was not.
/// </remarks>
public sealed class DigitalOceanProvisioningProvider
    : ProvisioningProviderBase,
        IVirtualServerListPlugin,
        IVirtualServerLocationPlugin,
        IVirtualServerSnapshotPlugin,
        IVirtualServerFirewallPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "digitalocean";

    /// <summary>
    /// The host's transport, the only way the plugin reaches the platform.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the waits for an action and the usage figures are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Start, stop, reboot, suspend and unsuspend.
    /// </summary>
    private readonly DigitalOceanPowerOperations _power;

    /// <summary>
    /// Create, terminate and change plan.
    /// </summary>
    private readonly DigitalOceanLifecycleOperations _lifecycle;

    /// <summary>
    /// Usage, catalogues, listing and connection test.
    /// </summary>
    private readonly DigitalOceanReadOperations _reads;

    /// <summary>
    /// Snapshots: list, take, return to and delete.
    /// </summary>
    private readonly DigitalOceanSnapshotOperations _snapshots;

    /// <summary>
    /// The firewall rules of a droplet.
    /// </summary>
    private readonly DigitalOceanFirewallOperations _firewalls;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">
    /// The configuration the host composed for this plugin; it holds the saved settings.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">
    /// The plugin's own store, where the suspension of a service and a plan change in progress are kept.
    /// </param>
    public DigitalOceanProvisioningProvider(
        IConfiguration configuration,
        ILogger<DigitalOceanProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store)
        : this(configuration, logger, transport, store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the provider with a clock the test controls. Internal, so the activator never sees it.
    /// </summary>
    /// <param name="configuration">The configuration the host composed for this plugin.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport.</param>
    /// <param name="store">The plugin's own store.</param>
    /// <param name="time">The clock the waits and the usage figures are measured on.</param>
    internal DigitalOceanProvisioningProvider(
        IConfiguration configuration,
        ILogger<DigitalOceanProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        var state = new DigitalOceanServiceState(store);
        _power = new DigitalOceanPowerOperations(logger, state);
        _firewalls = new DigitalOceanFirewallOperations(logger, state);
        _lifecycle = new DigitalOceanLifecycleOperations(logger, state, _firewalls);
        _reads = new DigitalOceanReadOperations(time, state);
        _snapshots = new DigitalOceanSnapshotOperations(time, state);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateServerAsync(
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerInstance>(),
            api => _lifecycle.CreateAsync(
                api,
                context,
                ReadSettings()?.WithLocation(context.LocationId)?.WithOptions(context.ProductOptions),
                ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StartServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _power.StartAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> StopServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _power.StopAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RebootServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _power.RebootAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SuspendServerAsync(PanelSuspendContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _power.SuspendAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> UnsuspendServerAsync(PanelAccountContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _power.UnsuspendAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> TerminateServerAsync(PanelTerminateContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            DeniedAction(),
            api => _lifecycle.TerminateAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildServerAsync(
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            api => _lifecycle.PasswordNotSupportedAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePlanAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            DeniedAction(),
            api => _lifecycle.ChangePlanAsync(api, context, ReadSettings()?.WithOptions(context.ProductOptions), ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            api => _lifecycle.PasswordNotSupportedAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> CreateConsoleSessionAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return Task.FromResult(ValueResult<VirtualServerConsole, PanelRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerUsage, PanelRefusalReason>> GetServerUsageAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerUsage>(),
            api => _reads.UsageAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>> ListImagesAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerImage>>(),
            api => _reads.ListImagesAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>> ListLocationsAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerLocation>>(),
            api => _reads.ListLocationsAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>> ListPlansAsync(
        VirtualServerCatalogContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerPlan>>(),
            api => _reads.ListPlansAsync(api, ReadSettings()?.Region, ct));
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestServerConnectionAsync(
        PanelTestConnectionContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured),
            api => _reads.TestConnectionAsync(api, ct));
    }

    /// <inheritdoc/>
    public Task<PanelAccountListResult> ListServersAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied),
            api => _reads.ListServersAsync(api, context.Cursor, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerRestorePoint>, PanelRefusalReason>> ListSnapshotsAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerRestorePoint>>(),
            api => _snapshots.ListAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> CreateSnapshotAsync(
        VirtualServerRestorePointCreateContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _snapshots.CreateAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> RestoreSnapshotAsync(
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _snapshots.RestoreAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> DeleteSnapshotAsync(
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _snapshots.DeleteAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<VirtualServerFirewallRule>, PanelRefusalReason>> GetFirewallRulesAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<IReadOnlyList<VirtualServerFirewallRule>>(),
            api => _firewalls.GetAsync(api, context.Service, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> SetFirewallRulesAsync(VirtualServerFirewallContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _firewalls.SetAsync(api, context, ct));
    }

    /// <summary>
    /// Reads the settings the operator saved for the plugin.
    /// </summary>
    /// <returns>The settings, or <see langword="null"/> when one of them cannot be understood.</returns>
    private DigitalOceanSettings? ReadSettings()
    {
        return DigitalOceanSettings.Read(
            GetConfig(DigitalOceanConfigKeys.Region),
            GetConfig(DigitalOceanConfigKeys.Ipv6),
            GetConfig(DigitalOceanConfigKeys.Monitoring),
            GetConfig(DigitalOceanConfigKeys.Backups),
            GetConfig(DigitalOceanConfigKeys.VpcUuid),
            GetConfig(DigitalOceanConfigKeys.ResizeDisk));
    }

    /// <summary>
    /// Builds the answer of an operation that returns no value when the saved server cannot be called.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static PanelActionResult DeniedAction()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the answer of an operation that returns a value when the saved server cannot be called.
    /// </summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    private static ValueResult<T, PanelRefusalReason> Denied<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Runs an operation against the account a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no token, no SSL, an unusable host name or port. Nothing is sent.
    /// </param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<IDigitalOceanApi, Task<TResult>> run)
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new DigitalOceanApiClient(
                _transport.CreateClient(),
                endpoint,
                DigitalOceanRequestLimits.Default,
                _time,
                Logger));
    }
}
