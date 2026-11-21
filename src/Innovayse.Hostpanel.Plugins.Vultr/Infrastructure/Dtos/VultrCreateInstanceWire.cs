using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a create call.
/// </summary>
/// <param name="Region">The id of the region.</param>
/// <param name="Plan">The id of the plan.</param>
/// <param name="Label">The label.</param>
/// <param name="Hostname">The host name.</param>
/// <param name="OsId">The id of the operating system.</param>
/// <param name="Tags">The tags the instance is created with.</param>
/// <param name="Backups">The word that switches the paid automatic backups on or off.</param>
/// <param name="EnableIpv6">Whether the instance gets an IPv6 address.</param>
/// <param name="UserData">
/// The base64 cloud-init text, or <see langword="null"/> for none; left out when <see langword="null"/>.
/// </param>
internal sealed record VultrCreateInstanceWire(
    [property: JsonPropertyName("region")] string Region,
    [property: JsonPropertyName("plan")] string Plan,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("hostname")] string Hostname,
    [property: JsonPropertyName("os_id")] int OsId,
    [property: JsonPropertyName("tags")] IReadOnlyList<string> Tags,
    [property: JsonPropertyName("backups")] string Backups,
    [property: JsonPropertyName("enable_ipv6")] bool EnableIpv6,
    [property: JsonPropertyName("user_data"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? UserData);
