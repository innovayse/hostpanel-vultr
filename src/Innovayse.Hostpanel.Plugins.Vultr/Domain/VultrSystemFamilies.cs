namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Tells which entries of the Vultr system list can be installed by id alone. Vultr lists a few entries that stand for
/// an uploaded disc image, a snapshot, a backup or an application, which need more than a system id, so they are left
/// out of the image list. A family is matched by its exact name.
/// </summary>
public static class VultrSystemFamilies
{
    /// <summary>
    /// The family of an uploaded disc image.
    /// </summary>
    public const string Iso = "iso";

    /// <summary>
    /// The family of a snapshot.
    /// </summary>
    public const string Snapshot = "snapshot";

    /// <summary>
    /// The family of a backup.
    /// </summary>
    public const string Backup = "backup";

    /// <summary>
    /// The family of a marketplace application.
    /// </summary>
    public const string Application = "application";

    /// <summary>
    /// Tells whether a system can be installed by its id alone.
    /// </summary>
    /// <param name="family">
    /// The <c>family</c> member of the system, or <see langword="null"/> when the answer had none.
    /// </param>
    /// <returns>
    /// <see langword="false"/> for the families that need more than the id, otherwise <see langword="true"/>.
    /// </returns>
    public static bool IsInstallable(string? family)
    {
        return family is not (Iso or Snapshot or Backup or Application);
    }
}
