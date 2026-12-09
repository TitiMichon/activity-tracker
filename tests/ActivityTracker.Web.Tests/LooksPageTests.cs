using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Layout;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace ActivityTracker.Web.Tests;

/// <summary>The Looks page (#148): color presets, picked with one tap.</summary>
public class LooksPageTests : WebTestBase
{
    /// <summary>The shop's test command (#236): 1000 gold.</summary>
    private void GiveCredit()
    {
        var task = Sync(Tracker.AddTaskAsync("give me credit"));
        Sync(Tracker.SetTaskDoneAsync(task.Id, true));
    }

    /// <summary>A tap on a look not owned yet, then Buy (#236).</summary>
    private static void Buy(IRenderedComponent<LooksPage> cut, string testId)
    {
        var tab = testId.StartsWith("theme-", StringComparison.Ordinal) ? "themes" : "colors"; // for sale in its tab (#264)
        cut.Find($"[data-testid=shop-tab-{tab}]").Click();
        cut.Find($"[data-testid={testId}]").Click();
        cut.Find("[data-testid=shop-buy]").Click();
    }

    [Fact]
    public void Today_has_a_shop_icon_to_the_looks()
    {
        var cut = RenderToday();

        Assert.Equal("looks", cut.Find("[data-testid=looks-link]").GetAttribute("href"));
    }

    [Fact]
    public void Owned_comes_first_with_my_colors_then_the_tabs_for_sale()
    {
        var cut = Render<LooksPage>();

        Assert.Equal(["Owned", "Colors", "Themes", "Props"], cut.FindAll("[role=tab]").Select(t => t.TextContent));
        Assert.Equal("true", cut.Find("[data-testid=shop-tab-owned]").GetAttribute("aria-selected"));
        var owned = cut.FindAll("[data-testid^=look-]");
        Assert.Equal("look-mine", Assert.Single(owned).GetAttribute("data-testid"));
        Assert.Equal("true", owned[0].GetAttribute("aria-pressed"));

        cut.Find("[data-testid=shop-tab-colors]").Click();
        Assert.Equal(ColorPresets.All.Select(p => p.Family).Distinct(), cut.FindAll(".looks-family").Select(h => h.TextContent)); // by family
        Assert.Equal(ColorPresets.All.Select(p => $"look-{p.Id}"), cut.FindAll("[data-testid^=look-]").Select(l => l.GetAttribute("data-testid")));
        Assert.Equal($"Night{ShopItems.PresetPrice}", cut.Find("[data-testid=look-starry-night] .look-name").TextContent); // and its price (#236)
    }

    [Fact]
    public void A_tap_uses_a_preset_and_paints_the_activities()
    {
        var run = Add(Tracker.PaintNewActivity(Check("Run")));
        GiveCredit();
        var cut = Render<LooksPage>();

        Buy(cut, "look-neon-green");

        Assert.Equal("neon-green", Tracker.Look?.Id);
        Assert.Equal("true", cut.Find("[data-testid=look-neon-green]").GetAttribute("aria-pressed"));
        Assert.Equal("false", cut.Find("[data-testid=look-mine]").GetAttribute("aria-pressed"));
        Assert.Equal(Tracker.Look!.Palette[run.ColorSlot!.Value], Tracker.GetActivity(run.Id)!.Color);

        cut.Find("[data-testid=look-mine]").Click();
        Assert.Null(Tracker.Look);
    }

    [Fact]
    public async Task My_colors_open_to_pick_your_own()
    {
        GiveCredit();
        var cut = Render<LooksPage>();
        Assert.Empty(cut.FindAll("[data-testid=my-colors]"));

        cut.Find("[data-testid=look-mine]").Click();
        var accent = cut.FindComponents<ColorWheel>().Single(w => w.Instance.TestId == "my-color-accent");
        await cut.InvokeAsync(() => accent.Instance.OnPicked.InvokeAsync("#0f766e"));

        Assert.Equal(ColorPresets.MineId, Tracker.Look!.Id);
        Assert.Equal("#0f766e", Tracker.Look.Accent);
        Assert.Equal("true", cut.Find("[data-testid=look-mine]").GetAttribute("aria-pressed"));

        Buy(cut, "look-neon-green"); // another preset closes the panel and keeps yours
        Assert.Empty(cut.FindAll("[data-testid=my-colors]"));
        Assert.Equal("#0f766e", Tracker.MyColors!.Accent);

        cut.Find("[data-testid=look-mine]").Click();
        cut.Find("[data-testid=my-colors-reset]").Click();
        Assert.Null(Tracker.Look);
        Assert.Empty(cut.FindAll("[data-testid=my-colors-reset]"));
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
    public void A_theme_bought_is_used_with_its_colors_and_a_preset_drops_it()
    {
        GiveCredit();
        var cut = Render<LooksPage>();

        Buy(cut, "theme-test-night");

        Assert.Equal(("test-night", "starry-night"), (Tracker.ThemeId, Tracker.Look?.Id));
        Assert.Equal("true", cut.Find("[data-testid=theme-test-night]").GetAttribute("aria-pressed"));

        Buy(cut, "look-starry-night");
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
