using ActivityTracker.Core.Services;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace ActivityTracker.Web.Tests;

/// <summary>The Looks page (#148): color presets, picked with one tap.</summary>
public class LooksPageTests : WebTestBase
{
    [Fact]
    public void Today_has_a_shop_icon_to_the_looks()
    {
        var cut = RenderToday();

        Assert.Equal("looks", cut.Find("[data-testid=looks-link]").GetAttribute("href"));
    }

    [Fact]
    public void My_colors_come_first_then_every_preset_in_one_block()
    {
        var cut = Render<LooksPage>();

        var looks = cut.FindAll("[data-testid^=look-]");
        Assert.Equal(ColorPresets.All.Count + 1, looks.Count);
        Assert.Equal("look-mine", looks[0].GetAttribute("data-testid"));
        Assert.Equal("true", looks[0].GetAttribute("aria-pressed"));
        Assert.Equal(ColorPresets.All.Select(p => $"look-{p.Id}"), looks.Skip(1).Select(l => l.GetAttribute("data-testid"))); // no families (#199)
        Assert.Equal("Night", cut.Find("[data-testid=look-starry-night] .look-name").TextContent);
    }

    [Fact]
    public void A_tap_uses_a_preset_and_paints_the_activities()
    {
        var run = Add(Tracker.PaintNewActivity(Check("Run")));
        var cut = Render<LooksPage>();

        cut.Find("[data-testid=look-neon-green]").Click();

        Assert.Equal("neon-green", Tracker.Look?.Id);
        Assert.Equal("true", cut.Find("[data-testid=look-neon-green]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=look-mine]").GetAttribute("aria-pressed"));
        Assert.Equal(Tracker.Look!.Palette[run.ColorSlot!.Value], Tracker.GetActivity(run.Id)!.Color);

        cut.Find("[data-testid=look-mine]").Click();
        Assert.Null(Tracker.Look);
    }

    [Fact]
    public void The_app_takes_the_preset_colors_and_drops_them_for_my_colors()
    {
        Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));

        Sync(Tracker.ApplyLookAsync("mono-gold"));

        var call = JSInterop.Invocations.Last(i => i.Identifier == "tracker.applyLook");
        var vars = Assert.IsAssignableFrom<IReadOnlyDictionary<string, string>>(call.Arguments[0]);
        Assert.Equal("#D4AF37", vars["--accent"]);

        Sync(Tracker.ApplyLookAsync(null));

        Assert.Null(JSInterop.Invocations.Last(i => i.Identifier == "tracker.applyLook").Arguments[0]);
        Assert.Equal([null, "mono-gold", null], Splash.Used); // the next splash follows, from the start (#178)
    }

    [Fact]
    public void Themes_come_after_the_colors_and_a_tap_uses_one_with_its_colors()
    {
        var cut = Render<LooksPage>();

        Assert.Equal(["Colors", "Themes"], cut.FindAll(".looks-family").Select(h => h.TextContent));
        cut.Find("[data-testid=theme-test-night]").Click();

        Assert.Equal(("test-night", "starry-night"), (Tracker.ThemeId, Tracker.Look?.Id));
        Assert.Equal("true", cut.Find("[data-testid=theme-test-night]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=look-starry-night]").GetAttribute("aria-pressed")); // the theme, not the preset

        cut.Find("[data-testid=look-starry-night]").Click();
        Assert.Null(Tracker.ThemeId);
    }

    [Fact]
    public void The_app_draws_the_theme_layers_and_boxes()
    {
        var cut = Render<MainLayout>(p => p.Add(l => l.Body, (RenderFragment)(b => b.AddContent(0, "page"))));
        Assert.Empty(cut.FindAll("[data-testid=theme-layers]"));
        Assert.Empty(cut.FindAll(".app.themed"));

        Sync(Tracker.ApplyThemeAsync(TestTheme));

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".theme-layers .theme-layer").Count));
        Assert.Single(cut.FindAll(".app.themed")); // a halo around what sits on the theme (#191)
        var star = cut.Find("[data-testid=theme-shooting-star]"); // over the layers, in the same frame (#203)
        var sprites = star.QuerySelectorAll("span").Select(s => s.GetAttribute("style")).ToList();
        Assert.Equal(2, sprites.Count); // the star and its twin, mirrored over its diagonal
        Assert.EndsWith("shoot.png')", sprites[0]);
        Assert.EndsWith("shoot-b.png')", sprites[1]);
        Assert.Contains("themes/test-night/moon.png", cut.FindAll(".theme-layer")[1].GetAttribute("style"));
        Assert.Contains(".app .card{", cut.Find("[data-testid=theme-boxes]").TextContent);

        Sync(Tracker.ApplyLookAsync(null));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=theme-layers]")));
        Assert.Empty(cut.FindAll("[data-testid=theme-shooting-star]"));
        Assert.Empty(cut.FindAll(".app.themed"));
    }
}
