using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Vultr.Infrastructure.Dtos;

/// <summary>
/// The body of a call that installs another operating system on an instance.
/// </summary>
/// <param name="OsId">The id of the operating system.</param>
internal sealed record VultrSystemChangeWire([property: JsonPropertyName("os_id")] int OsId);
