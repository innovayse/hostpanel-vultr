using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the <c>power_status</c> words of a Vultr instance. A word is matched by its exact name; nothing else
/// is accepted.
/// </summary>
public static class VultrPowerStatuses
{
    /// <summary>
    /// The word for a powered on instance.
    /// </summary>
    public const string Running = "running";

    /// <summary>
    /// The word for a powered off instance.
    /// </summary>
    public const string Stopped = "stopped";

    /// <summary>
    /// Reads a power status word.
    /// </summary>
    /// <param name="status">
    /// The <c>power_status</c> member of an instance, or <see langword="null"/> when there is none.
    /// </param>
    /// <returns>The status; <see cref="VultrPowerStatus.Unknown"/> for a word the plugin does not know.</returns>
    public static VultrPowerStatus Parse(string? status)
    {
        return status switch
        {
            Running => VultrPowerStatus.Running,
            Stopped => VultrPowerStatus.Stopped,
            _ => VultrPowerStatus.Unknown,
        };
    }
}
