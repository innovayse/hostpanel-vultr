using System.Globalization;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// Calls one Vultr account over the client the host's transport provides. Reads are GET; every change is a POST, PATCH
/// or DELETE with a JSON body, so no secret is ever in an address. A call that starts a change returns only after the
/// change has happened; a clear, final refusal is a failed result, and any other unexpected answer is thrown (see
/// <see cref="VultrSender"/> and <see cref="VultrWaiter"/>).
/// </summary>
internal sealed class VultrApiClient : IVultrApi
{
    /// <summary>
    /// Sends the calls.
    /// </summary>
    private readonly VultrSender _sender;

    /// <summary>
    /// Waits for the changes the calls start.
    /// </summary>
    private readonly VultrWaiter _waiter;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the key to sign with.</param>
    /// <param name="time">The clock the waits for a change are measured on.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    public VultrApiClient(
        HttpClient http,
        VultrEndpoint endpoint,
        TimeProvider time,
        ILogger logger,
        VultrLimits limits)
    {
        _sender = new VultrSender(http, endpoint, logger, limits, time);
        _waiter = new VultrWaiter(GetInstanceAsync, time);
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VultrInstance>> GetInstanceAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Get(VultrOperations.GetInstance, VultrPaths.Instance(id), []);
        var reply = await _sender.SendAsync<VultrInstanceEnvelopeWire>(call, ct);
        return reply.Failure is { } failure
            ? VultrResult<VultrInstance>.Fail(failure)
            : VultrResult<VultrInstance>.Accept(VultrWireMapper.ToInstance(reply.Value.Instance));
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VultrBandwidth>> GetBandwidthAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Get(
            VultrOperations.GetBandwidth,
            VultrPaths.InstanceAction(id, VultrPaths.Bandwidth),
            []);
        var reply = await _sender.SendAsync<VultrBandwidthWire>(call, ct);
        return reply.Failure is { } failure
            ? VultrResult<VultrBandwidth>.Fail(failure)
            : VultrResult<VultrBandwidth>.Accept(VultrWireMapper.ToBandwidth(reply.Value));
    }

    /// <inheritdoc/>
    public async Task<VultrResult<IReadOnlyList<VultrInstance>>> FindInstancesByLabelAsync(
        string label,
        CancellationToken ct)
    {
        var found = await ReadAllAsync<VultrInstancesWire, VultrInstance>(
            VultrOperations.FindInstances,
            VultrPaths.Instances,
            [Pair(VultrQuery.Label, label)],
            VultrWireMapper.ToInstancePage,
            ct);
        return found.Failure is { } failure
            ? VultrResult<IReadOnlyList<VultrInstance>>.Fail(failure)
            : VultrResult<IReadOnlyList<VultrInstance>>.Accept(
                found.Value.Where(instance => instance.Label == label).ToList());
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VultrPage<VultrInstance>>> ListInstancesAsync(string? cursor, CancellationToken ct)
    {
        var call = VultrCall.Get(VultrOperations.ListInstances, VultrPaths.Instances, PageQuery(cursor));
        var reply = await _sender.SendAsync<VultrInstancesWire>(call, ct);
        return reply.Failure is { } failure
            ? VultrResult<VultrPage<VultrInstance>>.Fail(failure)
            : VultrResult<VultrPage<VultrInstance>>.Accept(VultrWireMapper.ToInstancePage(reply.Value));
    }

    /// <inheritdoc/>
    public async Task<VultrResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(string region, CancellationToken ct)
    {
        var plans = await ReadAllAsync<VultrPlansWire, VirtualServerPlan>(
            VultrOperations.ListPlans,
            VultrPaths.Plans,
            [],
            wire => VultrWireMapper.ToPlanPage(wire, region),
            ct);
        return plans.Failure is { } failure
            ? VultrResult<IReadOnlyList<VirtualServerPlan>>.Fail(failure)
            : VultrResult<IReadOnlyList<VirtualServerPlan>>.Accept(plans.Value.DistinctBy(plan => plan.Name).ToList());
    }

    /// <inheritdoc/>
    public async Task<VultrResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct)
    {
        var regions = await ReadAllAsync<VultrRegionsWire, VirtualServerLocation>(
            VultrOperations.ListRegions,
            VultrPaths.Regions,
            [],
            VultrWireMapper.ToLocationPage,
            ct);
        if (regions.Failure is { } regionFailure)
        {
            return VultrResult<IReadOnlyList<VirtualServerLocation>>.Fail(regionFailure);
        }

        // A plan names the regions that offer it, so the plans are read once and matched against each region.
        var plans = await ReadAllAsync<VultrPlansWire, VultrPlanWire>(
            VultrOperations.ListPlans,
            VultrPaths.Plans,
            [],
            VultrWireMapper.ToPlanWirePage,
            ct);
        if (plans.Failure is { } planFailure)
        {
            return VultrResult<IReadOnlyList<VirtualServerLocation>>.Fail(planFailure);
        }

        var locations = regions.Value
            .DistinctBy(location => location.Id)
            .Select(location => location with
            {
                AvailablePlans = plans.Value
                    .Select(wire => VultrWireMapper.ToPlan(wire, location.Id))
                    .OfType<VirtualServerPlan>()
                    .Select(plan => plan.Name)
                    .Distinct(StringComparer.Ordinal)
                    .ToList(),
            })
            .ToList();
        return VultrResult<IReadOnlyList<VirtualServerLocation>>.Accept(locations);
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VirtualServerPlan>> FindPlanAsync(
        string region,
        string planId,
        CancellationToken ct)
    {
        var plans = await ListPlansAsync(region, ct);
        return PickOne(plans, plan => plan.Name == planId);
    }

    /// <inheritdoc/>
    public async Task<VultrResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct)
    {
        var images = await ReadAllAsync<VultrSystemsWire, VirtualServerImage>(
            VultrOperations.ListSystems,
            VultrPaths.OperatingSystems,
            [],
            VultrWireMapper.ToImagePage,
            ct);
        return images.Failure is { } failure
            ? VultrResult<IReadOnlyList<VirtualServerImage>>.Fail(failure)
            : VultrResult<IReadOnlyList<VirtualServerImage>>.Accept(
                images.Value.DistinctBy(image => image.Id).ToList());
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VirtualServerImage>> FindImageAsync(int osId, CancellationToken ct)
    {
        var images = await ListImagesAsync(ct);
        var wanted = VultrSystemIds.Format(osId);
        return PickOne(images, image => image.Id == wanted);
    }

    /// <inheritdoc/>
    public async Task<VultrResult<VultrCreatedInstance>> CreateInstanceAsync(
        VultrNewInstance instance,
        CancellationToken ct)
    {
        var userData = instance.SshPublicKey is null ? null : VultrUserData.AuthorizeRootKey(instance.SshPublicKey);
        var body = new VultrCreateInstanceWire(
            instance.Region,
            instance.PlanId,
            instance.Label,
            instance.Label,
            instance.OsId,
            [VultrTags.ForService(instance.ServiceId)],
            instance.Options.Backups ? VultrProductOptions.BackupsEnabled : VultrProductOptions.BackupsDisabled,
            instance.Options.Ipv6,
            userData);
        var call = VultrCall.Post(VultrOperations.CreateInstance, VultrPaths.Instances, body);
        var reply = await _sender.SendAsync<VultrInstanceEnvelopeWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return VultrResult<VultrCreatedInstance>.Fail(failure);
        }

        var created = VultrWireMapper.ToInstance(reply.Value.Instance);

        // A create cannot answer that it is unfinished: the root password is only in this answer, so a run out wait is
        // thrown and the retry finds the instance without it.
        var wait = await _waiter.WaitForAsync(
            created.Id,
            VultrOperations.CreateInstance,
            current => current.IsReady,
            VultrPolling.CreateWait,
            ct);
        var ready = wait.Require(VultrOperations.CreateInstance);
        return VultrResult<VultrCreatedInstance>.Accept(
            new VultrCreatedInstance(ready, VultrWireMapper.ToPassword(reply.Value.Instance)));
    }

    /// <inheritdoc/>
    public async Task<VultrResult> StartAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Post(VultrOperations.Start, VultrPaths.InstanceAction(id, VultrPaths.Start));
        return await RunAsync(call, id, instance => instance.PowerStatus == VultrPowerStatus.Running, ct);
    }

    /// <inheritdoc/>
    public async Task<VultrResult> HaltAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Post(VultrOperations.Halt, VultrPaths.InstanceAction(id, VultrPaths.Halt));
        return await RunAsync(call, id, instance => instance.PowerStatus == VultrPowerStatus.Stopped, ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult> RebootAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Post(VultrOperations.Reboot, VultrPaths.InstanceAction(id, VultrPaths.Reboot));
        return _sender.SendAsync(call, ct);
    }

    /// <inheritdoc/>
    public async Task<VultrResult> DeleteInstanceAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Delete(VultrOperations.DeleteInstance, VultrPaths.Instance(id));
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        var gone = await _waiter.WaitUntilGoneAsync(id, VultrOperations.DeleteInstance, VultrPolling.ChangeWait, ct);
        return gone ? sent : VultrResult.Fail(VultrFailure.Unfinished);
    }

    /// <inheritdoc/>
    public async Task<VultrResult> ChangePlanAsync(Guid id, string planId, CancellationToken ct)
    {
        var body = new VultrPlanChangeWire(planId);
        var call = VultrCall.Patch(VultrOperations.ChangePlan, VultrPaths.Instance(id), body);
        return await RunAsync(call, id, instance => instance.PlanId == planId && instance.IsSettled, ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult<VultrRootPassword>> ReinstallAsync(Guid id, CancellationToken ct)
    {
        var call = VultrCall.Post(VultrOperations.Reinstall, VultrPaths.InstanceAction(id, VultrPaths.Reinstall));
        return RunForPasswordAsync(call, id, instance => !instance.IsReady, instance => instance.IsReady, ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult<VultrRootPassword>> ChangeSystemAsync(Guid id, int osId, CancellationToken ct)
    {
        var body = new VultrSystemChangeWire(osId);
        var call = VultrCall.Patch(VultrOperations.ChangeSystem, VultrPaths.Instance(id), body);
        return RunForPasswordAsync(
            call,
            id,
            instance => instance.OsId == osId || !instance.IsReady,
            instance => instance.OsId == osId && instance.IsReady,
            ct);
    }

    /// <inheritdoc/>
    public async Task<VultrResult<IReadOnlyList<VultrSnapshot>>> ListSnapshotsAsync(CancellationToken ct)
    {
        return await ReadAllAsync<VultrSnapshotsWire, VultrSnapshot>(
            VultrOperations.ListSnapshots,
            VultrPaths.Snapshots,
            [],
            VultrWireMapper.ToSnapshotPage,
            ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult> CreateSnapshotAsync(Guid id, string description, CancellationToken ct)
    {
        var body = new VultrCreateSnapshotWire(VultrReferences.Format(id), description);
        return _sender.SendAsync(VultrCall.Post(VultrOperations.CreateSnapshot, VultrPaths.Snapshots, body), ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult> DeleteSnapshotAsync(string snapshotId, CancellationToken ct)
    {
        var call = VultrCall.Delete(VultrOperations.DeleteSnapshot, VultrPaths.Snapshot(snapshotId));
        return _sender.SendAsync(call, ct);
    }

    /// <inheritdoc/>
    public Task<VultrResult> RestoreSnapshotAsync(Guid id, string snapshotId, CancellationToken ct)
    {
        var call = VultrCall.Post(
            VultrOperations.RestoreSnapshot,
            VultrPaths.InstanceAction(id, VultrPaths.Restore),
            new VultrRestoreWire(snapshotId));
        return _sender.SendAsync(call, ct);
    }

    /// <summary>
    /// Builds one query argument.
    /// </summary>
    /// <param name="name">The argument name.</param>
    /// <param name="value">The argument value in clear text.</param>
    /// <returns>The pair.</returns>
    private static KeyValuePair<string, string> Pair(string name, string value)
    {
        return new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// Builds the arguments that ask for one page of the full size.
    /// </summary>
    /// <param name="cursor">The cursor of the page, or <see langword="null"/> for the first page.</param>
    /// <returns>The arguments.</returns>
    private static List<KeyValuePair<string, string>> PageQuery(string? cursor)
    {
        var query = new List<KeyValuePair<string, string>>
        {
            Pair(VultrQuery.PerPage, VultrPaging.PageSize.ToString(CultureInfo.InvariantCulture)),
        };
        if (cursor is not null)
        {
            query.Add(Pair(VultrQuery.Cursor, cursor));
        }

        return query;
    }

    /// <summary>
    /// Picks the one item a lookup is after out of a list answer.
    /// </summary>
    /// <typeparam name="T">The kind of item.</typeparam>
    /// <param name="list">The answer to the list call.</param>
    /// <param name="match">Tells whether an item is the one wanted.</param>
    /// <returns>The item, <c>NotFound</c> when the list holds none, or the list's own refusal.</returns>
    private static VultrResult<T> PickOne<T>(VultrResult<IReadOnlyList<T>> list, Func<T, bool> match)
        where T : class
    {
        if (list.Failure is { } failure)
        {
            return VultrResult<T>.Fail(failure);
        }

        var found = list.Value.FirstOrDefault(match);
        return found is null ? VultrResult<T>.Fail(VultrFailure.NotFound) : VultrResult<T>.Accept(found);
    }

    /// <summary>
    /// Reads every page of a list, following the platform's own cursors, for at most <see cref="VultrPaging.MaxPages"/>
    /// pages.
    /// </summary>
    /// <typeparam name="TWire">The shape of one page answer.</typeparam>
    /// <typeparam name="TItem">The kind of item the list holds.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path of the list.</param>
    /// <param name="filter">The arguments that narrow the list.</param>
    /// <param name="read">Maps a page answer to its items and the cursor of the next page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every item.</returns>
    /// <exception cref="VultrApiException">
    /// The list goes on for more than <see cref="VultrPaging.MaxPages"/> pages, or the next cursor does not move
    /// forward.
    /// </exception>
    private async Task<VultrResult<IReadOnlyList<TItem>>> ReadAllAsync<TWire, TItem>(
        string operation,
        string path,
        IReadOnlyList<KeyValuePair<string, string>> filter,
        Func<TWire, VultrPage<TItem>> read,
        CancellationToken ct)
        where TWire : class
        where TItem : class
    {
        var items = new List<TItem>();
        string? cursor = null;
        for (var pages = 1; ; pages++)
        {
            var call = VultrCall.Get(operation, path, [.. filter, .. PageQuery(cursor)]);
            var reply = await _sender.SendAsync<TWire>(call, ct);
            if (reply.Failure is { } failure)
            {
                return VultrResult<IReadOnlyList<TItem>>.Fail(failure);
            }

            var current = read(reply.Value);
            items.AddRange(current.Items);
            if (current.NextCursor is not { } next)
            {
                return VultrResult<IReadOnlyList<TItem>>.Accept(items);
            }

            if (next == cursor || pages >= VultrPaging.MaxPages)
            {
                throw new VultrApiException(VultrApiFailureKind.Unexpected, operation, "the list does not end");
            }

            cursor = next;
        }
    }

    /// <summary>
    /// Sends a call that starts a change and waits for the instance to show it.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="reached">Tells whether the instance shows the change.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, the refusal, or <see cref="VultrFailure.Unfinished"/> when the wait ended before the instance showed
    /// the change.
    /// </returns>
    private async Task<VultrResult> RunAsync(
        VultrCall call,
        Guid id,
        Func<VultrInstance, bool> reached,
        CancellationToken ct)
    {
        var sent = await _sender.SendAsync(call, ct);
        if (sent.Failure is not null)
        {
            return sent;
        }

        var wait = await _waiter.WaitForAsync(id, call.Operation, reached, VultrPolling.ChangeWait, ct);
        return wait.IsReached ? sent : VultrResult.Fail(VultrFailure.Unfinished);
    }

    /// <summary>
    /// Sends a call that reinstalls an instance, takes the root password its answer carries, and waits for the instance
    /// to show the change. The platform can go on showing the instance as it was for a moment after it accepted the
    /// call, and that state can already be the wanted one, so the wait accepts the wanted state only after the change
    /// has been seen to begin.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="began">Tells whether the instance shows the change has begun.</param>
    /// <param name="reached">Tells whether the instance shows the change is complete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The root password the answer carried, or the refusal.</returns>
    private async Task<VultrResult<VultrRootPassword>> RunForPasswordAsync(
        VultrCall call,
        Guid id,
        Func<VultrInstance, bool> began,
        Func<VultrInstance, bool> reached,
        CancellationToken ct)
    {
        var reply = await _sender.SendAsync<VultrInstanceEnvelopeWire>(call, ct);
        if (reply.Failure is { } failure)
        {
            return VultrResult<VultrRootPassword>.Fail(failure);
        }

        // Like a create, this answer carries the only copy of a root password, so a run out wait is thrown.
        var wait = await _waiter.WaitForAsync(id, call.Operation, began, reached, VultrPolling.ChangeWait, ct);
        wait.Require(call.Operation);
        return VultrResult<VultrRootPassword>.Accept(VultrWireMapper.ToPassword(reply.Value.Instance));
    }
}
