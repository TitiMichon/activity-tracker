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
    public void My_colors_come_first_then_the_presets_by_family()
    {
        var cut = Render<LooksPage>();

        var looks = cut.FindAll(".look");
        Assert.Equal(ColorPresets.All.Count + 1, looks.Count);
        Assert.Equal("look-mine", looks[0].GetAttribute("data-testid"));
        Assert.Equal("true", looks[0].GetAttribute("aria-pressed"));
        Assert.Equal(["Pastel", "Neon", "Monochrome", "More"], cut.FindAll(".looks-family").Select(h => h.TextContent));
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
    }
}
