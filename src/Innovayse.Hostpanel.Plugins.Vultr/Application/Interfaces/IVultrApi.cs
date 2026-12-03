using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;

/// <summary>
/// The calls the plugin makes to one Vultr account. Every method returns the value, or a clear, final refusal as a
/// <see cref="VultrResult"/>; an answer that leaves the outcome unknown (a rate limit, a server error, any other client
/// error, an answer that is too large or too slow, a create or a reinstall that does not show in time) is thrown as a
/// <see cref="Domain.Exceptions.VultrApiException"/>, as is an unreachable platform. A method that starts a change
/// returns only after the change has happened, or, for a power change, a plan change or a delete, after the bounded
/// wait with <see cref="Domain.Enums.VultrFailure.Unfinished"/> when the platform has not shown it yet.
/// </summary>
public interface IVultrApi
{
    /// <summary>
    /// Reads an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance, or <c>NotFound</c> when the account holds none under the id.</returns>
    Task<VultrResult<VultrInstance>> GetInstanceAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Reads the traffic of an instance, day by day.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The traffic, or <c>NotFound</c> when the account holds no instance under the id.</returns>
    Task<VultrResult<VultrBandwidth>> GetBandwidthAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Finds the instances that carry a label. Vultr does not keep labels unique, so there can be several.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every instance whose label equals the text exactly; empty when there is none.</returns>
    Task<VultrResult<IReadOnlyList<VultrInstance>>> FindInstancesByLabelAsync(string label, CancellationToken ct);

    /// <summary>
    /// Reads one page of the instances of the account.
    /// </summary>
    /// <param name="cursor">The cursor of the page, or <see langword="null"/> for the first page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page.</returns>
    Task<VultrResult<VultrPage<VultrInstance>>> ListInstancesAsync(string? cursor, CancellationToken ct);

    /// <summary>
    /// Lists the plans that can be ordered in a region, every plan once.
    /// </summary>
    /// <param name="region">The id of the region.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plans.</returns>
    Task<VultrResult<IReadOnlyList<VirtualServerPlan>>> ListPlansAsync(string region, CancellationToken ct);

    /// <summary>
    /// Lists the regions of the platform, every region once, each with the plans <see cref="ListPlansAsync"/> lists
    /// for it.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The locations; the id of a location is the region id.</returns>
    Task<VultrResult<IReadOnlyList<VirtualServerLocation>>> ListLocationsAsync(CancellationToken ct);

    /// <summary>
    /// Finds a plan by its id.
    /// </summary>
    /// <param name="region">The id of the region the plan must be offered in.</param>
    /// <param name="planId">The id of the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plan, or <c>NotFound</c> when there is no such plan to order in the region.</returns>
    Task<VultrResult<VirtualServerPlan>> FindPlanAsync(string region, string planId, CancellationToken ct);

    /// <summary>
    /// Lists the operating systems an instance can be created or reinstalled from, every system once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The images; the id of an image is the number Vultr gives the system, as text.</returns>
    Task<VultrResult<IReadOnlyList<VirtualServerImage>>> ListImagesAsync(CancellationToken ct);

    /// <summary>
    /// Finds an operating system by its id.
    /// </summary>
    /// <param name="osId">The number Vultr gives the system.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The image, or <c>NotFound</c> when there is no such system to install.</returns>
    Task<VultrResult<VirtualServerImage>> FindImageAsync(int osId, CancellationToken ct);

    /// <summary>
    /// Creates an instance and waits until it is installed, powered on and up.
    /// </summary>
    /// <param name="instance">What to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The instance with the root password the platform generated, or the refusal.</returns>
    Task<VultrResult<VultrCreatedInstance>> CreateInstanceAsync(VultrNewInstance instance, CancellationToken ct);

    /// <summary>
    /// Powers an instance on and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<VultrResult> StartAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Powers an instance off and waits for it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<VultrResult> HaltAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Restarts an instance. The platform reports no state that changes, so there is nothing to wait for.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<VultrResult> RebootAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Deletes an instance and waits until the platform no longer holds it. Vultr bills an instance until this
    /// succeeds.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such instance.</returns>
    Task<VultrResult> DeleteInstanceAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Moves an instance to another plan and waits until it has settled on it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="planId">The id of the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<VultrResult> ChangePlanAsync(Guid id, string planId, CancellationToken ct);

    /// <summary>
    /// Reinstalls the system the instance already runs, erasing its disk, and waits until it is up.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The root password the platform generated when its answer carries one, or the refusal.</returns>
    Task<VultrResult<VultrRootPassword>> ReinstallAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Installs another operating system on the instance, erasing its disk, and waits until it is up.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="osId">The number Vultr gives the system.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The root password the platform generated when its answer carries one, or the refusal.</returns>
    Task<VultrResult<VultrRootPassword>> ChangeSystemAsync(Guid id, int osId, CancellationToken ct);

    /// <summary>
    /// Lists every snapshot of the account, whichever instance it was taken of.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The snapshots, finished or not; empty when the account holds none.</returns>
    Task<VultrResult<IReadOnlyList<VultrSnapshot>>> ListSnapshotsAsync(CancellationToken ct);

    /// <summary>
    /// Asks the platform to take a snapshot of an instance. The platform takes it in the background, so the call
    /// returns as soon as the platform has accepted it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="description">The description to take the snapshot with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal.</returns>
    Task<VultrResult> CreateSnapshotAsync(Guid id, string description, CancellationToken ct);

    /// <summary>
    /// Deletes a snapshot.
    /// </summary>
    /// <param name="snapshotId">The platform's id of the snapshot, as the listing returned it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such snapshot.</returns>
    Task<VultrResult> DeleteSnapshotAsync(string snapshotId, CancellationToken ct);

    /// <summary>
    /// Asks the platform to restore an instance from a snapshot, replacing its disk. The platform does the work in the
    /// background, so the call returns as soon as the platform has accepted it.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="snapshotId">The platform's id of the snapshot, as the listing returned it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the refusal; <c>NotFound</c> when the account holds no such instance.</returns>
    Task<VultrResult> RestoreSnapshotAsync(Guid id, string snapshotId, CancellationToken ct);
}
