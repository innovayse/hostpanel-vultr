using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The shape a cursor from the host must have before it goes into an address.
/// </summary>
public sealed class VultrPagingTests
{
    /// <summary>
    /// A text of base64 characters within the length limit may be a cursor.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData("bmV4dF9fMTIzNDU2")]
    [InlineData("abc-DEF_123=")]
    [InlineData("a+b/c")]
    public void IsValidCursor_Base64Text_IsTrue(string cursor)
    {
        Assert.True(VultrPaging.IsValidCursor(cursor));
    }

    /// <summary>
    /// An empty text, a text with characters that could change an address and a text that is too long are not cursors.
    /// </summary>
    /// <param name="cursor">The cursor.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a&per_page=500")]
    [InlineData("a#b")]
    [InlineData("a%2Fb")]
    [InlineData("../x")]
    public void IsValidCursor_Unsafe_IsFalse(string? cursor)
    {
        Assert.False(VultrPaging.IsValidCursor(cursor));
    }

    /// <summary>
    /// The length limit holds at its edge.
    /// </summary>
    [Fact]
    public void IsValidCursor_LengthLimit_HoldsAtItsEdge()
    {
        Assert.True(VultrPaging.IsValidCursor(new string('a', VultrPaging.MaxCursorLength)));
        Assert.False(VultrPaging.IsValidCursor(new string('a', VultrPaging.MaxCursorLength + 1)));
    }
}
