using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>The color wheel's math (#110): hue and saturation on the disc, lightness on the bar.</summary>
public class ColorMathTests
{
    [Theory]
    [InlineData(0, 1, 0.5, "#ff0000")]
    [InlineData(120, 1, 0.5, "#00ff00")]
    [InlineData(240, 1, 0.5, "#0000ff")]
    [InlineData(60, 1, 0.5, "#ffff00")]
    [InlineData(360, 1, 0.5, "#ff0000")]
    [InlineData(0, 0, 0.5, "#808080")]
    [InlineData(200, 1, 0, "#000000")]
    [InlineData(200, 1, 1, "#ffffff")]
    [InlineData(0, 1, 0.25, "#800000")]
    public void Hsl_to_hex(double hue, double saturation, double lightness, string hex)
    {
        Assert.Equal(hex, ColorMath.ToHex(new Hsl(hue, saturation, lightness)));
    }

    [Theory]
    [InlineData("#4f46e5")]
    [InlineData("#3B82F6")]
    [InlineData("#facc15")]
    [InlineData("#a8b4c0")]
    [InlineData("#000000")]
    [InlineData("#ffffff")]
    public void Hex_round_trips(string hex)
    {
        Assert.Equal(hex.ToLowerInvariant(), ColorMath.ToHex(ColorMath.FromHex(hex)));
    }

    [Fact]
    public void Short_and_invalid_hex()
    {
        Assert.Equal(new Hsl(0, 1, 0.5), ColorMath.FromHex("#f00"));
        Assert.Equal(new Hsl(0, 0, 0.5), ColorMath.FromHex("red"));
        Assert.Equal(new Hsl(0, 0, 0.5), ColorMath.FromHex(null));
    }
}
