using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The answer that holds one instance.
/// </summary>
/// <param name="Instance">The instance, or <see langword="null"/> when the answer holds none.</param>
internal sealed record VultrInstanceEnvelopeWire([property: JsonPropertyName("instance")] VultrInstanceWire? Instance);
