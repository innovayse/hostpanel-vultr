using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Application;

/// <summary>
/// List, take, restore and delete the snapshots of an instance. Vultr lists the snapshots of the whole account and a
/// snapshot does not name its instance, so the plugin writes the instance id and the host's name into the description
/// (<see cref="VultrSnapshotDescriptions"/>) and sees only the snapshots whose description it wrote for the instance:
/// a service can neither list, restore nor delete a snapshot of another instance or one taken by hand. The plugin keeps
/// no record, so there is nothing that can drift from the platform.
/// </summary>
internal sealed class VultrSnapshotOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances, which say whether one is suspended.
    /// </summary>
    private readonly IVultrMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public VultrSnapshotOperations(ILogger logger, IVultrMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Lists the finished snapshots of an instance.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The snapshots that exist, oldest first, <c>NotFound</c> for an instance the account does not hold, or a refusal.
    /// A snapshot the platform is still taking is left out, because nothing can be restored from it yet.
    /// </returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<ValueResult<IReadOnlyList<VirtualServerRestorePoint>, PanelRefusalReason>> ListAsync(
        IVultrApi api,
        PanelService service,
        CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ValueFor<IReadOnlyList<VirtualServerRestorePoint>>(missing);
        }

        var own = await ReadOwnAsync(api, loaded.Value.Id, ct);
        if (own.Failure is { } failure)
        {
            return VultrInstanceAccess.ValueFor<IReadOnlyList<VirtualServerRestorePoint>>(failure);
        }

        var points = own.Value
            .Where(snapshot => snapshot.Status == VultrSnapshotStatus.Complete)
            .DistinctBy(snapshot => snapshot.Id)
            .OrderBy(snapshot => snapshot.CreatedAt)
            .ThenBy(snapshot => snapshot.Id, StringComparer.Ordinal)
            .Select(snapshot => ToRestorePoint(snapshot, loaded.Value.Id))
            .ToList();
        return ValueResult<IReadOnlyList<VirtualServerRestorePoint>, PanelRefusalReason>.Done(points);
    }

    /// <summary>
    /// Takes a snapshot of an instance, or finds the one an earlier attempt asked for.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the name of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Pending</c> once the platform has accepted the snapshot and for as long as it is being taken,
    /// <c>AlreadyApplied</c> when a snapshot of that name exists, <c>AccessDenied</c> for a suspended instance,
    /// <c>Other</c> for a name the plugin cannot keep, <c>NotFound</c> for an instance the account does not hold.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or reported a snapshot status the plugin does
    /// not know.
    /// </exception>
    public async Task<PanelActionResult> CreateAsync(
        IVultrApi api,
        VirtualServerRestorePointCreateContext context,
        CancellationToken ct)
    {
        if (!VultrSnapshotDescriptions.IsValidName(context.Name))
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var loaded = await VultrInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return VultrInstanceAccess.Suspended();
        }

        var own = await ReadOwnAsync(api, instance.Id, ct);
        if (own.Failure is { } failure)
        {
            return VultrInstanceAccess.ActionFor(failure);
        }

        var description = VultrSnapshotDescriptions.For(instance.Id, context.Name);
        var earlier = PickEarlier(own.Value, description);
        if (earlier is not null)
        {
            return earlier.Status switch
            {
                VultrSnapshotStatus.Complete => PanelActionResult.AlreadyDone(),
                VultrSnapshotStatus.Pending => PanelActionResult.Pending(),
                _ => throw new VultrApiException(
                    VultrApiFailureKind.Unexpected,
                    "the snapshot has a status the plugin does not know"),
            };
        }

        var created = await api.CreateSnapshotAsync(instance.Id, description, ct);
        if (created.Failure is null)
        {
            _logger.LogInformation("Vultr snapshot asked for service {ServiceId}.", context.Service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(created, PanelActionResult.Pending());
    }

    /// <summary>
    /// Restores an instance from one of its snapshots. The disk of the instance is replaced, so a snapshot that is not
    /// one of this instance's finished snapshots is never used. The <see cref="VultrMark.Restoring"/> mark is set
    /// before the call is sent and cleared when the platform refuses it or the instance has been seen settled again, so
    /// a repeat never sends the restore a second time. A call that is thrown leaves the mark, because the platform may
    /// already have started: the repeat then answers from the state of the instance alone.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Pending</c> once the platform has accepted the restore and while the instance is still changing state,
    /// <c>Succeeded</c> on the repeat that finds the instance settled, <c>NotFound</c> for an instance or a snapshot of
    /// this instance that is not held, <c>Other</c> for a snapshot that is still being taken, <c>AccessDenied</c> for a
    /// suspended instance.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> RestoreAsync(
        IVultrApi api,
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return VultrInstanceAccess.Suspended();
        }

        if (await _marks.IsSetAsync(instance.Id, VultrMark.Restoring, ct))
        {
            if (!instance.IsSettled)
            {
                return PanelActionResult.Pending();
            }

            await _marks.SetAsync(instance.Id, VultrMark.Restoring, false, ct);
            _logger.LogInformation("Vultr instance of service {ServiceId} restored.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var own = await ReadOwnAsync(api, instance.Id, ct);
        if (own.Failure is { } failure)
        {
            return VultrInstanceAccess.ActionFor(failure);
        }

        var target = own.Value.FirstOrDefault(snapshot => snapshot.Id == context.RestorePointId);
        if (target is null)
        {
            return PanelActionResult.NotFound();
        }

        if (target.Status != VultrSnapshotStatus.Complete)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        VultrInstanceAccess.RequireSettled(instance);

        // The mark is written before the call, so a call whose outcome is not known is never sent twice: a restore
        // replaces the disk, and a repeat of the host's call must not do it again.
        await _marks.SetAsync(instance.Id, VultrMark.Restoring, true, ct);
        var restored = await api.RestoreSnapshotAsync(instance.Id, target.Id, ct);
        if (restored.Failure is { } refused)
        {
            await _marks.SetAsync(instance.Id, VultrMark.Restoring, false, ct);
            return VultrInstanceAccess.ActionFor(refused);
        }

        _logger.LogInformation("Vultr instance of service {ServiceId} restore asked.", context.Service.ServiceId);
        return PanelActionResult.Pending();
    }

    /// <summary>
    /// Deletes a snapshot of an instance. A snapshot that is not one of this instance's, or that is already gone, is
    /// answered <c>AlreadyApplied</c> and nothing is sent, so a service can never delete the snapshot of another.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the id of the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the snapshot was deleted now, <c>AlreadyApplied</c> when there is none to delete,
    /// <c>NotFound</c> for an instance the account does not hold.
    /// </returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<PanelActionResult> DeleteAsync(
        IVultrApi api,
        VirtualServerRestorePointContext context,
        CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var own = await ReadOwnAsync(api, loaded.Value.Id, ct);
        if (own.Failure is { } failure)
        {
            return VultrInstanceAccess.ActionFor(failure);
        }

        var target = own.Value.FirstOrDefault(snapshot => snapshot.Id == context.RestorePointId);
        if (target is null)
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteSnapshotAsync(target.Id, ct);
        if (deleted.Failure == VultrFailure.NotFound)
        {
            return PanelActionResult.AlreadyDone();
        }

        if (deleted.Failure is null)
        {
            _logger.LogInformation("Vultr snapshot of service {ServiceId} deleted.", context.Service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(deleted, PanelActionResult.Done());
    }

    /// <summary>
    /// Reads the snapshots of the account that the plugin took of one instance.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="instance">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshots whose description the plugin wrote for the instance, or the refusal.</returns>
    private static async Task<VultrResult<IReadOnlyList<VultrSnapshot>>> ReadOwnAsync(
        IVultrApi api,
        Guid instance,
        CancellationToken ct)
    {
        var all = await api.ListSnapshotsAsync(ct);
        return all.Failure is { } failure
            ? VultrResult<IReadOnlyList<VultrSnapshot>>.Fail(failure)
            : VultrResult<IReadOnlyList<VultrSnapshot>>.Accept(
                all.Value
                    .Where(snapshot => VultrSnapshotDescriptions.TryRead(snapshot.Description, instance, out _))
                    .ToList());
    }

    /// <summary>
    /// Picks the snapshot a create has to answer for when several carry its description (a race of two first calls can
    /// leave two). The choice does not depend on the order of the list: a finished snapshot wins, then one being taken,
    /// and only then one in a state the plugin does not know, so an unknown one never hides a good one.
    /// </summary>
    /// <param name="snapshots">The snapshots of the instance.</param>
    /// <param name="description">The description the create would write.</param>
    /// <returns>The snapshot, or <see langword="null"/> when none carries the description.</returns>
    private static VultrSnapshot? PickEarlier(IReadOnlyList<VultrSnapshot> snapshots, string description)
    {
        var matches = snapshots.Where(snapshot => snapshot.Description == description).ToList();
        return matches.FirstOrDefault(snapshot => snapshot.Status == VultrSnapshotStatus.Complete)
            ?? matches.FirstOrDefault(snapshot => snapshot.Status == VultrSnapshotStatus.Pending)
            ?? matches.FirstOrDefault();
    }

    /// <summary>
    /// Maps a snapshot of an instance to the restore point the host shows.
    /// </summary>
    /// <param name="snapshot">The snapshot; its description was written by the plugin for the instance.</param>
    /// <param name="instance">The platform's id of the instance.</param>
    /// <returns>The restore point, named as the host named it.</returns>
    private static VirtualServerRestorePoint ToRestorePoint(VultrSnapshot snapshot, Guid instance)
    {
        VultrSnapshotDescriptions.TryRead(snapshot.Description, instance, out var name);
        return new VirtualServerRestorePoint(snapshot.Id, name, snapshot.CreatedAt, snapshot.SizeBytes);
    }
}
