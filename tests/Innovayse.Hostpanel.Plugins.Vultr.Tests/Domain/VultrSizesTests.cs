using Innovayse.Hostpanel.Plugins.Vultr.Domain;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// The conversion of the sizes Vultr reports into bytes.
/// </summary>
public sealed class VultrSizesTests
{
    /// <summary>
    /// Memory is counted in megabytes of 1024 * 1024 bytes.
    /// </summary>
    [Fact]
    public void FromMegabytes_ScalesByAMebibyte()
    {
        Assert.Equal(1_073_741_824L, VultrSizes.FromMegabytes(1024));
        Assert.Equal(0L, VultrSizes.FromMegabytes(0));
    }

    /// <summary>
    /// Disk and traffic are counted in gigabytes of 1024 * 1024 * 1024 bytes.
    /// </summary>
    [Fact]
    public void FromGigabytes_ScalesByAGibibyte()
    {
        Assert.Equal(26_843_545_600L, VultrSizes.FromGigabytes(25));
    }

    /// <summary>
    /// A missing, negative or overflowing figure is not a size.
    /// </summary>
    [Fact]
    public void Conversions_MissingNegativeOrHugeFigure_IsNull()
    {
        Assert.Null(VultrSizes.FromMegabytes(null));
        Assert.Null(VultrSizes.FromMegabytes(-1));
        Assert.Null(VultrSizes.FromMegabytes(long.MaxValue));
        Assert.Null(VultrSizes.FromGigabytes(null));
        Assert.Null(VultrSizes.FromGigabytes(-1));
        Assert.Null(VultrSizes.FromGigabytes(long.MaxValue / VultrSizes.BytesPerGigabyte + 1));
        Assert.NotNull(VultrSizes.FromGigabytes(long.MaxValue / VultrSizes.BytesPerGigabyte));
    }
}
