using ActivityTracker.Core.Gamification;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>The shop (#236): presets for 10 gold, themes for 70, and the test commands.</summary>
public class ShopTests : WebTestBase
{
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

    [Fact]
    public void Prices_show_on_what_is_not_owned_and_my_colors_is_free()
    {
        var cut = Render<LooksPage>();

        Assert.Empty(cut.FindAll("[data-testid=look-mine] [data-testid=price]"));
        Assert.Equal($"{ShopItems.PresetPrice}", cut.Find("[data-testid=look-ocean] [data-testid=price]").TextContent);
        Assert.Equal($"{ShopItems.ThemePrice}", cut.Find("[data-testid=theme-test-night] [data-testid=price]").TextContent);
    }

    [Fact]
    public void Without_enough_gold_nothing_is_bought()
    {
        var cut = Render<LooksPage>();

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

        cut.Find("[data-testid=look-ocean]").Click();
        cut.Find("[data-testid=shop-buy]").Click();

        Assert.Equal("ocean", Tracker.Look?.Id);
        Assert.Equal(ShopItems.CreditGift - ShopItems.PresetPrice, Tracker.Progress().Gold);
        Assert.Empty(cut.FindAll("[data-testid=shop-offer]"));
        Assert.Empty(cut.FindAll("[data-testid=look-ocean] [data-testid=price]"));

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
        Assert.Equal($"{ShopItems.PropPrice}", cut.Find("[data-testid=prop-tino] [data-testid=price]").TextContent);

        cut.Find("[data-testid=prop-tino]").Click();
        Assert.Empty(cut.FindAll("[data-testid=shop-try]")); // a prop has no Try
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
    public void Trying_a_look_shows_it_without_saving_and_the_bar_buys_it()
    {
        var looks = Render<LooksPage>();
        looks.Find("[data-testid=look-ocean]").Click();
        Assert.NotNull(looks.Find("[data-testid=shop-offer] .look-preview")); // its preview in the window (#252)

        looks.Find("[data-testid=shop-try]").Click();

        Assert.Equal("ocean", Tracker.ShownLook?.Id);
        Assert.Null(Tracker.Look); // nothing saved
        var bar = Render<TrialBar>();
        Assert.Contains("Ocean", bar.Find("[data-testid=trial-bar]").TextContent);
        Assert.True(bar.Find("[data-testid=trial-buy]").HasAttribute("disabled")); // no gold yet

        Check("give me credit");
        bar.Find("[data-testid=trial-buy]").Click();

        Assert.Equal("ocean", Tracker.Look?.Id);
        Assert.Null(Tracker.Trial);
        Assert.Empty(bar.FindAll("[data-testid=trial-bar]"));
    }

    [Fact]
    public void Stopping_a_try_brings_the_look_back()
    {
        Tracker.TryTheme(TestTheme);
        Assert.Equal(TestTheme.Id, Tracker.ShownThemeId);

        Render<TrialBar>().Find("[data-testid=trial-stop]").Click();

        Assert.Null(Tracker.ShownThemeId);
        Assert.Null(Tracker.ShownLook);
    }
}
