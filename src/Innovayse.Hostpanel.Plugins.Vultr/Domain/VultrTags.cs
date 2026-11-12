using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The two tags the plugin keeps on a Vultr instance. The first records which Hostpanel service created the instance,
/// which is how a retried create tells its own earlier attempt from an instance a stranger gave the same label, because
/// Vultr does not keep labels unique. The second records that the host suspended the instance, because Vultr has no
/// suspension the host can set.
/// </summary>
public static class VultrTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the instance was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

    /// <summary>
    /// The tag that marks a suspended instance.
    /// </summary>
    public const string Suspended = "hostpanel-suspended";

    /// <summary>
    /// Builds the tag that records the service an instance belongs to.
    /// </summary>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns>The tag.</returns>
    public static string ForService(int serviceId)
    {
        return ServicePrefix + serviceId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Tells whether the tags mark the instance as suspended.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <returns><see langword="true"/> when the instance is suspended.</returns>
    public static bool IsSuspended(IReadOnlyList<string> tags)
    {
        return tags.Contains(Suspended, StringComparer.Ordinal);
    }

    /// <summary>
    /// Tells whether the tags record the service as the one the instance was created for.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the instance belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }

    /// <summary>
    /// Builds the full tag set after a suspension or its lifting. Vultr replaces all tags of an instance at once, so
    /// every other tag the instance carried when it was read is kept. A tag that someone else adds between that read
    /// and the write that follows is not in <paramref name="tags"/> and is lost; the plugin has no way to close
    /// that window.
    /// </summary>
    /// <param name="tags">The tags the instance carried when it was read.</param>
    /// <param name="suspended">
    /// <see langword="true"/> to mark the instance as suspended, <see langword="false"/> to remove the mark.
    /// </param>
    /// <returns>The tags to write.</returns>
    public static IReadOnlyList<string> WithSuspended(IReadOnlyList<string> tags, bool suspended)
    {
        var next = tags.Where(tag => tag != Suspended).ToList();
        if (suspended)
        {
            next.Add(Suspended);
        }

        return next;
    }
}
