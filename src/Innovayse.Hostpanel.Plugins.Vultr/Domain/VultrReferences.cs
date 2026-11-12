using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads and writes the provisioning reference of an instance: the platform's id, a UUID, as lower case text with
/// hyphens. Only that form is accepted, so a reference can never carry anything into a path.
/// </summary>
public static class VultrReferences
{
    /// <summary>
    /// The format of a reference: 32 hexadecimal digits in groups separated by hyphens.
    /// </summary>
    private const string GuidFormat = "D";

    /// <summary>
    /// The number of characters of a reference in that format; the parser of the platform library also accepts
    /// surrounding spaces, so the length is checked first.
    /// </summary>
    private const int GuidLength = 36;

    /// <summary>
    /// Reads a reference.
    /// </summary>
    /// <param name="reference">The reference the host stored, or <see langword="null"/> when it has none.</param>
    /// <param name="id">The id when the reference is one the plugin issued.</param>
    /// <returns>
    /// <see langword="true"/> when the reference is exactly a UUID with hyphens that is not empty.
    /// </returns>
    public static bool TryParse(string? reference, out Guid id)
    {
        id = Guid.Empty;
        return reference is { Length: GuidLength }
            && Guid.TryParseExact(reference, GuidFormat, out id)
            && id != Guid.Empty;
    }

    /// <summary>
    /// Writes the reference of an instance.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <returns>The reference.</returns>
    public static string Format(Guid id)
    {
        return id.ToString(GuidFormat, CultureInfo.InvariantCulture);
    }
}
