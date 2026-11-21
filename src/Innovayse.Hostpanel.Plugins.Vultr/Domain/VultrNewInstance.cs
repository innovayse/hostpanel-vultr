namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// What the plugin asks Vultr to create. It holds no secret: Vultr generates the root password.
/// </summary>
/// <param name="Label">The instance name the host chose; sent as the label and as the host name.</param>
/// <param name="Region">The id of the region to create the instance in.</param>
/// <param name="PlanId">The id of the plan to size the instance by.</param>
/// <param name="OsId">The id of the operating system to install.</param>
/// <param name="ServiceId">
/// The host's id of the service, recorded in a tag so a retry can recognise the instance.
/// </param>
/// <param name="SshPublicKey">
/// An OpenSSH public key to authorize for the root user, or <see langword="null"/> for none.
/// </param>
/// <param name="Options">The per product choices: the paid backups and the IPv6 address.</param>
public sealed record VultrNewInstance(
    string Label,
    string Region,
    string PlanId,
    int OsId,
    int ServiceId,
    string? SshPublicKey,
    VultrCreateOptions Options);
