using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Vultr.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Vultr.Application;

/// <summary>
/// What every operation on an existing instance shares: reading the instance the host's reference names, turning a
/// failure into an outcome, and refusing to act on an instance that is in the middle of another change.
/// </summary>
internal static class VultrInstanceAccess
{
    /// <summary>
    /// Reads the instance a service refers to.
    /// </summary>
    /// <param name="api">The client of the account.</param>
    /// <param name="service">The service; its reference is the platform's id of the instance.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The instance, or <c>NotFound</c> when the reference is not one the plugin issued or the account holds no such
    /// instance.
    /// </returns>
    public static Task<VultrResult<VultrInstance>> LoadAsync(IVultrApi api, PanelService service, CancellationToken ct)
    {
        return VultrReferences.TryParse(service.ProvisioningRef, out var id)
            ? api.GetInstanceAsync(id, ct)
            : Task.FromResult(VultrResult<VultrInstance>.Fail(VultrFailure.NotFound));
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns no value.
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>
    /// <c>NotFound</c> for a missing instance, <c>Pending</c> for a change the platform has not finished, otherwise a
    /// refusal.
    /// </returns>
    public static PanelActionResult ActionFor(VultrFailure failure)
    {
        return failure switch
        {
            VultrFailure.NotFound => PanelActionResult.NotFound(),
            VultrFailure.Unfinished => PanelActionResult.Pending(),
            _ => PanelActionResult.Refused(VultrErrors.ToRefusal(failure)),
        };
    }

    /// <summary>
    /// Turns the result of a call that returns no value into the answer of an operation.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="onSuccess">The answer when the call succeeded.</param>
    /// <returns><paramref name="onSuccess"/>, or the answer for the failure.</returns>
    public static PanelActionResult ActionFor(VultrResult result, PanelActionResult onSuccess)
    {
        return result.Failure is { } failure ? ActionFor(failure) : onSuccess;
    }

    /// <summary>
    /// Turns a failure into the answer of an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="failure">The failure.</param>
    /// <returns><c>NotFound</c> for a missing instance, otherwise a refusal.</returns>
    public static ValueResult<T, PanelRefusalReason> ValueFor<T>(VultrFailure failure)
        where T : class
    {
        return failure == VultrFailure.NotFound
            ? ValueResult<T, PanelRefusalReason>.NotFound()
            : ValueResult<T, PanelRefusalReason>.Refused(VultrErrors.ToRefusal(failure));
    }

    /// <summary>
    /// Builds the refusal of an operation that returns no value for an instance the host has suspended, which the
    /// client may neither start nor change.
    /// </summary>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    public static PanelActionResult Suspended()
    {
        return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Builds the refusal of an operation that returns a value for an instance the host has suspended, which the client
    /// may neither start nor change.
    /// </summary>
    /// <typeparam name="T">The kind of value the operation answers.</typeparam>
    /// <returns>A refusal with <see cref="PanelRefusalReason.AccessDenied"/>.</returns>
    public static ValueResult<T, PanelRefusalReason> Suspended<T>()
        where T : class
    {
        return ValueResult<T, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
    }

    /// <summary>
    /// Makes sure an instance is in no change of state, the only condition an operation can act on.
    /// </summary>
    /// <param name="instance">The instance.</param>
    /// <exception cref="VultrApiException">
    /// The instance is being created, moved, reinstalled or held by another operation, or its state is unknown. The
    /// host retries the operation when the platform has finished.
    /// </exception>
    public static void RequireSettled(VultrInstance instance)
    {
        if (!instance.IsSettled)
        {
            throw new VultrApiException(
                VultrApiFailureKind.Unsettled,
                "the instance is changing state or its state is unknown");
        }
    }
}
