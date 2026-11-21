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
/// Create, terminate, reinstall, change plan and reset the root password. A create is keyed on the label and on the
/// <c>hostpanel-service-&lt;id&gt;</c> tag: Vultr does not keep labels unique, so an instance that holds the label and
/// carries the tag of the same service is the earlier attempt and is answered <c>AlreadyApplied</c>; an instance that
/// holds the label without that tag makes the name unusable and the create is refused. A terminate really deletes the
/// instance, because Vultr bills it until it is gone, and an instance is only treated as gone when the platform itself
/// answers that it does not exist.
/// </summary>
internal sealed class VultrLifecycleOperations
{
    /// <summary>
    /// Structured logger; it receives only service ids.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The marks of the instances: a rebuild is refused for a suspended one and a reinstall that was started is
    /// remembered, so it is not run twice; a deleted instance loses its marks.
    /// </summary>
    private readonly IVultrMarks _marks;

    /// <summary>
    /// Initializes the operations.
    /// </summary>
    /// <param name="logger">Structured logger.</param>
    /// <param name="marks">The marks of the instances.</param>
    public VultrLifecycleOperations(ILogger logger, IVultrMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Creates an instance, or finds the one an earlier attempt created.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The create.</param>
    /// <param name="region">
    /// The region id from the plugin settings, or <see langword="null"/> when there is none.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance, or a refusal. The root password the platform generated is returned only by the call that created
    /// the instance. An earlier attempt is answered <c>AlreadyApplied</c> with no password and
    /// <c>PasswordUnknown</c>, because the plugin has none to hand back and Vultr never applies the requested one.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, the new instance did not come up in time, or
    /// the instance of an earlier attempt is still being created.
    /// </exception>
    public async Task<ValueResult<VirtualServerInstance, PanelRefusalReason>> CreateAsync(
        IVultrApi api,
        VirtualServerCreateContext context,
        string? region,
        CancellationToken ct)
    {
        if (!VultrNames.IsValid(context.Name))
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        if (string.IsNullOrWhiteSpace(context.Plan.Name))
        {
            return Refused(PanelRefusalReason.PackageUnknown);
        }

        if (!VultrSystemIds.TryParse(context.ImageId, out var osId))
        {
            return Refused(PanelRefusalReason.ImageUnknown);
        }

        if (context.SshPublicKey is { } key && !VultrUserData.IsValidKey(key))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (region is null || !VultrRegions.IsValid(region))
        {
            return Refused(PanelRefusalReason.Other);
        }

        if (VultrProductOptions.Read(context.ProductOptions) is not { } options)
        {
            return Refused(PanelRefusalReason.Other);
        }

        var existing = await api.FindInstancesByLabelAsync(context.Name, ct);
        if (existing.Failure is { } lookup)
        {
            return Refused(VultrErrors.ToRefusal(lookup));
        }

        if (existing.Value.Count > 0)
        {
            return EarlierAttempt(existing.Value, context.Service.ServiceId);
        }

        var plan = await api.FindPlanAsync(region, context.Plan.Name, ct);
        if (plan.Failure is { } planFailure)
        {
            return planFailure == VultrFailure.NotFound
                ? Refused(PanelRefusalReason.PackageUnknown)
                : Refused(VultrErrors.ToRefusal(planFailure));
        }

        var image = await api.FindImageAsync(osId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == VultrFailure.NotFound
                ? Refused(PanelRefusalReason.ImageUnknown)
                : Refused(VultrErrors.ToRefusal(imageFailure));
        }

        var created = await api.CreateInstanceAsync(
            new VultrNewInstance(
                context.Name,
                region,
                context.Plan.Name,
                osId,
                context.Service.ServiceId,
                context.SshPublicKey,
                options),
            ct);
        if (created.Failure is { } failure)
        {
            return Refused(VultrErrors.ToRefusal(failure));
        }

        _logger.LogInformation("Vultr instance created for service {ServiceId}.", context.Service.ServiceId);
        var instance = created.Value.Instance;
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance(
                instance.Reference,
                instance.Ipv4Address,
                instance.Ipv6Address,
                created.Value.RootPassword.Value));
    }

