using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The traffic of one day; only the outbound direction is read.
/// </summary>
/// <param name="OutgoingBytes">The outbound traffic of the day in bytes.</param>
internal sealed record VultrBandwidthDayWire([property: JsonPropertyName("outgoing_bytes")] long? OutgoingBytes);
