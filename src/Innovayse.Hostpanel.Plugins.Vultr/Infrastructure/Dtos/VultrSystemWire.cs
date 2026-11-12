using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// An operating system as Vultr describes it; only the members the plugin reads.
/// </summary>
/// <param name="Id">The id of the system.</param>
/// <param name="Name">The display name.</param>
/// <param name="Family">The family word.</param>
internal sealed record VultrSystemWire(
    [property: JsonPropertyName("id")] int? Id,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("family")] string? Family);
