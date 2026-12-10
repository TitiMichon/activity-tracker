using System.Buffers.Binary;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Themes (#150): pixel-art layers and boxes on top of a color preset.</summary>
public class ThemeTests
{
    private static readonly Theme Night = new("night", "Night", "starry-night",
        [
            new(new("stars.png", 32, 32), Repeat: ThemeRepeat.Both),
            new(new("moon.png", 24, 20), ThemeAnchor.TopRight, 12, 20),
            new(new("hill.png", 64, 16), ThemeAnchor.Bottom, Repeat: ThemeRepeat.X),
        ],
        Card: new(new("card.png", 24, 24), 6));

    [Fact]
    public void Layers_are_scaled_by_whole_numbers_and_placed_from_their_anchor()
    {
        Assert.Equal(
            "background-image:url('_content/ActivityTracker.UI/themes/night/stars.png');background-size:64px 64px;"
            + "background-repeat:repeat;background-position:left 0px top 0px",
            ThemeCss.Layer(Night, Night.Layers[0]));
        Assert.EndsWith("background-size:48px 40px;background-repeat:no-repeat;background-position:right 24px top 40px",
            ThemeCss.Layer(Night, Night.Layers[1]));
        Assert.EndsWith("background-repeat:repeat-x;background-position:center bottom 0px", ThemeCss.Layer(Night, Night.Layers[2]));
        Assert.Contains("background-size:192px 48px", ThemeCss.Layer(Night with { Scale = 3 }, Night.Layers[2]));
    }

    [Fact]
    public void A_blinking_layer_starts_hidden_and_blinks_after_its_delay()
    {
        var layer = Night.Layers[0] with { Blink = 2.5 };

        Assert.EndsWith(";opacity:0;animation:theme-blink 6s 2.5s infinite", ThemeCss.Layer(Night, layer));
        Assert.DoesNotContain("animation", ThemeCss.Layer(Night, Night.Layers[0]));
    }

    [Fact]
    public void Starry_night_mixes_Titis_tiles_and_twinkles()
    {
        var theme = ThemeCatalog.Default.Find("starry-night");

        Assert.NotNull(theme);
        Assert.Equal("starry-night", theme.PresetId);
        Assert.Equal([null, 0, 3], theme.Layers.Select(l => l.Blink));
    }

    [Fact]
    public void Leopard_is_a_repeated_fur_tile_with_its_own_colors()
    {
        var theme = ThemeCatalog.Default.Find("leopard");

        Assert.NotNull(theme);
        Assert.Equal("leopard", theme.PresetId);
        Assert.Equal(ThemeRepeat.Both, Assert.Single(theme.Layers).Repeat);
    }

    [Fact]
    public void Mushroom_repeats_Titis_wood_with_mushrooms_on_the_tab_bar()
    {
        var theme = ThemeCatalog.Default.Find("mushroom")!;

        Assert.Equal("Oak", ColorPresets.Find(theme.PresetId)!.Name);
        Assert.Equal(ThemeRepeat.Both, Assert.Single(theme.Layers).Repeat);
        var sprites = theme.Sprites!;
        Assert.True(sprites.Count >= 12); // a small forest along the bottom
        Assert.Equal(sprites.Count, sprites.Select(s => s.Left).Distinct().Count());
        Assert.All(sprites, s => Assert.NotEqual(s.Image, s.Twin)); // two frames each
        Assert.Contains(sprites[0].Twin, theme.Images);
        Assert.Equal("left:3%;width:22px;height:18px;--every:1.4s;--delay:0s", ThemeCss.StandingSprite(theme, sprites[0]));
        Assert.Equal("left:9%;width:34px;height:18px;--every:1.8s;--delay:-0.4s;--flip:-1", ThemeCss.StandingSprite(theme, sprites[1]));

        // A cluster on each top corner of the cards (#218), switching images, mirrored on every other card.
        Assert.Equal(2, theme.CardSprites!.Count);
        var css = ThemeCss.Boxes(theme);
        Assert.Contains(".app .card::before{content:\"\";position:absolute;bottom:100%;left:14px;width:34px;height:18px;", css);
        Assert.Contains(".app .card::after{content:\"\";position:absolute;bottom:100%;right:18px;width:46px;", css);
        Assert.Contains("@keyframes theme-card-1{0%{background-image:url('_content/ActivityTracker.UI/themes/mushroom/trio-1.png')}50%{background-image:url('_content/ActivityTracker.UI/themes/mushroom/trio-2.png')}}", css);
        Assert.Contains(".app .card:nth-child(even)::before{transform:scaleX(-1)}", css);
        Assert.Contains(theme.CardSprites[1].Twin, theme.Images);
    }

    [Fact]
    public void Starry_night_has_shooting_stars_that_sparkle_over_their_diagonal()
    {
        var theme = ThemeCatalog.Default.Find("starry-night")!;

        var stars = theme.ShootingStars!;
        Assert.Equal(2, stars.Count);
        Assert.All(stars, s => Assert.Equal(("shooting-star.png", "shooting-star-b.png"), (s.Image.File, s.Twin.File)));
        Assert.NotEqual(stars[0].Every, stars[1].Every); // each at its own pace
        Assert.Equal("width:132px;height:132px;top:4%;animation:theme-shoot 11s linear 3s infinite", ThemeCss.ShootingStar(theme, stars[0]));
        Assert.Equal("background-image:url('_content/ActivityTracker.UI/themes/starry-night/shooting-star-b.png')", ThemeCss.Sprite(theme, stars[0].Twin));
        Assert.Contains(stars[0].Twin, theme.Images);
    }

    [Fact]
    public void Cards_are_9_slices_and_buttons_only_when_drawn()
    {
        var css = ThemeCss.Boxes(Night);

        Assert.StartsWith(".app .card{border-style:solid;border-width:12px;"
            + "border-image:url('_content/ActivityTracker.UI/themes/night/card.png') 6 fill / 12px repeat;", css);
        Assert.DoesNotContain(".btn", css);
        Assert.DoesNotContain("color-mix", css); // its own card, as drawn
    }

    [Fact]
    public void Cards_a_theme_does_not_draw_let_a_little_of_it_through()
    {
        var css = ThemeCss.Boxes(Night with { Card = null });

        Assert.Equal(".app .card:not(.modal,.day-panel,.shop-offer,.gold-recap){position:relative}.app .card{background:transparent}.app .card::before{content:\"\";position:absolute;"
            + "inset:-1px;z-index:-1;border-radius:inherit;pointer-events:none;background:color-mix(in srgb,var(--surface) 90%,transparent);"
            + "-webkit-backdrop-filter:blur(1px);backdrop-filter:blur(1px)}", css);
        Assert.StartsWith(".app .card{background-color:color-mix(in srgb,var(--surface) 90%,transparent)}",
            ThemeCss.Boxes(ThemeCatalog.Default.Find("mushroom")!)); // sprites on its cards: see-through, no blur
    }

    [Fact]
    public void Windows_stay_fixed_over_the_page_under_any_theme()
    {
        // #241: a card's position:relative beat the windows' position:fixed, so they opened at the end of the page.
        foreach (var theme in ThemeCatalog.Default.All.Append(Night with { Card = null }))
        {
            var css = ThemeCss.Boxes(theme);
            Assert.DoesNotContain(".app .card{position:relative", css);
        }
    }

    [Fact]
    public async Task A_theme_brings_its_colors_and_a_preset_leaves_the_theme()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
        var sut = new TrackerService(EmptyStore(), time);
        await sut.EnsureLoadedAsync();

        await sut.ApplyThemeAsync(Night);
        Assert.Equal(("night", "starry-night"), (sut.ThemeId, sut.Look?.Id));

        await sut.ApplyLookAsync("forest");
        Assert.Equal(((string?)null, "forest"), (sut.ThemeId, sut.Look?.Id));

        await Assert.ThrowsAsync<ArgumentException>(() => sut.ApplyThemeAsync(Night with { PresetId = "nope" }));
    }

    /// <summary>Every theme the app ships has its images, at the sizes it says (a wrong size would blur or crop them).</summary>
    [Fact]
    public void The_shipped_themes_have_their_images_at_their_sizes()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "ActivityTracker.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        foreach (var theme in ThemeCatalog.Default.All)
        {
            Assert.NotNull(ColorPresets.Find(theme.PresetId));
            foreach (var image in theme.Images)
            {
                var path = Path.Combine(root!.FullName, "src", "ActivityTracker.UI", "wwwroot", "themes", theme.Id, image.File);
                Assert.True(File.Exists(path), path);
                var header = File.ReadAllBytes(path).AsSpan(0, 24);
                Assert.Equal((image.Width, image.Height),
                    ((int)BinaryPrimitives.ReadUInt32BigEndian(header[16..]), (int)BinaryPrimitives.ReadUInt32BigEndian(header[20..])));
            }
        }
    }
}
