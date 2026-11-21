namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The facts the plugin keeps about an instance in the host's plugin store, because Vultr has no field for them and an
/// instance tag is replaced as a whole, so one written by someone else can be lost. The values are fixed.
/// </summary>
public enum VultrMark
{
    /// <summary>
    /// The host suspended the instance: it is halted and a client may neither start nor change it.
    /// </summary>
    Suspended = 1,

    /// <summary>
    /// A reinstall was started and its end has not been seen, so the disk may already have been erased. A repeat of the
    /// rebuild must not erase it a second time.
    /// </summary>
    Reinstalling = 2,

    /// <summary>
    /// A restore from a snapshot was sent and the instance has not been seen settled since. The restore replaces the
    /// disk, so a repeat of the call must not send it again.
    /// </summary>
    Restoring = 3,

    /// <summary>
    /// A plan change was sent and the instance has not been seen on the new plan since, so a repeat of the call does
    /// not send it again while the platform still shows the old plan.
    /// </summary>
    ChangingPlan = 4,
}
