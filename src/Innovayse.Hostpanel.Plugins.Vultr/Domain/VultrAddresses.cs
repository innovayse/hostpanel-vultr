using System.Net;
using System.Net.Sockets;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the addresses of an instance. Vultr reports <c>0.0.0.0</c> for the IPv4 address of an instance that has
/// none yet and an empty text for a missing IPv6 address, so an address counts only when it is a real one of the
/// right family.
/// </summary>
public static class VultrAddresses
{
    /// <summary>
    /// The number of dots in the dotted text of an IPv4 address.
    /// </summary>
    private const int Ipv4DotCount = 3;

    /// <summary>
    /// The character that separates the numbers of an IPv4 address.
    /// </summary>
    private const char Ipv4Separator = '.';

    /// <summary>
    /// The character the text of an IPv6 address always holds.
    /// </summary>
    private const char Ipv6Separator = ':';

    /// <summary>
    /// Reads the primary IPv4 address of an instance.
    /// </summary>
    /// <param name="text">The <c>main_ip</c> member, or <see langword="null"/>.</param>
    /// <returns>
    /// The address, or <see langword="null"/> when the text is missing, not dotted IPv4 or the unassigned address.
    /// </returns>
    public static string? Ipv4From(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Count(character => character == Ipv4Separator) != Ipv4DotCount)
        {
            return null;
        }

        return IPAddress.TryParse(text, out var address)
            && address.AddressFamily == AddressFamily.InterNetwork
            && !address.Equals(IPAddress.Any)
                ? address.ToString()
                : null;
    }

    /// <summary>
    /// Reads the primary IPv6 address of an instance.
    /// </summary>
    /// <param name="text">The <c>v6_main_ip</c> member, or <see langword="null"/>.</param>
    /// <returns>
    /// The address, or <see langword="null"/> when the text is missing, not IPv6 or the unspecified address.
    /// </returns>
    public static string? Ipv6From(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || !text.Contains(Ipv6Separator, StringComparison.Ordinal))
        {
            return null;
        }

        return IPAddress.TryParse(text, out var address)
            && address.AddressFamily == AddressFamily.InterNetworkV6
            && !address.Equals(IPAddress.IPv6Any)
                ? address.ToString()
                : null;
    }
}
