using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// A snapshot of Vultr as far as the plugin needs to know it. The platform lists every snapshot of the account and the
/// snapshot does not name its instance, so the plugin finds out which instance a snapshot belongs to from its
/// description (see <see cref="VultrSnapshotDescriptions"/>).
/// </summary>
/// <param name="Id">The platform's id of the snapshot.</param>
/// <param name="Description">The description the snapshot was taken with.</param>
/// <param name="CreatedAt">When the platform made the snapshot, or <see langword="null"/> when it does not say.</param>
/// <param name="SizeBytes">The size of the snapshot in bytes, or <see langword="null"/> when it does not say.</param>
/// <param name="Status">The status the platform reports.</param>
public sealed record VultrSnapshot(
    string Id,
    string Description,
    DateTimeOffset? CreatedAt,
    long? SizeBytes,
    VultrSnapshotStatus Status);
