namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Configuration;

/// <summary>
/// The labels of the calls the plugin makes, used in log lines and exception messages instead of an address, so no
/// instance id or label appears in either.
/// </summary>
public static class VultrOperations
{
    /// <summary>
    /// Reads one instance.
    /// </summary>
    public const string GetInstance = "get instance";

    /// <summary>
    /// Looks the instances up by label.
    /// </summary>
    public const string FindInstances = "find instances";

    /// <summary>
    /// Reads a page of instances.
    /// </summary>
    public const string ListInstances = "list instances";

    /// <summary>
    /// Reads the plans.
    /// </summary>
    public const string ListPlans = "list plans";

    /// <summary>
    /// Reads the regions.
    /// </summary>
    public const string ListRegions = "list regions";

    /// <summary>
    /// Reads the operating systems.
    /// </summary>
    public const string ListSystems = "list operating systems";

    /// <summary>
    /// Creates an instance.
    /// </summary>
    public const string CreateInstance = "create instance";

    /// <summary>
    /// Deletes an instance.
    /// </summary>
    public const string DeleteInstance = "delete instance";

    /// <summary>
    /// Reads the traffic of one instance.
    /// </summary>
    public const string GetBandwidth = "get bandwidth";

    /// <summary>
    /// Powers an instance on.
    /// </summary>
    public const string Start = "start";

    /// <summary>
    /// Powers an instance off.
    /// </summary>
    public const string Halt = "halt";

    /// <summary>
    /// Restarts an instance.
    /// </summary>
    public const string Reboot = "reboot";

    /// <summary>
    /// Moves an instance to another plan.
    /// </summary>
    public const string ChangePlan = "change plan";

    /// <summary>
    /// Reinstalls the system an instance already runs.
    /// </summary>
    public const string Reinstall = "reinstall";

    /// <summary>
    /// Installs another system on an instance.
    /// </summary>
    public const string ChangeSystem = "change system";

    /// <summary>
    /// Reads the snapshots of the account.
    /// </summary>
    public const string ListSnapshots = "list snapshots";

    /// <summary>
    /// Takes a snapshot of an instance.
    /// </summary>
    public const string CreateSnapshot = "create snapshot";

    /// <summary>
    /// Deletes a snapshot.
    /// </summary>
    public const string DeleteSnapshot = "delete snapshot";

    /// <summary>
    /// Restores an instance from a snapshot.
    /// </summary>
    public const string RestoreSnapshot = "restore snapshot";
}
