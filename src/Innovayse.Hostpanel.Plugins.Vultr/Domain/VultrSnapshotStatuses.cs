using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the <c>status</c> words of a Vultr snapshot. A word is matched by its exact name; nothing else is accepted, so
/// a snapshot in a state the plugin does not know is never taken for a finished one.
/// </summary>
public static class VultrSnapshotStatuses
{
    /// <summary>
    /// The word for a snapshot being taken.
    /// </summary>
    public const string Pending = "pending";

    /// <summary>
    /// The word for a snapshot that exists.
    /// </summary>
    public const string Complete = "complete";

    /// <summary>
    /// Reads a status word.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of a snapshot, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>The status; <see cref="VultrSnapshotStatus.Unknown"/> for a word the plugin does not know.</returns>
    public static VultrSnapshotStatus Parse(string? status)
    {
        return status switch
        {
            Pending => VultrSnapshotStatus.Pending,
            Complete => VultrSnapshotStatus.Complete,
            _ => VultrSnapshotStatus.Unknown,
        };
    }
}
