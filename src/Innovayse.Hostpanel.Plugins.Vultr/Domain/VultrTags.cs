using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The one tag the plugin keeps on a Vultr instance: it records which Hostpanel service created the instance, which is
/// how a retried create tells its own earlier attempt from an instance a stranger gave the same label, because Vultr
/// does not keep labels unique. The plugin writes it only when it creates an instance and never rewrites the tags
/// afterwards, because Vultr replaces all tags at once and a tag someone else wrote could be lost. What else the plugin
/// remembers about an instance lives in the plugin store (see <see cref="VultrMarkKeys"/>).
/// </summary>
public static class VultrTags
{
    /// <summary>
    /// The start of the tag that holds the id of the service the instance was created for.
    /// </summary>
    public const string ServicePrefix = "hostpanel-service-";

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
    /// Tells whether the tags record the service as the one the instance was created for.
    /// </summary>
    /// <param name="tags">The tags of an instance.</param>
    /// <param name="serviceId">The host's id of the service.</param>
    /// <returns><see langword="true"/> when the instance belongs to the service.</returns>
    public static bool IsOwnedBy(IReadOnlyList<string> tags, int serviceId)
    {
        return tags.Contains(ForService(serviceId), StringComparer.Ordinal);
    }
}
