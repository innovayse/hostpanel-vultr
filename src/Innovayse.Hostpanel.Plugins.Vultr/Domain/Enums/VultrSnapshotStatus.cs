namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The <c>status</c> Vultr reports for a snapshot. The values start at 1; a word the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
public enum VultrSnapshotStatus
{
    /// <summary>
    /// The platform is still taking the snapshot in the background.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// The snapshot exists and an instance can be restored from it.
    /// </summary>
    Complete = 2,

    /// <summary>
    /// The platform reported a word the plugin does not know, or none.
    /// </summary>
    Unknown = 3,
}
