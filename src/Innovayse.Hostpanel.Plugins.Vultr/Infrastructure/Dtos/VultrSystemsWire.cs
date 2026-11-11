using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// One page of the list of operating systems.
/// </summary>
/// <param name="Systems">The systems on the page, or <see langword="null"/> when the answer has none.</param>
/// <param name="Meta">The paging information.</param>
internal sealed record VultrSystemsWire(
    [property: JsonPropertyName("os")] List<VultrSystemWire>? Systems,
    [property: JsonPropertyName("meta")] VultrMetaWire? Meta);
