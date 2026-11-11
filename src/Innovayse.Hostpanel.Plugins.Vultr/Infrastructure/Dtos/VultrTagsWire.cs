using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a call that replaces the tags of an instance.
/// </summary>
/// <param name="Tags">Every tag the instance is to carry afterwards.</param>
internal sealed record VultrTagsWire([property: JsonPropertyName("tags")] IReadOnlyList<string> Tags);
