using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>The shop (#236): presets for 10 gold, themes for 70, and the test commands.</summary>
public class ShopTests : WebTestBase
{
    /// <summary>Opens a tab of the shop (#264): owned, colors, themes or props.</summary>
    private static void Tab(IRenderedComponent<LooksPage> cut, string tab) => cut.Find($"[data-testid=shop-tab-{tab}]").Click();

    private void Check(string title)
    {
        var task = Sync(Tracker.AddTaskAsync(title));
        Sync(Tracker.SetTaskDoneAsync(task.Id, true));
    }

    [Fact]
    public void Give_me_credit_gives_1000_gold_and_goes_away()
    {
        Check("  Give me CREDIT! ");

        Assert.Equal(ShopItems.CreditGift, Tracker.Progress().Gold);
        Assert.Empty(Tracker.Tasks);
        Assert.Equal(0, Tracker.Progress().TotalXp); // not a to-do done
    }

    [Theory]
    [InlineData("give me money")]
    [InlineData("Show me the money!")]
    public void Give_me_money_is_give_me_credit(string title)
    {
        Check(title);

        Assert.Equal(ShopItems.CreditGift, Tracker.Progress().Gold);
    }

    [Fact]
    public void Level_up_gives_the_xp_to_the_next_level()
    {
        Check("level up");
        Assert.Equal(2, Tracker.Progress().Level);
        Assert.Equal(0, Tracker.Progress().LevelXp);

        Check("Level up!");
        Assert.Equal(3, Tracker.Progress().Level);
        Assert.Empty(Tracker.Tasks);

        Check("reset shop");
        Assert.Equal(1, Tracker.Progress().Level);
    }

    [Fact]
    public void Unlock_everything_owns_the_whole_shop_for_free()
    {
        Check("unlock everything");

        Assert.All(ShopItems.Props, p => Assert.True(Tracker.OwnsProp(p.Id)));
        Assert.All(ThemeCatalog.Default.All, t => Assert.True(Tracker.OwnsTheme(t.Id)));
        Assert.All(ColorPresets.All, p => Assert.True(Tracker.OwnsLook(p.Id)));
        Assert.Equal(0, Tracker.Progress().Gold); // nothing paid, nothing given
        Assert.Empty(Tracker.ShownProps); // owned, not shown yet
    }

    [Fact]
    public void New_in_shop_makes_every_item_new_again()
    {
        var all = LooksPage.AllItems(Themes);
        Sync(Tracker.SeeShopAsync(all, firstTime: true));
        Assert.Empty(Tracker.NewInShop(all));

        Check("new in shop");

        Assert.Equal(all.Count, Tracker.NewInShop(all).Count);
        Assert.NotEmpty(RenderToday().FindAll("[data-testid=shop-new]"));
    }

    [Fact]
    public void Prices_show_on_what_is_not_owned_and_my_colors_is_free()
    {
        var cut = Render<LooksPage>();

        Assert.Empty(cut.FindAll("[data-testid=look-mine] [data-testid=price]"));
        Tab(cut, "colors");
        Assert.Equal($"{ShopItems.PresetPrice}", cut.Find("[data-testid=look-ocean] [data-testid=price]").TextContent);
        Tab(cut, "themes");
        Assert.Equal($"{ShopItems.ThemePrice}", cut.Find("[data-testid=theme-test-night] [data-testid=price]").TextContent);
    }

    [Fact]
    public void Without_enough_gold_nothing_is_bought()
    {
        var cut = Render<LooksPage>();
        Tab(cut, "colors");

        cut.Find("[data-testid=look-ocean]").Click();

        Assert.True(cut.Find("[data-testid=shop-buy]").HasAttribute("disabled"));
        Assert.Equal($"{ShopItems.PresetPrice} more", cut.Find("[data-testid=shop-missing]").TextContent);
        Assert.Null(Tracker.Look);
        Assert.False(Sync(Tracker.BuyLookAsync("ocean")));
    }

    [Fact]
    public void Buying_pays_uses_it_and_keeps_it()
    {
        Check("give me credit");
        var cut = Render<LooksPage>();
        Tab(cut, "colors");

        cut.Find("[data-testid=look-ocean]").Click();
        cut.Find("[data-testid=shop-buy]").Click();

        Assert.Equal("ocean", Tracker.Look?.Id);
        Assert.Equal("true", cut.Find("[data-testid=shop-tab-owned]").GetAttribute("aria-selected")); // to Owned (#264)
        Assert.Equal(ShopItems.CreditGift - ShopItems.PresetPrice, Tracker.Progress().Gold);
        Assert.Empty(cut.FindAll("[data-testid=shop-offer]"));
        Assert.Empty(cut.FindAll("[data-testid=look-ocean] [data-testid=price]"));
        Tab(cut, "colors");
        Assert.Empty(cut.FindAll("[data-testid=look-ocean]")); // no longer for sale
        Tab(cut, "owned");

        cut.Find("[data-testid=look-mine]").Click();
        cut.Find("[data-testid=look-ocean]").Click(); // owned: used at once, paid once
        Assert.Equal("ocean", Tracker.Look?.Id);
        Assert.Equal(ShopItems.CreditGift - ShopItems.PresetPrice, Tracker.Progress().Gold);
    }

    [Fact]
    public void A_prop_bought_is_shown_and_a_tap_hides_it_or_shows_it_again()
    {
        Check("give me credit");
        var cut = Render<LooksPage>();
        Tab(cut, "props");
        Assert.Equal($"{ShopItems.PropPrice}", cut.Find("[data-testid=prop-tino] [data-testid=price]").TextContent);

        cut.Find("[data-testid=prop-tino]").Click();
        Assert.Equal("_content/ActivityTracker.UI/img/props/tino-front.png", cut.Find("[data-testid=shop-offer] img").GetAttribute("src"));
        cut.Find("[data-testid=shop-buy]").Click();

        Assert.Equal(["tino"], Tracker.ShownProps.Select(p => p.Id));
        Assert.Equal(ShopItems.CreditGift - ShopItems.PropPrice, Tracker.Progress().Gold);
        Assert.Equal("true", cut.Find("[data-testid=prop-tino]").GetAttribute("aria-pressed"));

        cut.Find("[data-testid=prop-tino]").Click(); // owned: hidden, not bought again
        Assert.Empty(Tracker.ShownProps);
        Assert.Equal("false", cut.Find("[data-testid=prop-tino]").GetAttribute("aria-pressed"));
        cut.Find("[data-testid=prop-tino]").Click();
        Assert.Equal(["tino"], Tracker.ShownProps.Select(p => p.Id));
        Assert.Equal(ShopItems.CreditGift - ShopItems.PropPrice, Tracker.Progress().Gold);

        Sync(Tracker.ShowPropAsync("khadgar", true)); // not bought: not shown
        Assert.Equal(["tino"], Tracker.ShownProps.Select(p => p.Id));

        Sync(Tracker.BuyPropAsync("khadgar")); // several at once (#264)
        Assert.Equal(["tino", "khadgar"], Tracker.ShownProps.Select(p => p.Id));
    }

    [Fact]
    public void Reset_shop_takes_back_the_gold_and_what_was_bought()
    {
        Check("give me credit");
        Sync(Tracker.BuyThemeAsync(TestTheme));

        Sync(Tracker.BuyPropAsync("tino"));
        Check("reset shop");
        Assert.Empty(Tracker.ShownProps);

        Assert.Equal(0, Tracker.Progress().Gold);
        Assert.Null(Tracker.ThemeId);
        Assert.Null(Tracker.Look);
        Assert.False(Tracker.OwnsTheme(TestTheme.Id));
    }

    [Fact]
    public void The_look_in_use_before_the_shop_stays_owned()
    {
        Sync(Tracker.ApplyLookAsync("ocean"));

        Assert.True(Tracker.OwnsLook("ocean"));
        Assert.False(Tracker.OwnsLook("sunset"));
    }

    [Fact]
    public void The_buy_window_previews_the_look_on_a_small_today_and_the_app_keeps_its_own()
    {
        var looks = Render<LooksPage>();
        looks.Find("[data-testid=shop-tab-colors]").Click();
        looks.Find("[data-testid=look-ocean]").Click();

        var mini = looks.Find("[data-testid=shop-offer] [data-testid=mini-today] .mini-app");
        Assert.Contains($"--bg:{ColorPresets.Find("ocean")!.Background}", mini.GetAttribute("style"));
        Assert.Empty(looks.FindAll("[data-testid=shop-try]")); // no more trying it on the app (#264)
        Assert.Null(Tracker.Look);

        looks.Find("[data-testid=shop-cancel]").Click();
        looks.Find("[data-testid=shop-tab-themes]").Click();
        looks.Find($"[data-testid=theme-{TestTheme.Id}]").Click();
        var theme = looks.Find("[data-testid=shop-offer] [data-testid=mini-today]");
        Assert.Equal(TestTheme.Layers.Count, theme.QuerySelectorAll(".mini-layers .theme-layer").Length);
        Assert.Null(Tracker.ThemeId);
    }

    [Fact]
    public void A_themes_boxes_are_rewritten_for_the_preview_only()
    {
        var css = MiniToday.Boxes(TestTheme);

        Assert.DoesNotContain(".app .card", css);
        Assert.Contains(".mini-app .mini-card", css);
    }

    [Fact]
    public void Something_new_in_the_shop_shows_new_on_today_until_the_shop_opens()
    {
        var all = LooksPage.AllItems(Themes);
        Sync(Tracker.SeeShopAsync(all, firstTime: true));
        Assert.Empty(RenderToday().FindAll("[data-testid=shop-new]")); // what was there isn't new

        Sync(Tracker.SeeShopAsync(all.Where(i => i != ShopItems.PropItem("khadgar")).ToList(), firstTime: false)); // as before an update
        Assert.Single(Tracker.NewInShop(all));
        Assert.Equal("svg", RenderToday().Find("[data-testid=looks-link] [data-testid=shop-new]").TagName.ToLowerInvariant()); // drawn in pixels (#276)

        var looks = Render<LooksPage>();
        Tab(looks, "props");
        Assert.NotNull(looks.Find("[data-testid=prop-khadgar] [data-testid=shop-new-item]")); // tagged while the shop is open
        Assert.Empty(looks.FindAll("[data-testid=prop-tino] [data-testid=shop-new-item]"));
        Assert.Empty(Tracker.NewInShop(all));
        Assert.Empty(RenderToday().FindAll("[data-testid=shop-new]"));
    }

    [Fact]
    public void A_tap_on_the_gold_tells_how_to_earn_it_and_what_is_left()
    {
        Add(WebTestBase.Check("Run", ActivityTracker.Core.Models.Frequency.None));
        var looks = Render<LooksPage>();
        Assert.Empty(looks.FindAll("[data-testid=gold-recap]"));

        looks.Find("[data-testid=looks-gold]").Click();

        Assert.Contains("weekly objective", looks.Find("[data-testid=gold-recap]").TextContent);
        Assert.Contains($"{Rewards.ActivityGold} today", looks.Find("[data-testid=gold-recap-left]").TextContent);
        looks.Find(".gold-recap-backdrop").Click();
        Assert.Empty(looks.FindAll("[data-testid=gold-recap]"));
    }

    [Fact]
    public void Scenery_props_stand_on_the_tab_bar_and_cats_go_to_the_page()
    {
        Check("give me credit");
        var layout = Render<ActivityTracker.UI.Layout.MainLayout>(p => p.Add(l => l.Body, (Microsoft.AspNetCore.Components.RenderFragment)(b => b.AddContent(0, "page"))));
        Assert.Empty(layout.FindAll("[data-testid=prop-scenery]"));

        Sync(Tracker.BuyPropAsync("grass"));
        Sync(Tracker.BuyPropAsync("mushrooms"));
        Sync(Tracker.BuyPropAsync("brown-mushrooms"));
        Sync(Tracker.BuyPropAsync("tino"));

        layout.Render();
        Assert.Equal(
            new[] { "grass", "mushrooms", "brown-mushrooms" }.Sum(id => ShopItems.FindProp(id)!.Bar!.Count),
            layout.FindAll("[data-testid=prop-scenery] .theme-sprite").Count);
        Assert.Contains("img/props/grass/grass-1.png", layout.Find("[data-prop=grass] span").GetAttribute("style"));
        Assert.Contains("themes/mushroom/red-1.png", layout.Find("[data-prop=mushrooms] span").GetAttribute("style")); // red or brown (#276)
        Assert.Contains("themes/mushroom/brown-1.png", layout.Find("[data-prop=brown-mushrooms] span").GetAttribute("style"));
        var cats = System.Text.Json.JsonSerializer.Serialize(JSInterop.Invocations.Last(i => i.Identifier == "tracker.setProps").Arguments[0]);
        Assert.Contains("tino", cats);
        Assert.DoesNotContain("grass", cats); // only the characters sit on the page
    }
}
