using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

public class TrackerRowViewTests : WebTestBase
{
    private Activity AddTracker(Activity activity)
    {
        activity.IsTracker = true;
        return Add(activity);
    }

    private Activity Mood() => AddTracker(Core.Services.ActivityTemplates.Create("mood", Today.AddDays(-30)));

    [Fact]
    public void Empty_circles_with_the_icon_and_name_below_and_an_add_circle()
    {
        Mood();
        var cut = Render<TrackerRow>();

        var tracker = cut.Find("[data-testid=tracker]");
        var circle = tracker.QuerySelector(".tracker-circle")!;
        Assert.Contains("empty", circle.ClassName);
        Assert.Equal("", circle.TextContent.Trim());
        Assert.Null(circle.GetAttribute("style"));
        Assert.Equal("Mood: nothing yet", circle.GetAttribute("aria-label"));
        Assert.Equal("🙂", tracker.QuerySelector(".tracker-label-icon")!.TextContent);
        Assert.Equal("Mood", tracker.QuerySelector(".tracker-name")!.GetAttribute("title"));
        Assert.Equal("Mood", tracker.QuerySelector(".tracker-name .tracker-label-text")!.TextContent);
        Assert.Equal("track/new?from=today", cut.Find("[data-testid=tracker-add]").GetAttribute("href"));
    }

    [Fact]
    public void A_scheduled_check_shows_on_its_days_ringed_until_its_times_are_done()
    {
        var teeth = Check("Teeth", Frequency.Daily);
        teeth.Schedule.TimesPerDay = 2;
        AddTracker(teeth);
        var bins = Check("Bins", Frequency.Weekly);
        bins.Schedule.DaysOfWeek = [DayOfWeek.Friday]; // today is a Monday
        AddTracker(bins);
        var cut = Render<TrackerRow>();

        var circle = Assert.Single(cut.FindAll("[data-testid=tracker] .tracker-circle"));
        Assert.Contains("due", circle.ClassName);
        Assert.Equal("Teeth: nothing yet, due today", circle.GetAttribute("aria-label"));

        circle.Click();
        circle = cut.Find("[data-testid=tracker] .tracker-circle");
        Assert.Equal("1/2", cut.Find("[data-testid=tracker-check-count]").TextContent);
        Assert.Contains("due", circle.ClassName);

        circle.Click();
        circle = cut.Find("[data-testid=tracker] .tracker-circle");
        Assert.DoesNotContain("due", circle.ClassName);
        Assert.Equal("Teeth: done", circle.GetAttribute("aria-label"));
        cut.Find("[data-testid=tracker-check-mark]");
    }

    [Fact]
    public void Tapping_mood_cycles_the_levels_and_colors_the_circle()
    {
        var mood = Mood();
        var cut = Render<TrackerRow>();

        cut.Find(".tracker-circle").Click();
        cut.Find(".tracker-circle").Click();

        var circle = cut.Find(".tracker-circle");
        Assert.Equal("Mood: Bad", circle.GetAttribute("aria-label"));
        Assert.Contains($"--fill:{mood.Options[1].Color}", circle.GetAttribute("style"));
        Assert.Single(Tracker.Entries);
    }

    [Fact]
    public void A_counter_shows_only_its_total_and_the_target_is_read_out()
    {
        AddTracker(new Activity
        {
            Name = "Water", Kind = ActivityKind.Quantity, Unit = "glasses", DefaultValue = 1, StartDate = Today,
            Goal = new Goal { Period = GoalPeriod.Day, Metric = GoalMetric.Sum, Target = 8 },
        });
        var cut = Render<TrackerRow>();

        cut.Find(".tracker-circle").Click();
        cut.Find(".tracker-circle").Click();

        Assert.Equal("2", cut.Find(".tracker-circle").TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=tracker-goal-mark]"));
        Assert.Equal("Water: 2 of 8", cut.Find(".tracker-circle").GetAttribute("aria-label"));
    }

    [Fact]
    public void Long_press_on_a_scale_shows_its_levels_to_pick_from()
    {
        var mood = Mood();
        var cut = Render<TrackerRow>();

        cut.Find(".tracker-circle").ContextMenu();
        Assert.Empty(cut.FindAll("[data-testid=tracker-plus]")); // moods aren't in a line: no + and − (#181)
        var levels = cut.FindAll("[data-testid=tracker-level]");
        Assert.Equal(["Awful", "Bad", "Okay", "Good", "Great"], levels.Select(l => l.QuerySelector(".tracker-level-name")!.TextContent));
        Assert.Equal($"track/{mood.Id}?from=today", cut.Find("[data-testid=tracker-settings]").GetAttribute("href"));

        cut.FindAll("[data-testid=tracker-level]")[3].Click(); // straight to Good
        Assert.Equal("Mood: Good", cut.Find(".tracker-circle").GetAttribute("aria-label"));
        Assert.Empty(cut.FindAll("[data-testid=tracker-menu]")); // picked: the palette closes

        cut.Find(".tracker-circle").ContextMenu();
        Assert.Equal("true", cut.FindAll("[data-testid=tracker-level]")[3].GetAttribute("aria-checked"));
        cut.FindAll("[data-testid=tracker-level]")[1].Click();
        Assert.Equal("Mood: Bad", cut.Find(".tracker-circle").GetAttribute("aria-label"));
        Assert.Single(Tracker.Entries); // still one level a day

        cut.Find(".tracker-circle").ContextMenu();
        cut.FindAll("[data-testid=tracker-level]")[1].Click(); // the current one again clears the day
        Assert.Equal("Mood: nothing yet", cut.Find(".tracker-circle").GetAttribute("aria-label"));
        Assert.Empty(Tracker.Entries);
    }

    [Fact]
    public void Long_press_on_a_counter_opens_plus_minus_and_settings()
    {
        AddTracker(new Activity { Name = "Water", Kind = ActivityKind.Quantity, Unit = "glasses", DefaultValue = 1, StartDate = Today });
        var cut = Render<TrackerRow>();

        cut.Find(".tracker-circle").ContextMenu();
        Assert.Empty(cut.FindAll("[data-testid=tracker-level]"));
        cut.Find("[data-testid=tracker-plus]").Click();
        cut.Find("[data-testid=tracker-plus]").Click();
        Assert.Equal("Water: 2", cut.Find(".tracker-circle").GetAttribute("aria-label"));

        cut.Find("[data-testid=tracker-minus]").Click();
        Assert.Equal("Water: 1", cut.Find(".tracker-circle").GetAttribute("aria-label"));

        cut.Find(".tracker-backdrop").Click();
        Assert.Empty(cut.FindAll("[data-testid=tracker-menu]"));
    }

    [Fact]
    public void Trackers_stay_out_of_the_day_list()
    {
        Mood();
        Add(Check("Stretch", Frequency.Daily));
        var cut = Render<Home>();

        Assert.Equal("Stretch", Assert.Single(cut.FindAll("[data-testid=day-activity]")).QuerySelector(".day-activity-name")!.TextContent);
        Assert.Single(cut.FindAll("[data-testid=tracker]"));
    }

    [Fact]
    public void Add_circle_opens_the_tracker_editor_and_saving_returns_to_today()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo("track/new?from=today");
        var cut = Render<TrackerEditorPage>();

        Assert.Equal("New tracker", cut.Find("h1").TextContent);
        cut.Find("[data-testid=tracker-name]").Input("Water");
        cut.Find("form").Submit();

        Assert.True(Assert.Single(Tracker.Activities).IsTracker);
        Assert.Equal(nav.BaseUri, nav.Uri);
    }
}
