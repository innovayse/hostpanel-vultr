namespace Innovayse.Hostpanel.Plugins.Vultr.Domain;

/// <summary>
/// The limits of the paged lists of Vultr, which are walked with an opaque cursor the platform hands out.
/// </summary>
public static class VultrPaging
{
    /// <summary>
    /// The items asked for on one page; Vultr allows 500 at most.
    /// </summary>
    public const int PageSize = 100;

    /// <summary>
    /// The most pages a list is followed for; a list that goes on longer is not trusted and is thrown.
    /// </summary>
    public const int MaxPages = 200;

    /// <summary>
    /// The most characters of a cursor the plugin accepts from the host.
    /// </summary>
    public const int MaxCursorLength = 256;

    /// <summary>
    /// The characters besides letters and digits a cursor may hold: the ones of a base64 text, URL safe or not.
    /// </summary>
    private const string CursorSymbols = "+/=_-";

    /// <summary>
    /// Tells whether a text can be a cursor the platform handed out. The text is not interpreted; it is only kept to
    /// the shape of such a cursor before it goes into an address.
    /// </summary>
    /// <param name="cursor">The cursor the host sent.</param>
    /// <returns>
    /// <see langword="true"/> when the text is not empty, not too long and made of base64 characters.
    /// </returns>
    public static bool IsValidCursor(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor) || cursor.Length > MaxCursorLength)
        {
            return false;
        }

        return cursor.All(character => char.IsAsciiLetterOrDigit(character) || CursorSymbols.Contains(character));
    }
}
