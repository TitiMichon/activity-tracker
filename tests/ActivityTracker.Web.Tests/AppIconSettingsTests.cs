using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Settings → App icon (#165).</summary>
public class AppIconSettingsTests : WebTestBase
{
    [Fact]
    public void The_web_app_has_no_app_icon_choice()
    {
        Assert.Empty(Render<SettingsPage>().FindAll("[data-testid=app-icons]"));
    }

    [Fact]
    public void The_android_app_picks_a_color_or_a_flag_behind_the_logo()
    {
        AppIcon.IsSupported = true;
        var cut = Render<AppIconSettings>();

        Assert.False(cut.Find("details[data-testid=app-icons]").HasAttribute("open")); // folded (#188)
        Assert.Contains("background:", cut.Find("[data-testid=app-icon-current]").GetAttribute("style"));
        Assert.Equal(["Colors", "Pride"], cut.FindAll("[role=radiogroup]").Select(g => g.GetAttribute("aria-label")));
        Assert.Equal("true", cut.Find("[data-testid=app-icon-indigo]").GetAttribute("aria-checked"));
        Assert.Contains("linear-gradient", cut.Find("[data-testid=app-icon-rainbow]").GetAttribute("style"));

        cut.Find("[data-testid=app-icon-rainbow]").Click();

        Assert.Equal("rainbow", AppIcon.Current);
        Assert.Equal("true", cut.Find("[data-testid=app-icon-rainbow]").GetAttribute("aria-checked"));
        Assert.Equal("false", cut.Find("[data-testid=app-icon-indigo]").GetAttribute("aria-checked"));
        Assert.Contains("linear-gradient", cut.Find("[data-testid=app-icon-current]").GetAttribute("style"));
    }
}
