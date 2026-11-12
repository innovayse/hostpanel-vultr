using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of an error answer. Only the status is read; the message text is never deserialized, so nothing can be
/// decided from it.
/// </summary>
/// <param name="Status">
/// The HTTP status the platform repeats in its body, or <see langword="null"/> when there is none.
/// </param>
internal sealed record VultrErrorWire([property: JsonPropertyName("status")] int? Status);
