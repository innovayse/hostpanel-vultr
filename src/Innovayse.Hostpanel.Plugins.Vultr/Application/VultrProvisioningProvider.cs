using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Application;

/// <summary>
/// Vultr as a Hostpanel virtual server plugin (<see cref="IVirtualServerPlugin"/>, with the server listing of
/// <see cref="IVirtualServerListPlugin"/> and the snapshots of <see cref="IVirtualServerSnapshotPlugin"/>). One
/// instance serves every Vultr account: each call carries its server
/// record, whose API token is the API key, and the plugin keeps no state between calls. The provisioning reference of a
/// virtual server is its Vultr id. A create is keyed on the label the host chose and stored before the first call,
/// together with a tag that records the service, so a repeated create finds the instance and answers
/// <see cref="PanelOperationOutcome.AlreadyApplied"/>.
/// </summary>
/// <remarks>
/// Vultr bills an instance until it is deleted, so a terminate deletes the instance for good. Every change waits for
/// the instance to show it, for ninety seconds on the clock (three minutes for a create). A power change, a plan change
/// or a terminate that the platform accepted and has not shown by then is answered
/// <see cref="PanelOperationOutcome.Pending"/>, and the host repeats the call; a create or a reinstall that does not
/// show is thrown, because the root password is only in the answer of the call. An answer that is not a clear, final
/// refusal (a rate limit, a server error, a platform that cannot be reached, any other client error) is thrown too. The
/// platform's own sentences are never read, returned or logged. The plugin has no console session and no root password
/// reset to call, so those two operations answer <see cref="PanelOperationOutcome.NotSupported"/>. Vultr generates the
/// root password and returns it only to the call that creates or reinstalls the instance, so a repeated create answers
/// <see cref="PanelOperationOutcome.AlreadyApplied"/> with no password and
/// <see cref="VirtualServerInstance.PasswordUnknown"/> set, which makes the host offer a reset. Backups and a firewall
/// are not implemented: the API has no call that takes or deletes a backup, and a firewall group with no rule is not
/// known to let all traffic through.
/// </remarks>
public sealed class VultrProvisioningProvider
    : ProvisioningProviderBase, IVirtualServerListPlugin, IVirtualServerLocationPlugin, IVirtualServerSnapshotPlugin
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "vultr";

    /// <summary>
    /// The host's transport, the only way the plugin reaches the platform.
    /// </summary>
    private readonly IPanelTransport _transport;

    /// <summary>
    /// The clock the waits for a change and the usage figures are measured on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Start, stop, reboot, suspend and unsuspend.
    /// </summary>
    private readonly VultrPowerOperations _power;

    /// <summary>
    /// Create, terminate, reinstall, change plan and password reset.
    /// </summary>
    private readonly VultrLifecycleOperations _lifecycle;

    /// <summary>
    /// Usage, console, catalogues, listing and connection test.
    /// </summary>
    private readonly VultrReadOperations _reads;

    /// <summary>
    /// List, take, restore and delete snapshots.
    /// </summary>
    private readonly VultrSnapshotOperations _snapshots;

    /// <summary>
    /// Initializes the provider; called by the plugin activator through its one public constructor.
    /// </summary>
    /// <param name="configuration">
    /// The configuration the host composed for this plugin; it holds no server data.
    /// </param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="transport">The host's transport, which creates the client every request is sent on.</param>
    /// <param name="store">The host's plugin-wide store, where the marks of the instances are kept.</param>
    public VultrProvisioningProvider(
        IConfiguration configuration,
        ILogger<VultrProvisioningProvider> logger,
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
    /// <param name="store">The host's plugin-wide store.</param>
    /// <param name="time">The clock the waits and the usage figures are measured on.</param>
    internal VultrProvisioningProvider(
        IConfiguration configuration,
        ILogger<VultrProvisioningProvider> logger,
        IPanelTransport transport,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _transport = transport;
        _time = time;
        var marks = new VultrMarkStore(store);
        _power = new VultrPowerOperations(logger, marks);
        _lifecycle = new VultrLifecycleOperations(logger, marks);
        _reads = new VultrReadOperations(time, marks);
        _snapshots = new VultrSnapshotOperations(logger, marks);
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateServerAsync(
        VirtualServerCreateContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerInstance>(),
            api => _lifecycle.CreateAsync(api, context, context.LocationId?.Trim() ?? ConfiguredRegion(), ct));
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
            api => _lifecycle.RebuildAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> ChangePlanAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _lifecycle.ChangePlanAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerRootPassword>(),
            api => _lifecycle.ResetRootPasswordAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<ValueResult<VirtualServerConsole, PanelRefusalReason>> CreateConsoleSessionAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        return OnAccountAsync(
            context.Server,
            Denied<VirtualServerConsole>(),
            api => _reads.ConsoleAsync(api, context.Service, ct));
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
            api => _reads.ListPlansAsync(api, ConfiguredRegion(), ct));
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
    public Task<PanelActionResult> RestoreSnapshotAsync(VirtualServerRestorePointContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _snapshots.RestoreAsync(api, context, ct));
    }

    /// <inheritdoc/>
    public Task<PanelActionResult> DeleteSnapshotAsync(VirtualServerRestorePointContext context, CancellationToken ct)
    {
        return OnAccountAsync(context.Server, DeniedAction(), api => _snapshots.DeleteAsync(api, context, ct));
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
    /// Reads the region setting.
    /// </summary>
    /// <returns>
    /// The region id without surrounding spaces, or <see langword="null"/> when the setting is empty.
    /// </returns>
    private string? ConfiguredRegion()
    {
        return GetConfig(VultrConfigKeys.Region)?.Trim();
    }

    /// <summary>
    /// Runs an operation against the account a saved server points to.
    /// </summary>
    /// <typeparam name="TResult">The kind of answer the operation gives.</typeparam>
    /// <param name="server">The server record the host saved.</param>
    /// <param name="unusable">
    /// The answer when the record cannot be called: no key, no SSL, or a host name or port other than the API's.
    /// Nothing is sent then.
    /// </param>
    /// <param name="run">The operation.</param>
    /// <returns>The answer of the operation, or <paramref name="unusable"/>.</returns>
    private Task<TResult> OnAccountAsync<TResult>(
        PanelServerConnection server,
        TResult unusable,
        Func<IVultrApi, Task<TResult>> run)
    {
        var endpoint = VultrEndpoint.TryCreate(server);
        return endpoint is null
            ? Task.FromResult(unusable)
            : run(new VultrApiClient(_transport.CreateClient(), endpoint, _time, Logger, VultrLimits.Default));
    }
}
