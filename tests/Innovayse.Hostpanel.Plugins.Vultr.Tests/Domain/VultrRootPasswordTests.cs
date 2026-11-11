using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The root password a platform generated is a secret in every printed form.
/// </summary>
public sealed class VultrRootPasswordTests
{
    /// <summary>
    /// A password prints masked, so a log line or a failed assertion cannot leak it.
    /// </summary>
    [Fact]
    public void ToString_WithAPassword_PrintsMasked()
    {
        var text = new VultrRootPassword("Sample-pass-9154").ToString();

        Assert.DoesNotContain("Sample-pass-9154", text, StringComparison.Ordinal);
        Assert.Contains("***", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A missing password prints as null, which is how a reader tells it from a hidden one.
    /// </summary>
    [Fact]
    public void ToString_WithoutAPassword_PrintsNull()
    {
        Assert.Contains("null", new VultrRootPassword(null).ToString(), StringComparison.Ordinal);
    }
}
