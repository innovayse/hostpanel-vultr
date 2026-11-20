using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Vultr.Application;

/// <summary>
/// Start, stop, reboot, suspend and unsuspend. Every operation reads the instance first and acts only when its state is
/// not already the wanted one, so a repeat is a success. Vultr has no suspension the host can set: a suspended instance
/// is halted and carries the <see cref="VultrMark.Suspended"/> mark in the plugin store, and a start, a reboot, a plan
/// change, a reinstall and a system change are refused for it until the mark is cleared. The mark is set before the
/// halt, so a client cannot start an instance between the two steps.
/// </summary>
internal sealed class VultrPowerOperations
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
    public VultrPowerOperations(ILogger logger, IVultrMarks marks)
    {
        _logger = logger;
        _marks = marks;
    }

    /// <summary>
    /// Powers an instance on.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for a running instance, <c>AccessDenied</c> for a suspended one, otherwise the outcome of
    /// the start.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> StartAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return VultrInstanceAccess.Suspended();
        }

        if (instance.PowerStatus == VultrPowerStatus.Running)
        {
            return PanelActionResult.AlreadyDone();
        }

        VultrInstanceAccess.RequireSettled(instance);
        var started = await api.StartAsync(instance.Id, ct);
        if (started.Failure is null)
        {
            _logger.LogInformation("Vultr instance of service {ServiceId} powered on.", service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(started, PanelActionResult.Done());
    }

    /// <summary>
    /// Powers an instance off.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>AlreadyApplied</c> for an instance that is off, otherwise the outcome of the halt.</returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> StopAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (instance.PowerStatus == VultrPowerStatus.Stopped)
        {
            return PanelActionResult.AlreadyDone();
        }

        VultrInstanceAccess.RequireSettled(instance);
        var halted = await api.HaltAsync(instance.Id, ct);
        if (halted.Failure is null)
        {
            _logger.LogInformation("Vultr instance of service {ServiceId} halted.", service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(halted, PanelActionResult.Done());
    }

    /// <summary>
    /// Restarts an instance.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AccessDenied</c> for a suspended instance, <c>Other</c> for an instance that is off (it is started, not
    /// restarted), otherwise the outcome of the reboot.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> RebootAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return VultrInstanceAccess.Suspended();
        }

        VultrInstanceAccess.RequireSettled(instance);
        if (instance.PowerStatus == VultrPowerStatus.Stopped)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var rebooted = await api.RebootAsync(instance.Id, ct);
        if (rebooted.Failure is null)
        {
            _logger.LogInformation("Vultr instance of service {ServiceId} rebooted.", service.ServiceId);
        }

        return VultrInstanceAccess.ActionFor(rebooted, PanelActionResult.Done());
    }

    /// <summary>
    /// Suspends an instance: marks it, then halts it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance that is marked and off, otherwise <c>Succeeded</c> once both steps are in
    /// place.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown, or the instance is changing state.
    /// </exception>
    public async Task<PanelActionResult> SuspendAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        VultrInstanceAccess.RequireSettled(instance);
        var changed = false;
        if (!await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            await _marks.SetAsync(instance.Id, VultrMark.Suspended, true, ct);
            changed = true;
        }

        if (instance.PowerStatus == VultrPowerStatus.Running)
        {
            var halted = await api.HaltAsync(instance.Id, ct);
            if (halted.Failure is { } notHalted)
            {
                return VultrInstanceAccess.ActionFor(notHalted);
            }

            changed = true;
        }

        if (changed)
        {
            _logger.LogInformation("Vultr instance of service {ServiceId} suspended.", service.ServiceId);
        }

        return changed ? PanelActionResult.Done() : PanelActionResult.AlreadyDone();
    }

    /// <summary>
    /// Lifts a suspension by clearing the mark. The instance stays off until the host starts it.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service and its instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <c>AlreadyApplied</c> for an instance that is not marked, otherwise <c>Succeeded</c> once the mark is cleared.
    /// </returns>
    /// <exception cref="VultrApiException">
    /// The platform answered something that leaves the outcome unknown.
    /// </exception>
    public async Task<PanelActionResult> UnsuspendAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        var loaded = await VultrInstanceAccess.LoadAsync(api, service, ct);
        if (loaded.Failure is { } missing)
        {
            return VultrInstanceAccess.ActionFor(missing);
        }

        var instance = loaded.Value;
        if (!await _marks.IsSetAsync(instance.Id, VultrMark.Suspended, ct))
        {
            return PanelActionResult.AlreadyDone();
        }

        await _marks.SetAsync(instance.Id, VultrMark.Suspended, false, ct);
        _logger.LogInformation("Vultr instance of service {ServiceId} unsuspended.", service.ServiceId);
        return PanelActionResult.Done();
    }
}
