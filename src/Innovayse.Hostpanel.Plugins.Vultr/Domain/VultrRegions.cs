namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The rule for a region id, the short lower case name Vultr gives a data centre. The administrator enters it in
/// the plugin settings, and it is checked before it is sent anywhere.
/// </summary>
public static class VultrRegions
{
    /// <summary>
    /// The fewest characters a region id may have.
    /// </summary>
    public const int MinLength = 2;

    /// <summary>
    /// The most characters a region id may have.
    /// </summary>
    public const int MaxLength = 16;

    /// <summary>
    /// Tells whether a region id is acceptable.
    /// </summary>
    /// <param name="region">The region id from the settings, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the id is lower case letters and digits within the length limits.</returns>
    public static bool IsValid(string? region)
    {
        if (string.IsNullOrEmpty(region) || region.Length is < MinLength or > MaxLength)
        {
            return false;
        }

        return region.All(character => character is (>= 'a' and <= 'z') or (>= '0' and <= '9'));
    }
}
