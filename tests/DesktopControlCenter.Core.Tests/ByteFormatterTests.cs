using DesktopControlCenter.Core.Common;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>Verifies the shared number formatting used by every dashboard tile.</summary>
public sealed class ByteFormatterTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(-5, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1.0 MB")]
    [InlineData(16_106_127_360d, "15.0 GB")]
    public void FormatBytes_ProducesStableOutput(double bytes, string expected)
    {
        Assert.Equal(expected, ByteFormatter.FormatBytes(bytes));
    }

    [Fact]
    public void FormatRate_AppendsPerSecondSuffix()
    {
        Assert.Equal("2.0 MB/s", ByteFormatter.FormatRate(2 * 1024 * 1024));
    }

    [Theory]
    [InlineData(0.0, "0%")]
    [InlineData(0.5, "50%")]
    [InlineData(1.0, "100%")]
    [InlineData(1.7, "100%")]
    [InlineData(double.NaN, "0%")]
    public void FormatPercent_ClampsIntoRange(double ratio, string expected)
    {
        Assert.Equal(expected, ByteFormatter.FormatPercent(ratio));
    }

    [Fact]
    public void Ratio_ZeroTotal_ReturnsZero()
    {
        Assert.Equal(0, ByteFormatter.Ratio(10, 0));
    }

    [Fact]
    public void Ratio_Normalises()
    {
        Assert.Equal(0.25, ByteFormatter.Ratio(256, 1024));
    }
}
