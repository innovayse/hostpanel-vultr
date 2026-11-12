using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Builds the cloud-init configuration that authorizes an SSH public key for the root user. The plugin stores no key in
/// the account, so it hands the key to the first boot of the instance as user data, which Vultr takes as base64 text. A
/// key is public, but it is checked and written as a quoted JSON string, which is also a valid YAML string, so a value
/// with a line break or a quote can never add a line to the configuration.
/// </summary>
public static class VultrUserData
{
    /// <summary>
    /// The most characters a public key may have.
    /// </summary>
    public const int MaxKeyLength = 8192;

    /// <summary>
    /// The configuration up to the place the quoted key goes.
    /// </summary>
    private const string ConfigPrefix = "#cloud-config\nusers:\n  - name: root\n    ssh_authorized_keys:\n      - ";

    /// <summary>
    /// The configuration after the quoted key.
    /// </summary>
    private const string ConfigSuffix = "\n";

    /// <summary>
    /// The words an OpenSSH public key type starts with.
    /// </summary>
    private static readonly string[] KeyTypePrefixes = ["ssh-", "ecdsa-", "sk-"];

    /// <summary>
    /// Tells whether a text looks like one OpenSSH public key on one line.
    /// </summary>
    /// <param name="key">The key the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the key is one line, within the size limit and starts with an OpenSSH key type.
    /// </returns>
    public static bool IsValidKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength || key.Any(char.IsControl))
        {
            return false;
        }

        return KeyTypePrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <summary>
    /// Builds the user data for a key.
    /// </summary>
    /// <param name="key">A key that passed <see cref="IsValidKey"/>.</param>
    /// <returns>The cloud-init text as base64.</returns>
    public static string AuthorizeRootKey(string key)
    {
        var config = ConfigPrefix + JsonSerializer.Serialize(key) + ConfigSuffix;
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(config));
    }
}
