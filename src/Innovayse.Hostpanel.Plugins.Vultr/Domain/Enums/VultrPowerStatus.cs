namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The <c>power_status</c> Vultr reports for an instance. The values start at 1; a word the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
public enum VultrPowerStatus
{
    /// <summary>
    /// The instance is powered on.
    /// </summary>
    Running = 1,

    /// <summary>
    /// The instance is powered off.
    /// </summary>
    Stopped = 2,

    /// <summary>
    /// The platform reported a word the plugin does not know, or none.
    /// </summary>
    Unknown = 3,
}
