using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;

/// <summary>
/// The paths of the Vultr API below its version segment, and the names of the instance actions.
/// </summary>
public static class VultrPaths
{
    /// <summary>
    /// The version segment every path starts with.
    /// </summary>
    public const string Version = "v2";

    /// <summary>
    /// The collection of instances.
    /// </summary>
    public const string Instances = "instances";

    /// <summary>
    /// The collection of plans.
    /// </summary>
    public const string Plans = "plans";

    /// <summary>
    /// The collection of regions.
    /// </summary>
    public const string Regions = "regions";

    /// <summary>
    /// The collection of operating systems.
    /// </summary>
    public const string OperatingSystems = "os";

    /// <summary>
    /// The action that powers an instance on.
    /// </summary>
    public const string Start = "start";

    /// <summary>
    /// The action that powers an instance off.
    /// </summary>
    public const string Halt = "halt";

    /// <summary>
    /// The action that restarts an instance.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// The action that reinstalls the system of an instance.
    /// </summary>
    public const string Reinstall = "reinstall";

    /// <summary>
    /// The part of an instance path that names its traffic.
    /// </summary>
    public const string Bandwidth = "bandwidth";

    /// <summary>
    /// The collection of snapshots.
    /// </summary>
    public const string Snapshots = "snapshots";

    /// <summary>
    /// The action that restores an instance from a snapshot.
    /// </summary>
    public const string Restore = "restore";

    /// <summary>
    /// Builds the path of one snapshot.
    /// </summary>
    /// <param name="id">
    /// The platform's id of the snapshot; it is escaped, so it can never carry anything into the path.
    /// </param>
    /// <returns>The path.</returns>
    public static string Snapshot(string id)
    {
        return $"{Snapshots}/{Uri.EscapeDataString(id)}";
    }

    /// <summary>
    /// Builds the path of one instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <returns>The path.</returns>
    public static string Instance(Guid id)
    {
        return $"{Instances}/{VultrReferences.Format(id)}";
    }

    /// <summary>
    /// Builds the path of an action on one instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="action">The name of the action, one of the constants of this class.</param>
    /// <returns>The path.</returns>
    public static string InstanceAction(Guid id, string action)
    {
        return $"{Instance(id)}/{action}";
    }
}
