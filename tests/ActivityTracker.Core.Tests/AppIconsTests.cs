using System.Globalization;
using System.Text.RegularExpressions;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>The launcher icons (#165): the list, and the Android resources and aliases that must match it.</summary>
public class AppIconsTests
{
    private static readonly DirectoryInfo Root = FindRoot();

    private static string Android(params string[] parts) =>
        Path.Combine([Root.FullName, "src", "ActivityTracker.Mobile", "Platforms", "Android", .. parts]);

    private static DirectoryInfo FindRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "ActivityTracker.sln")))
        {
            root = root.Parent;
        }

        return root ?? throw new InvalidOperationException("Repository root not found.");
    }

    [Fact]
    public void Ids_are_unique_android_names_and_indigo_comes_first()
    {
        Assert.Equal(AppIcons.All.Count, AppIcons.All.Select(i => i.Id).Distinct().Count());
        Assert.All(AppIcons.All, i => Assert.Matches("^[a-z]+$", i.Id));
        Assert.Equal(AppIcons.DefaultId, AppIcons.All[0].Id);
        Assert.Equal([AppIcons.Classic, AppIcons.Pride], AppIcons.All.Select(i => i.Family).Distinct());
    }

    [Fact]
    public void Every_icon_has_its_background_its_adaptive_icon_and_its_alias()
    {
        var manifest = File.ReadAllText(Android("AndroidManifest.xml"));
        var aliases = Regex.Matches(manifest, @"AppIcon_(\w+)"".*?android:enabled=""(\w+)""", RegexOptions.Singleline)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        Assert.Equal(AppIcons.All.Select(i => i.Id).Order(), aliases.Keys.Order());
        Assert.Equal([AppIcons.DefaultId], aliases.Where(a => a.Value == "true").Select(a => a.Key)); // one icon at install

        foreach (var icon in AppIcons.All)
        {
            var background = File.ReadAllText(Android("Resources", "drawable", $"appicon_bg_{icon.Id}.xml"));
            Assert.Equal(icon.Stripes, Regex.Matches(background, "android:fillColor=\"(#[0-9A-F]{6})\"").Select(m => m.Groups[1].Value));
            // every stripe shows: they change only in the middle 72dp the launcher keeps (#173)
            var tops = Regex.Matches(background, @"pathData=""M0,([\d.]+)").Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            Assert.All(tops.Skip(1), top => Assert.InRange(top, 18, 90));
            var adaptive = File.ReadAllText(Android("Resources", "mipmap-anydpi-v26", $"appicon_{icon.Id}.xml"));
            Assert.Contains($"@drawable/appicon_bg_{icon.Id}", adaptive);
            Assert.Contains("@mipmap/appicon_pixel", adaptive); // Titi's pixel-art check (#171)
        }
    }

    /// <summary>Every color preset has its splash (#178), named as AndroidSplashLook looks it up, in its background.</summary>
    [Fact]
    public void Every_color_preset_has_its_splash()
    {
        var styles = File.ReadAllText(Android("Resources", "values", "splash_looks.xml"));
        var splashes = Regex.Matches(styles, @"name=""splash_look_(\w+)"" parent=""Maui.SplashTheme"">\s*<item name=""android:windowSplashScreenBackground"">(#[0-9A-F]{6})<")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        Assert.Equal(ColorPresets.All.ToDictionary(p => p.Id.Replace('-', '_'), p => p.Background), splashes);
    }

    /// <summary>Every splash shows the logo alone (#190), on its own color: no launcher icon disk around it.</summary>
    [Fact]
    public void Every_splash_shows_the_logo_alone_on_its_color()
    {
        var styles = File.ReadAllText(Android("Resources", "values", "splash_looks.xml"));
        var splashes = Regex.Matches(styles, @"<style name=""(splash_look_\w+)"".*?</style>", RegexOptions.Singleline).ToList();

        Assert.Equal(ColorPresets.All.Count + 1, splashes.Count);
        Assert.Contains(splashes, m => m.Groups[1].Value == "splash_look_default");
        Assert.All(splashes, m =>
        {
            var background = Regex.Match(m.Value, @"windowSplashScreenBackground"">([^<]+)<").Groups[1].Value;
            Assert.Contains($@"windowSplashScreenIconBackgroundColor"">{background}<", m.Value);
            Assert.Contains(@"windowSplashScreenAnimatedIcon"">@drawable/splash_logo<", m.Value);
        });
        Assert.Contains("@drawable/splash_logo_art", File.ReadAllText(Android("Resources", "drawable", "splash_logo.xml")));
    }

    [Fact]
    public void The_preview_draws_hard_edged_stripes()
    {
        Assert.Equal("#4F46E5", AppIcons.Background(AppIcons.Find("indigo")!));
        Assert.Equal("linear-gradient(to bottom, #FF218C 0% 33.33%, #FFD800 33.33% 66.67%, #21B1FF 66.67% 100%)",
            AppIcons.Background(AppIcons.Find("pan")!));
    }

    [Theory]
    [InlineData("mdpi", 108)]
    [InlineData("hdpi", 162)]
    [InlineData("xhdpi", 216)]
    [InlineData("xxhdpi", 324)]
    [InlineData("xxxhdpi", 432)]
    public void The_pixel_logo_fills_each_density(string density, int size)
    {
        var header = File.ReadAllBytes(Android("Resources", $"mipmap-{density}", "appicon_pixel.png")).AsSpan(16, 8);
        Assert.Equal((size, size), (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(header[4..])));
    }
}
