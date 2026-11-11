namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The <c>status</c> Vultr reports for an instance. The values start at 1; a word the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
public enum VultrInstanceStatus
{
    /// <summary>
    /// The instance is installed and not being changed.
    /// </summary>
    Active = 1,

    /// <summary>
    /// The instance is being created.
    /// </summary>
    Pending = 2,

    /// <summary>
    /// Vultr itself holds the instance back.
    /// </summary>
    Suspended = 3,

    /// <summary>
    /// The instance is being moved to another plan.
    /// </summary>
    Resizing = 4,

    /// <summary>
    /// The platform reported a word the plugin does not know, or none.
    /// </summary>
    Unknown = 5,
}