    /// <summary>
    /// Deletes an instance for good.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>Succeeded</c> when the instance was deleted now, <c>AlreadyApplied</c> when the platform holds no such
    /// instance (or the host never got a reference), <c>Pending</c> when the platform accepted the delete and still
    /// holds the instance after the wait (the host repeats the call), <c>Refused</c> when the platform refused and the
    /// instance is still there.
    /// </returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<PanelActionResult> TerminateAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        if (!VultrReferences.TryParse(service.ProvisioningRef, out var id))
        {
            return PanelActionResult.AlreadyDone();
        }

        var deleted = await api.DeleteInstanceAsync(id, ct);
        if (deleted.Failure is { } failure)
        {
            if (failure != VultrFailure.NotFound)
            {
                return VultrInstanceAccess.ActionFor(failure);
            }

            await _marks.ClearAsync(id, ct);
            return PanelActionResult.AlreadyDone();
        }

        await _marks.ClearAsync(id, ct);
        _logger.LogInformation("Vultr instance of service {ServiceId} deleted.", service.ServiceId);
        return PanelActionResult.Done();
    }

    /// <summary>
    /// Reinstalls an instance from an image, erasing its disk. An image that is the system the instance already runs is
    /// reinstalled; any other image is installed in its place. The plugin sets <see cref="VultrMark.Reinstalling"/>
    /// before it sends the call and clears it when the platform has refused the call or the reinstall has been seen to
    /// end. A call that is thrown (the platform did not show the end in time) leaves the mark, because the disk may
    /// already be erased and a repeat must not erase it again: the repeat waits until the instance has settled, clears
    /// the mark and answers <c>Other</c>, because the root password the platform generated was only in the answer of the
    /// first call and is lost. The client asks for a new rebuild if a password is needed.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the image.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The root password the platform generated, or a refusal. An answer that carries no password is refused with
    /// <c>Other</c>, because a missing password would read as the requested one having been applied, which Vultr never
    /// does; the disk has been erased by then, and a new rebuild reinstalls the system and answers the password. A
    /// repeat of a reinstall that was started and not seen to end is refused with <c>Other</c> and sends no call.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, the instance is changing state, or it did not
    /// show the reinstall in time.
    /// </exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> RebuildAsync(
        IVultrApi api,
        VirtualServerRebuildContext context,
        CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, context.Service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ValueFor<VirtualServerRootPassword>(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return VultrInstanceAccess.Suspended<VirtualServerRootPassword>();
        }

        if (!VultrSystemIds.TryParse(context.ImageId, out var osId))
        {
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown);
        }

        VultrInstanceAccess.RequireSettled(instance);
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Reinstalling, ct))
        {
            await _marks.SetAsync(instance.Id, VultrMark.Reinstalling, false, ct);
            _logger.LogWarning(
                "Vultr reinstall of service {ServiceId} was started earlier and is not run again.",
                context.Service.ServiceId);
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var image = await api.FindImageAsync(osId, ct);
        if (image.Failure is { } imageFailure)
        {
            return imageFailure == VultrFailure.NotFound
                ? ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.ImageUnknown)
                : VultrInstanceAccess.ValueFor<VirtualServerRootPassword>(imageFailure);
        }

        await _marks.SetAsync(instance.Id, VultrMark.Reinstalling, true, ct);
        var rebuilt = instance.OsId == osId
            ? await api.ReinstallAsync(instance.Id, ct)
            : await api.ChangeSystemAsync(instance.Id, osId, ct);
        await _marks.SetAsync(instance.Id, VultrMark.Reinstalling, false, ct);
        if (rebuilt.Failure is { } failure)
        {
            return VultrInstanceAccess.ValueFor<VirtualServerRootPassword>(failure);
        }

        _logger.LogInformation("Vultr instance of service {ServiceId} reinstalled.", context.Service.ServiceId);
        if (rebuilt.Value.Value is not { } password)
        {
            _logger.LogWarning(
                "Vultr reinstall of service {ServiceId} answered no root password.",
                context.Service.ServiceId);
            return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        return ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(password));
    }

    /// <summary>
    /// Moves an instance to another plan. Vultr cannot shrink a disk, so a plan with a smaller disk than the instance
    /// has now is refused.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance and the plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance already on the plan, <c>PackageUnknown</c> for a plan that cannot be
    /// ordered in the region of the instance, <c>Pending</c> when the platform accepted the move and had not settled
    /// the instance on the plan when the wait ended, otherwise the outcome of the move.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> ChangePlanAsync(
        IVultrApi api,
        PanelChangePackageContext context,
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

        if (instance.PlanId == context.Package.Name)
        {
            if (!instance.IsSettled)
            {
                return PanelActionResult.Pending();
            }

            await _marks.SetAsync(instance.Id, VultrMark.ChangingPlan, false, ct);
            return PanelActionResult.AlreadyDone();
        }

        if (!instance.IsSettled && await _marks.IsSetAsync(instance.Id, VultrMark.ChangingPlan, ct))
        {
            return PanelActionResult.Pending();
        }

        var plan = await api.FindPlanAsync(instance.Region, context.Package.Name, ct);
        if (plan.Failure is { } planFailure)
        {
            return planFailure == VultrFailure.NotFound
                ? PanelActionResult.Refused(PanelRefusalReason.PackageUnknown)
                : VultrInstanceAccess.ActionFor(planFailure);
        }

        if (plan.Value.DiskBytes is { } targetDisk && instance.DiskBytes is { } currentDisk && targetDisk < currentDisk)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        VultrInstanceAccess.RequireSettled(instance);

        // The mark is written before the call and kept while the platform has not shown the move, so a repeat that
        // finds the instance still changing answers Pending and does not send the move again.
        await _marks.SetAsync(instance.Id, VultrMark.ChangingPlan, true, ct);
        var moved = await api.ChangePlanAsync(instance.Id, context.Package.Name, ct);
        if (moved.Failure != VultrFailure.Unfinished)
        {
            await _marks.SetAsync(instance.Id, VultrMark.ChangingPlan, false, ct);
        }

        if (moved.Failure is null)
        {
            _logger.LogInformation(
                "Vultr instance of service {ServiceId} moved to another plan.",
                context.Service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(moved, PanelActionResult.Done());
    }

    /// <summary>
    /// Answers a reset of the root password. The Vultr API has no call that sets or resets the password of a running
    /// instance, so an instance the account holds is answered <c>NotSupported</c>.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="context">The instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>NotFound</c> for an instance the account does not hold, otherwise <c>NotSupported</c>.</returns>
    /// <exception cref="VultrApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<ValueResult<VirtualServerRootPassword, PanelRefusalReason>> ResetRootPasswordAsync(
        IVultrApi api,
        PanelChangePasswordContext context,
        CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, context.Service, ct);
        return loaded.Failure is { } missing
            ? VultrInstanceAccess.ValueFor<VirtualServerRootPassword>(missing)
            : ValueResult<VirtualServerRootPassword, PanelRefusalReason>.NotSupported();
    }

    /// <summary>
    /// Builds a refused create.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <returns>The refusal.</returns>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> Refused(PanelRefusalReason reason)
    {
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);
    }

    /// <summary>
    /// Answers a create that found instances under its label: the earlier attempt of the same service, or a stranger's
    /// instance.
    /// </summary>
    /// <param name="holders">The instances that hold the label; at least one.</param>
    /// <param name="serviceId">The host's id of the service that asks.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> with the reference of the instance that carries the tag of the same service, otherwise
    /// <c>NameInvalid</c>. The root password was returned once, by the call that created the instance, and is never
    /// available again, so the answer holds none and says so with <c>PasswordUnknown</c>, which makes the host offer a
    /// root password reset.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The earlier instance is still being created or changed, so its address and state are not final and the host has
    /// to ask again.
    /// </exception>
    private static ValueResult<VirtualServerInstance, PanelRefusalReason> EarlierAttempt(
        IReadOnlyList<VultrInstance> holders,
        int serviceId)
    {
        var earlier = holders.FirstOrDefault(holder => VultrTags.IsOwnedBy(holder.Tags, serviceId));
        if (earlier is null)
        {
            return Refused(PanelRefusalReason.NameInvalid);
        }

        VultrInstanceAccess.RequireSettled(earlier);
        return ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(
            new VirtualServerInstance(earlier.Reference, earlier.Ipv4Address, earlier.Ipv6Address, null)
            {
                PasswordUnknown = true,
            });
    }
}
