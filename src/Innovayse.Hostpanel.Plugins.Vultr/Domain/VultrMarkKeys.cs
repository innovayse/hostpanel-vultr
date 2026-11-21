using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// Names the keys of the plugin store that hold the marks of an instance. A key is 1 to 200 characters of letters,
/// digits, <c>.</c>, <c>-</c>, <c>_</c> and <c>:</c>, which these keys keep to.
/// </summary>
public static class VultrMarkKeys
{
    /// <summary>
    /// The start of every key; the store is the plugin's own, so no plugin id is needed.
    /// </summary>
    public const string Prefix = "instance:";

    /// <summary>
    /// The value stored under a key whose mark is set. The mark is the key's presence, so the text only has to be
    /// non empty.
    /// </summary>
    public const string SetValue = "1";

    /// <summary>
    /// The word of the suspended mark in a key.
    /// </summary>
    private const string SuspendedWord = "suspended";

    /// <summary>
    /// The word of the reinstalling mark in a key.
    /// </summary>
    private const string ReinstallingWord = "reinstalling";

    /// <summary>
    /// The word of the restoring mark in a key.
    /// </summary>
    private const string RestoringWord = "restoring";

    /// <summary>
    /// The word of the changing plan mark in a key.
    /// </summary>
    private const string ChangingPlanWord = "changing-plan";

    /// <summary>
    /// Builds the key that holds one mark of one instance. The id of an instance is a UUID, so it alone tells instances
    /// apart, whichever account they belong to.
    /// </summary>
    /// <param name="id">The platform's id of the instance.</param>
    /// <param name="mark">The mark.</param>
    /// <returns>The key.</returns>
    /// <exception cref="InvalidOperationException">The mark is a value this code does not handle.</exception>
    public static string For(Guid id, VultrMark mark)
    {
        var word = mark switch
        {
            VultrMark.Suspended => SuspendedWord,
            VultrMark.Reinstalling => ReinstallingWord,
            VultrMark.Restoring => RestoringWord,
            VultrMark.ChangingPlan => ChangingPlanWord,
            _ => throw new InvalidOperationException("The mark is a value this code does not handle."),
        };
        return Prefix + VultrReferences.Format(id) + ":" + word;
    }
}
