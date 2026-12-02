using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The tracker editor's options (#96): icon, levels, daily goal and limit, calendar background.</summary>
public class TrackerOptionsTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public TrackerOptionsTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
    }

    private async Task<Activity> AddTrackerAsync(Activity activity)
    {
        await _sut.EnsureLoadedAsync();
        activity.IsTracker = true;
        await _sut.SaveActivityAsync(activity);
        return activity;
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("🙂", "🙂")]
    [InlineData("🙂😄", "😄")]
    [InlineData("👨‍👩‍👧", "👨‍👩‍👧")]
    [InlineData("🇫🇷", "🇫🇷")]
    [InlineData("👍🏽", "👍🏽")]
    [InlineData("ab ", "b")]
    public void The_icon_slot_keeps_the_last_symbol_typed(string? typed, string expected)
    {
        Assert.Equal(expected, EmojiText.LastSymbol(typed));
    }

    [Fact]
    public void Reset_needs_no_confirmation_while_the_levels_are_the_mood_scale()
    {
        var levels = ActivityTemplates.MoodScale();
        Assert.True(ActivityTemplates.IsMoodScale(levels));
        Assert.Equal(ActivityTemplates.MoodLevels.Select(l => l.Color), levels.Select(o => o.Color));

        levels[0].Color = "#000000";
        Assert.False(ActivityTemplates.IsMoodScale(levels));
        levels = ActivityTemplates.MoodScale();
        levels[2].Icon = "😐";
        Assert.False(ActivityTemplates.IsMoodScale(levels));
        levels = ActivityTemplates.MoodScale();
        levels.RemoveAt(4);
        Assert.False(ActivityTemplates.IsMoodScale(levels));
        levels = ActivityTemplates.MoodScale();
        levels[1].Label = "Meh"; // a level renamed (#110)
        Assert.False(ActivityTemplates.IsMoodScale(levels));
    }

    [Fact]
    public void The_mood_levels_have_names()
    {
        Assert.Equal(["Awful", "Bad", "Okay", "Good", "Great"], ActivityTemplates.MoodScale().Select(o => o.Label));
    }

    [Fact]
    public void A_tracker_needs_no_icon_nor_level_labels_but_an_activity_does()
    {
        var tracker = new Activity { Name = "Mood", Icon = "", IsTracker = true, Kind = ActivityKind.Scale, Options = ActivityTemplates.MoodScale() };
        tracker.Options.ForEach(o => o.Label = "");
        Assert.Empty(ActivityValidator.Validate(tracker));

        var activity = new Activity { Name = "Mood", Icon = "", Kind = ActivityKind.Scale, Options = tracker.Options };
        Assert.Equal(["Icon is required.", "Every option needs a label."], ActivityValidator.Validate(activity));
    }

    [Fact]
    public void Daily_goal_must_be_positive_and_limit_not_negative()
    {
        var water = Quantity("Water", "glasses");
        water.IsTracker = true;
        water.DailyGoal = 0;
        water.DailyLimit = -1;

        Assert.Equal(["Goal must be greater than 0.", "Limit cannot be negative."], ActivityValidator.Validate(water));
        water.DailyGoal = 8;
        water.DailyLimit = 0; // "none at all" is a valid limit
        Assert.Empty(ActivityValidator.Validate(water));
    }

    [Fact]
    public void Goal_and_limit_show_a_check_and_a_cross_once_reached()
    {
        Assert.False(new TrackerValue(null, 7, Goal: 8).GoalReached);
        Assert.True(new TrackerValue(null, 8, Goal: 8).GoalReached);
        Assert.True(new TrackerValue(null, 9, Goal: 8).GoalReached); // can keep going up
        Assert.False(new TrackerValue(null, 2, Limit: 3).LimitReached);
        Assert.True(new TrackerValue(null, 3, Limit: 3).LimitReached);
        Assert.False(new TrackerValue(null, 3, Limit: 3).IsOver);
        Assert.True(new TrackerValue(null, 4, Limit: 3).IsOver);
        Assert.False(new TrackerValue(null, 4).LimitReached);
    }

    [Fact]
    public async Task A_quantity_tracker_reads_its_daily_goal_and_limit()
    {
        var coffee = Quantity("Coffee", "cups");
        coffee.DailyGoal = 1;
        coffee.DailyLimit = 3;
        coffee.Goal = new Goal { Period = GoalPeriod.Week, Target = 5 }; // an objective over a period is apart
        await AddTrackerAsync(coffee);

        await _sut.StepTrackerAsync(coffee.Id, +1);
        Assert.Equal(new TrackerValue(null, 1, 1, 3), _sut.TrackerValueOn(coffee, _sut.Today));
        await _sut.StepTrackerAsync(coffee.Id, +1);
        await _sut.StepTrackerAsync(coffee.Id, +1);
        Assert.True(_sut.TrackerValueOn(coffee, _sut.Today).LimitReached);
    }

    [Fact]
    public async Task An_objective_per_day_still_counts_as_the_daily_goal_or_limit()
    {
        var smoke = Check("Cigarettes");
        smoke.Goal = new Goal { Period = GoalPeriod.Day, Target = 2, Direction = GoalDirection.AtMost };
        await AddTrackerAsync(smoke);
        var stretch = Check("Stretch");
        stretch.Goal = new Goal { Period = GoalPeriod.Day, Target = 1 };
        await AddTrackerAsync(stretch);

        Assert.Equal(new TrackerValue(null, 0, null, 2), _sut.TrackerValueOn(smoke, _sut.Today));
        Assert.Equal(new TrackerValue(null, 0, 1, null), _sut.TrackerValueOn(stretch, _sut.Today));
    }

    [Fact]
    public async Task Only_one_tracker_colors_the_calendar_background()
    {
        var mood = ActivityTemplates.Create("mood", Monday);
        mood.CalendarBackground = true;
        await AddTrackerAsync(mood);
        var energy = Mood();
        energy.Name = "Energy";
        energy.CalendarBackground = true;
        await AddTrackerAsync(energy);

        Assert.False(_sut.GetActivity(mood.Id)!.CalendarBackground);
        Assert.Equal(energy.Id, _sut.CalendarBackgroundTracker()?.Id);

        var sport = Check("Sport");
        sport.CalendarBackground = true;
        await _sut.SaveActivityAsync(sport); // not a tracker
        Assert.False(sport.CalendarBackground);
        Assert.Null(_sut.CalendarBackgroundTracker());

        energy.CalendarBackground = true;
        await _sut.SaveActivityAsync(energy);
        await _sut.SetTrackerActiveAsync(energy.Id, false);
        Assert.Null(_sut.CalendarBackgroundTracker()); // inactive
    }

    [Fact]
    public void Data_from_before_the_options_reads_with_their_defaults_and_keeps_them()
    {
        var data = TrackerJson.Deserialize("""
            {"schemaVersion":2,"activities":[{"id":"6f1c2a52-6b3a-4c7e-9a43-1b0f7d0b8f10","name":"Mood","icon":"🙂","color":"#14b8a6",
              "kind":"Scale","isTracker":true,"options":[{"id":"ok","label":"Okay","icon":"","color":"#a8b4c0","score":3}]}],
             "entries":[],"tasks":[]}
            """);

        var mood = Assert.Single(data.Activities);
        Assert.True(mood.UseScaleColors);
        Assert.False(mood.ShowIconOnToday);
        Assert.False(mood.CalendarBackground);
        Assert.Null(mood.DailyGoal);
        Assert.Null(mood.DailyLimit);
        Assert.Equal(30, mood.EditableDays);

        mood.UseScaleColors = false;
        mood.ShowIconOnToday = true;
        mood.CalendarBackground = true;
        mood.EditableDays = 7;
        var again = Assert.Single(TrackerJson.Deserialize(TrackerJson.Serialize(data)).Activities);
        Assert.False(again.UseScaleColors);
        Assert.True(again.ShowIconOnToday);
        Assert.True(again.CalendarBackground);
        Assert.Equal(7, again.EditableDays);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void An_old_backup_moves_a_quantity_trackers_objective_per_day_to_its_goal_or_limit(int schemaVersion)
    {
        var data = TrackerJson.Deserialize($$$"""
            {"schemaVersion":{{{schemaVersion}}},"upgrades":["mood-tracker"],"activities":[
              {"name":"Water","icon":"💧","kind":"Quantity","unit":"glasses","isTracker":true,"goal":{"period":"Day","metric":"Sum","target":8}},
              {"name":"Coffee","icon":"☕","kind":"Quantity","isTracker":true,"goal":{"period":"Day","metric":"Sum","target":3,"direction":"AtMost"}},
              {"name":"Steps","icon":"👟","kind":"Quantity","isTracker":true,"goal":{"period":"Week","metric":"Sum","target":50000}},
              {"name":"Smoke","icon":"🚬","kind":"Check","isTracker":true,"goal":{"period":"Day","metric":"Count","target":2,"direction":"AtMost"}},
              {"name":"Guitar","icon":"🎸","kind":"Quantity","goal":{"period":"Day","metric":"Sum","target":30}}],
             "entries":[]}
            """);

        Activity Named(string name) => data.Activities.Single(a => a.Name == name);
        Assert.Equal((8.0, (double?)null, (Goal?)null), (Named("Water").DailyGoal!.Value, Named("Water").DailyLimit, Named("Water").Goal));
        Assert.Equal((null, 3.0), (Named("Coffee").DailyGoal, Named("Coffee").DailyLimit!.Value));
        Assert.Null(Named("Coffee").Goal);
        Assert.Equal(GoalPeriod.Week, Named("Steps").Goal!.Period); // over a period: stays the objective
        Assert.Equal(GoalPeriod.Day, Named("Smoke").Goal!.Period); // Check trackers keep their objective
        Assert.Equal(GoalPeriod.Day, Named("Guitar").Goal!.Period); // activities are untouched
        Assert.Null(Named("Guitar").DailyGoal);
        Assert.Contains(TrackerUpgrades.TrackerDailyAmounts, data.Upgrades);
    }

    [Fact]
    public void Every_tracker_shows_its_icon_and_name_on_today_once_then_the_choice_stays()
    {
        var data = TrackerJson.Deserialize("""
            {"schemaVersion":2,"upgrades":["mood-tracker","tracker-daily-amounts"],"activities":[
              {"name":"Water","icon":"💧","kind":"Quantity","isTracker":true,"showIconOnToday":true},
              {"name":"Read","icon":"","kind":"Check","isTracker":true,"showIconOnToday":false}],
             "entries":[]}
            """);

        Assert.All(data.Activities, a => Assert.False(a.ShowIconOnToday));
        Assert.Contains(TrackerUpgrades.TodayIconAndName, data.Upgrades);

        data.Activities[0].ShowIconOnToday = true; // only the icon, chosen afterwards
        var again = TrackerJson.Deserialize(TrackerJson.Serialize(data));
        Assert.True(again.Activities[0].ShowIconOnToday);
    }

    [Fact]
    public void The_water_template_is_a_tracker_with_a_daily_goal()
    {
        var water = ActivityTemplates.Create("water", Monday);

        Assert.True(water.IsTracker);
        Assert.Equal(8, water.DailyGoal);
        Assert.Null(water.Goal);
        Assert.Null(water.Unit); // a glass a tap (#110)
        Assert.Null(water.DefaultValue);
    }

    [Fact]
    public void Retroactive_days_cannot_be_negative()
    {
        var mood = new Activity { Name = "Mood", Icon = "", IsTracker = true, EditableDays = 0 };
        Assert.Empty(ActivityValidator.Validate(mood)); // today only

        mood.EditableDays = -1;
        Assert.Equal(["Retroactive days cannot be negative."], ActivityValidator.Validate(mood));
    }

    [Fact]
    public void Quantity_trackers_count_taps_once_and_keep_each_day_against_their_goal()
    {
        const string waterId = "6f1c2a52-6b3a-4c7e-9a43-1b0f7d0b8f10";
        const string coffeeId = "7f1c2a52-6b3a-4c7e-9a43-1b0f7d0b8f10";
        const string guitarId = "8f1c2a52-6b3a-4c7e-9a43-1b0f7d0b8f10";
        var data = TrackerJson.Deserialize($$$"""
            {"schemaVersion":2,"upgrades":["mood-tracker","tracker-daily-amounts","today-icon-and-name"],"activities":[
              {"id":"{{{waterId}}}","name":"Water","icon":"💧","kind":"Quantity","unit":"ml","defaultValue":250,"isTracker":true,
               "dailyGoal":2000,"goal":{"period":"Week","metric":"Sum","target":14000}},
              {"id":"{{{coffeeId}}}","name":"Coffee","icon":"☕","kind":"Quantity","unit":"cups","defaultValue":1,"isTracker":true,"dailyLimit":3},
              {"id":"{{{guitarId}}}","name":"Guitar","icon":"🎸","kind":"Quantity","unit":"min","defaultValue":30}],
             "entries":[
              {"activityId":"{{{waterId}}}","timestamp":"2026-11-15T08:00:00","value":250},
              {"activityId":"{{{waterId}}}","timestamp":"2026-11-15T09:00:00","value":1750},
              {"activityId":"{{{coffeeId}}}","timestamp":"2026-11-15T08:00:00","value":2},
              {"activityId":"{{{guitarId}}}","timestamp":"2026-11-15T08:00:00","value":30}]}
            """);

        Activity Named(string name) => data.Activities.Single(a => a.Name == name);
        double?[] Values(Activity a) => data.Entries.Where(e => e.ActivityId == a.Id).Select(e => e.Value).ToArray();

        var water = Named("Water");
        Assert.Equal([1, 7], Values(water)); // 2000 ml of 2000: 8 of 8
        Assert.Equal((8.0, 56.0), (water.DailyGoal!.Value, water.Goal!.Target));
        Assert.Equal(((string?)null, (double?)null), (water.Unit, water.DefaultValue));

        var coffee = Named("Coffee");
        Assert.Equal([2], Values(coffee)); // already a tap each
        Assert.Equal((3.0, (string?)null, (double?)null), (coffee.DailyLimit!.Value, coffee.Unit, coffee.DefaultValue));

        var guitar = Named("Guitar"); // an activity: untouched
        Assert.Equal([30], Values(guitar));
        Assert.Equal(("min", 30.0), (guitar.Unit, guitar.DefaultValue!.Value));
        Assert.Contains(TrackerUpgrades.TrackerTapAddsOne, data.Upgrades);

        // Once only: a step set afterwards stays.
        water.DefaultValue = 2;
        var again = TrackerJson.Deserialize(TrackerJson.Serialize(data));
        Assert.Equal(2, again.Activities.Single(a => a.Name == "Water").DefaultValue);
        Assert.Equal([1, 7], again.Entries.Where(e => e.ActivityId == water.Id).Select(e => e.Value));
    }
}
