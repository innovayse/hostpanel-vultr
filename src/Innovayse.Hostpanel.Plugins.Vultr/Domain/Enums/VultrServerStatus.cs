namespace Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

/// <summary>
/// The <c>server_status</c> Vultr reports for an instance. The values start at 1; a word the plugin does not know is
/// <see cref="Unknown"/>.
/// </summary>
public enum VultrServerStatus
{
    /// <summary>
    /// The platform reports no server state.
    /// </summary>
    None = 1,

    /// <summary>
    /// Another operation holds the instance.
    /// </summary>
    Locked = 2,

    /// <summary>
    /// The system is being installed or booted.
    /// </summary>
    InstallingBooting = 3,

    /// <summary>
    /// The server is up.
    /// </summary>
    Ok = 4,

    /// <summary>
    /// The platform reported a word the plugin does not know, or none.
    /// </summary>
    Unknown = 5,
}
