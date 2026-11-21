namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The per product choices the plugin reads for a create, after they have been checked.
/// </summary>
/// <param name="Backups">
/// Whether Vultr's paid automatic backups are switched on for the new instance (about a fifth of the plan price).
/// </param>
/// <param name="Ipv6">Whether the new instance gets an IPv6 address.</param>
public sealed record VultrCreateOptions(bool Backups, bool Ipv6)
{
    /// <summary>
    /// Gets the choices of a product that sets none: no paid backups, and an IPv6 address.
    /// </summary>
    public static VultrCreateOptions Default { get; } = new(false, true);
}
