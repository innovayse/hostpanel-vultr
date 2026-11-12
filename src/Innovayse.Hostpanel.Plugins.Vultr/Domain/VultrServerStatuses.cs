using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the <c>server_status</c> words of a Vultr instance. A word is matched by its exact name; nothing else is
/// accepted.
/// </summary>
public static class VultrServerStatuses
{
    /// <summary>
    /// The word for an instance with no reported server state.
    /// </summary>
    public const string None = "none";

    /// <summary>
    /// The word for an instance another operation holds.
    /// </summary>
    public const string Locked = "locked";

    /// <summary>
    /// The word for an instance whose system is being installed or booted.
    /// </summary>
    public const string InstallingBooting = "installingbooting";

    /// <summary>
    /// The word for an instance whose server is up.
    /// </summary>
    public const string Ok = "ok";

    /// <summary>
    /// Reads a server status word.
    /// </summary>
    /// <param name="status">
    /// The <c>server_status</c> member of an instance, or <see langword="null"/> when there is none.
    /// </param>
    /// <returns>The status; <see cref="VultrServerStatus.Unknown"/> for a word the plugin does not know.</returns>
    public static VultrServerStatus Parse(string? status)
    {
        return status switch
        {
            None => VultrServerStatus.None,
            Locked => VultrServerStatus.Locked,
            InstallingBooting => VultrServerStatus.InstallingBooting,
            Ok => VultrServerStatus.Ok,
            _ => VultrServerStatus.Unknown,
        };
    }
}
