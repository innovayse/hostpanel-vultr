namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Writes and reads the description of a snapshot the plugin takes. The platform lists the snapshots of the whole
/// account and a snapshot carries no instance, so the description is <c>hostpanel-&lt;instance id&gt;-&lt;name&gt;</c>:
/// the plugin keeps no record, and a snapshot is found again, and told from one of another instance or one a person
/// took by hand, from this text alone. The name is the one the host chose for the snapshot.
/// </summary>
public static class VultrSnapshotDescriptions
{
    /// <summary>
    /// The most characters a snapshot name may have. It is the plugin's own limit, set well below any limit of the
    /// platform's, so a description is never cut by the platform.
    /// </summary>
    public const int MaxNameLength = 100;

    /// <summary>
    /// The start of every description the plugin writes.
    /// </summary>
    private const string Prefix = "hostpanel-";

    /// <summary>
    /// The character between the instance id and the name.
    /// </summary>
    private const char Separator = '-';

    /// <summary>
    /// Tells whether a name is acceptable: not blank, without white space at either end (the platform may trim a
    /// description, and a trimmed one would no longer match), at most <see cref="MaxNameLength"/> characters, and only
    /// printable ASCII, so a description reads back exactly as it was written.
    /// </summary>
    /// <param name="name">The name the host chose, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the name follows the rule.</returns>
    public static bool IsValidName(string? name)
    {
        return !string.IsNullOrWhiteSpace(name)
            && name == name.Trim()
            && name.Length <= MaxNameLength
            && name.All(character => character is >= ' ' and <= '~');
    }

    /// <summary>
    /// Writes the description of a snapshot of an instance.
    /// </summary>
    /// <param name="instance">The platform's id of the instance.</param>
    /// <param name="name">The name the host chose; it must follow <see cref="IsValidName"/>.</param>
    /// <returns>The description.</returns>
    public static string For(Guid instance, string name)
    {
        return StartFor(instance) + name;
    }

    /// <summary>
    /// Reads the name out of a description, for the snapshots of one instance.
    /// </summary>
    /// <param name="description">The description of a snapshot of the account.</param>
    /// <param name="instance">The platform's id of the instance.</param>
    /// <param name="name">The name, when the description is one the plugin wrote for the instance.</param>
    /// <returns>
    /// <see langword="true"/> when the description was written for the instance and holds a valid name.
    /// </returns>
    public static bool TryRead(string description, Guid instance, out string name)
    {
        var start = StartFor(instance);
        name = string.Empty;
        if (!description.StartsWith(start, StringComparison.Ordinal))
        {
            return false;
        }

        var rest = description[start.Length..];
        if (!IsValidName(rest))
        {
            return false;
        }

        name = rest;
        return true;
    }

    /// <summary>
    /// Writes the part of a description that names the instance.
    /// </summary>
    /// <param name="instance">The platform's id of the instance.</param>
    /// <returns>The prefix, the id and the separator.</returns>
    private static string StartFor(Guid instance)
    {
        return Prefix + VultrReferences.Format(instance) + Separator;
    }
}
