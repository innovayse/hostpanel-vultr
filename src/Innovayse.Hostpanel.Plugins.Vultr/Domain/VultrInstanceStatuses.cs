using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the <c>status</c> words of a Vultr instance. A word is matched by its exact name; nothing else is accepted.
/// </summary>
public static class VultrInstanceStatuses
{
    /// <summary>
    /// The word for an installed instance.
    /// </summary>
    public const string Active = "active";

    /// <summary>
    /// The word for an instance being created.
    /// </summary>
    public const string Pending = "pending";

    /// <summary>
    /// The word for an instance Vultr holds back.
    /// </summary>
    public const string Suspended = "suspended";

    /// <summary>
    /// The word for an instance being moved to another plan.
    /// </summary>
    public const string Resizing = "resizing";

    /// <summary>
    /// Reads a status word.
    /// </summary>
    /// <param name="status">
    /// The <c>status</c> member of an instance, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>The status; <see cref="VultrInstanceStatus.Unknown"/> for a word the plugin does not know.</returns>
    public static VultrInstanceStatus Parse(string? status)
    {
        return status switch
        {
            Active => VultrInstanceStatus.Active,
            Pending => VultrInstanceStatus.Pending,
            Suspended => VultrInstanceStatus.Suspended,
            Resizing => VultrInstanceStatus.Resizing,
            _ => VultrInstanceStatus.Unknown,
        };
    }
}
