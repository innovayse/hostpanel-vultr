using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure;

/// <summary>
/// How a wait for an instance to reach a state ended: it reached the state, or the time ran out first. What a run out
/// wait means is the caller's to decide: a power change, a plan change and a delete answer that the platform is still
/// at work, while a create and a reinstall cannot, because their answer carries a password the host would lose.
/// </summary>
internal sealed class VultrWait
{
    /// <summary>
    /// The instance as it was when it reached the state, or <see langword="null"/> when the time ran out.
    /// </summary>
    private readonly VultrInstance? _instance;

    /// <summary>
    /// Whether the instance was seen changing before the time ran out.
    /// </summary>
    private readonly bool _changeSeen;

    /// <summary>
    /// Initializes the wait.
    /// </summary>
    /// <param name="instance">The instance that reached the state, or <see langword="null"/>.</param>
    /// <param name="changeSeen">Whether the instance was seen changing.</param>
    private VultrWait(VultrInstance? instance, bool changeSeen)
    {
        _instance = instance;
        _changeSeen = changeSeen;
    }

    /// <summary>
    /// Gets a value indicating whether the instance reached the state.
    /// </summary>
    public bool IsReached => _instance is not null;

    /// <summary>
    /// Builds the end of a wait that reached the state.
    /// </summary>
    /// <param name="instance">The instance as it was when it reached the state.</param>
    /// <returns>The wait.</returns>
    public static VultrWait Reached(VultrInstance instance)
    {
        return new VultrWait(instance, true);
    }

    /// <summary>
    /// Builds the end of a wait whose time ran out.
    /// </summary>
    /// <param name="changeSeen">Whether the instance was seen changing before the time ran out.</param>
    /// <returns>The wait.</returns>
    public static VultrWait RanOut(bool changeSeen)
    {
        return new VultrWait(null, changeSeen);
    }

    /// <summary>
    /// Takes the instance that reached the state, for a caller that cannot answer that the platform is still at work.
    /// </summary>
    /// <param name="operation">The label of the call that started the change, for the exception.</param>
    /// <returns>The instance as it was when it reached the state.</returns>
    /// <exception cref="VultrApiException">The time ran out before the instance reached the state.</exception>
    public VultrInstance Require(string operation)
    {
        return _instance ?? throw new VultrApiException(
            VultrApiFailureKind.Unsettled,
            operation,
            _changeSeen
                ? "the instance did not reach the wanted state in time"
                : "the instance did not show the change in time");
    }
}
