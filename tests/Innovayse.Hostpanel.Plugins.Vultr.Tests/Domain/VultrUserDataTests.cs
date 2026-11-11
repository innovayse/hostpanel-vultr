using System.Text;
using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The user data that authorizes an SSH key for root.
/// </summary>
public sealed class VultrUserDataTests
{
    /// <summary>
    /// A sample public key; synthetic.
    /// </summary>
    private const string SampleKey = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAISAMPLEKEYONLY owner@example.test";

    /// <summary>
    /// A key of an OpenSSH type on one line is accepted.
    /// </summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData(SampleKey)]
    [InlineData("ecdsa-sha2-nistp256 AAAAE2VjZHNhSAMPLE comment")]
    [InlineData("sk-ssh-ed25519@openssh.com AAAAGnNrSAMPLE")]
    public void IsValidKey_OpenSshKeyOnOneLine_IsTrue(string key)
    {
        Assert.True(VultrUserData.IsValidKey(key));
    }

    /// <summary>
    /// Text that is not one OpenSSH key is refused.
    /// </summary>
    /// <param name="key">The key.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("password123")]
    [InlineData("ssh-ed25519 AAAA\nruncmd: [reboot]")]
    [InlineData("ssh-ed25519 AAAA\tcomment")]
    public void IsValidKey_NotOneOpenSshKey_IsFalse(string key)
    {
        Assert.False(VultrUserData.IsValidKey(key));
    }

    /// <summary>
    /// A key longer than the limit is refused.
    /// </summary>
    [Fact]
    public void IsValidKey_TooLong_IsFalse()
    {
        Assert.False(VultrUserData.IsValidKey("ssh-rsa " + new string('A', VultrUserData.MaxKeyLength)));
    }

    /// <summary>
    /// The user data is base64 text of a cloud-init configuration that names the root user and holds the key as one
    /// quoted string.
    /// </summary>
    [Fact]
    public void AuthorizeRootKey_BuildsBase64CloudInitForRoot()
    {
        var text = Encoding.UTF8.GetString(Convert.FromBase64String(VultrUserData.AuthorizeRootKey(SampleKey)));

        Assert.StartsWith(
            "#cloud-config\nusers:\n  - name: root\n    ssh_authorized_keys:\n",
            text,
            StringComparison.Ordinal);
        Assert.EndsWith("      - \"" + SampleKey + "\"\n", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// A quote in the key is escaped inside the quoted string, so it can add no line to the configuration.
    /// </summary>
    [Fact]
    public void AuthorizeRootKey_QuoteInTheKey_IsEscaped()
    {
        var text = Encoding.UTF8.GetString(Convert.FromBase64String(VultrUserData.AuthorizeRootKey("ssh-rsa A\"B")));

        Assert.Contains(JsonSerializer.Serialize("ssh-rsa A\"B"), text, StringComparison.Ordinal);
        Assert.DoesNotContain("A\"B", text, StringComparison.Ordinal);
        Assert.Equal(5, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}
