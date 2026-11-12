using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads and writes the id of an operating system image. Vultr identifies a system by a whole number, and the host
/// keeps it as the decimal text of that number.
/// </summary>
public static class VultrSystemIds
{
    /// <summary>
    /// Reads the id of an image.
    /// </summary>
    /// <param name="imageId">The image id the host sent, or <see langword="null"/>.</param>
    /// <param name="id">The number when the text is an id the plugin issued.</param>
    /// <returns><see langword="true"/> when the text is a positive whole number of digits only.</returns>
    public static bool TryParse(string? imageId, out int id)
    {
        return int.TryParse(imageId, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
    }

    /// <summary>
    /// Writes the id of an image.
    /// </summary>
    /// <param name="id">The platform's id of the system.</param>
    /// <returns>The id as the host keeps it.</returns>
    public static string Format(int id)
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }
}
