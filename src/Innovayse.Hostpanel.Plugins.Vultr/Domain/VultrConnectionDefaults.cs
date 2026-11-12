namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Where the Vultr API answers. There is one address, and the plugin sends the API key nowhere else.
/// </summary>
public static class VultrConnectionDefaults
{
    /// <summary>
    /// The host name of the Vultr API, the only host the plugin talks to.
    /// </summary>
    public const string Host = "api.vultr.com";

    /// <summary>
    /// The port the API answers on, the standard HTTPS port.
    /// </summary>
    public const int Port = 443;
}
