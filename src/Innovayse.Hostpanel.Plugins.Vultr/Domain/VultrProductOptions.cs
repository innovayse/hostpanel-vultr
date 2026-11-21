namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Reads the product options of a create. The operator enters them on the product, and the host passes them to the
/// plugin as text. A key is matched by its exact name and a value by its exact word, so nothing else is accepted: a
/// value that is not one of the words is a refusal, never a guess. A key the plugin does not know is ignored, as the
/// SDK requires, and a key that is absent keeps its default.
/// </summary>
public static class VultrProductOptions
{
    /// <summary>
    /// The key that switches the paid automatic backups on or off.
    /// </summary>
    public const string BackupsKey = "backups";

    /// <summary>
    /// The key that decides whether the instance gets an IPv6 address.
    /// </summary>
    public const string EnableIpv6Key = "enableIpv6";

    /// <summary>
    /// The word that switches the paid automatic backups on; it is also the word Vultr reads.
    /// </summary>
    public const string BackupsEnabled = "enabled";

    /// <summary>
    /// The word that keeps the paid automatic backups off; it is also the word Vultr reads.
    /// </summary>
    public const string BackupsDisabled = "disabled";

    /// <summary>
    /// The word that gives the instance an IPv6 address.
    /// </summary>
    private const string Ipv6On = "true";

    /// <summary>
    /// The word that leaves the instance without an IPv6 address.
    /// </summary>
    private const string Ipv6Off = "false";

    /// <summary>
    /// Reads the options of a create.
    /// </summary>
    /// <param name="options">The product options the host sent, or <see langword="null"/> for none.</param>
    /// <returns>
    /// The choices, with the defaults for what is absent, or <see langword="null"/> when a value is not one of its
    /// words.
    /// </returns>
    public static VultrCreateOptions? Read(IReadOnlyDictionary<string, string>? options)
    {
        var defaults = VultrCreateOptions.Default;
        var backups = defaults.Backups;
        var ipv6 = defaults.Ipv6;
        if (options is not null)
        {
            if (options.TryGetValue(BackupsKey, out var backupsWord) && !TryReadBackups(backupsWord, out backups))
            {
                return null;
            }

            if (options.TryGetValue(EnableIpv6Key, out var ipv6Word) && !TryReadIpv6(ipv6Word, out ipv6))
            {
                return null;
            }
        }

        return new VultrCreateOptions(backups, ipv6);
    }

    /// <summary>
    /// Reads the word of the backups option.
    /// </summary>
    /// <param name="word">The value the operator entered.</param>
    /// <param name="enabled">Whether the backups are switched on, when the word is one the plugin knows.</param>
    /// <returns><see langword="true"/> when the word is <c>enabled</c> or <c>disabled</c>.</returns>
    private static bool TryReadBackups(string word, out bool enabled)
    {
        enabled = word == BackupsEnabled;
        return word is BackupsEnabled or BackupsDisabled;
    }

    /// <summary>
    /// Reads the word of the IPv6 option.
    /// </summary>
    /// <param name="word">The value the operator entered.</param>
    /// <param name="enabled">Whether the instance gets an address, when the word is one the plugin knows.</param>
    /// <returns><see langword="true"/> when the word is <c>true</c> or <c>false</c>.</returns>
    private static bool TryReadIpv6(string word, out bool enabled)
    {
        enabled = word == Ipv6On;
        return word is Ipv6On or Ipv6Off;
    }
}
