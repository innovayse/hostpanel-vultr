using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// An instance of Vultr as far as the plugin needs to know it.
/// </summary>
/// <param name="Id">The platform's id of the instance, a UUID; its text is the provisioning reference.</param>
/// <param name="Label">The label; the plugin sets it to the name the host chose.</param>
/// <param name="Status">The status the platform reports.</param>
/// <param name="PowerStatus">Whether the instance is powered on.</param>
/// <param name="ServerStatus">The state of the server inside the instance.</param>
/// <param name="PlanId">The id of the plan the instance runs on.</param>
/// <param name="OsId">The id of the operating system installed.</param>
/// <param name="Region">The id of the region the instance runs in.</param>
/// <param name="Tags">Every tag the instance carries.</param>
/// <param name="Ipv4Address">
/// The primary IPv4 address, or <see langword="null"/> when the instance has none yet.
/// </param>
/// <param name="Ipv6Address">The primary IPv6 address, or <see langword="null"/> when the instance has none.</param>
/// <param name="MemoryBytes">
/// The memory of the plan in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="DiskBytes">
/// The disk of the plan in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
/// <param name="BandwidthBytes">
/// The traffic the plan allows in a month in bytes, or <see langword="null"/> when the platform does not say.
/// </param>
public sealed record VultrInstance(
    Guid Id,
    string Label,
    VultrInstanceStatus Status,
    VultrPowerStatus PowerStatus,
    VultrServerStatus ServerStatus,
    string PlanId,
    int OsId,
    string Region,
    IReadOnlyList<string> Tags,
    string? Ipv4Address,
    string? Ipv6Address,
    long? MemoryBytes,
    long? DiskBytes,
    long? BandwidthBytes)
{
    /// <summary>
    /// Gets the provisioning reference of the instance: its id as text.
    /// </summary>
    public string Reference => VultrReferences.Format(Id);

    /// <summary>
    /// Gets a value indicating whether the host suspended the instance.
    /// </summary>
    public bool IsSuspended => VultrTags.IsSuspended(Tags);

    /// <summary>
    /// Gets a value indicating whether the instance is in no change of state, so an operation can act on it.
    /// </summary>
    public bool IsSettled =>
        Status == VultrInstanceStatus.Active && ServerStatus is (VultrServerStatus.None or VultrServerStatus.Ok);

    /// <summary>
    /// Gets a value indicating whether the instance is installed, powered on and up.
    /// </summary>
    public bool IsReady =>
        Status == VultrInstanceStatus.Active
        && PowerStatus == VultrPowerStatus.Running
        && ServerStatus == VultrServerStatus.Ok;

    /// <summary>
    /// Gets the power state the host shows: suspended wins over the platform's status; a state in between is shown as
    /// provisioning.
    /// </summary>
    public VirtualServerPowerState? PowerState
    {
        get
        {
            if (IsSuspended || Status == VultrInstanceStatus.Suspended)
            {
                return VirtualServerPowerState.Suspended;
            }

            if (Status is VultrInstanceStatus.Pending or VultrInstanceStatus.Resizing
                || ServerStatus is VultrServerStatus.InstallingBooting or VultrServerStatus.Locked)
            {
                return VirtualServerPowerState.Provisioning;
            }

            return PowerStatus switch
            {
                VultrPowerStatus.Running => VirtualServerPowerState.Running,
                VultrPowerStatus.Stopped => VirtualServerPowerState.Stopped,
                _ => null,
            };
        }
    }
}
