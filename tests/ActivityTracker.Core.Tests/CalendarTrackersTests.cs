using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Trackers on the calendar (#101): the mark of a day and the background tracker's tint.</summary>
public class CalendarTrackersTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public CalendarTrackersTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(EmptyStore(), _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    private static Activity AsTracker(Activity activity, string color = "#123456")
    {
        activity.IsTracker = true;
        activity.Color = color;
        return activity;
    }

    [Fact]
    public void Nothing_logged_gives_no_mark()
    {
        Assert.Null(CalendarTrackers.Mark(AsTracker(Mood()), new TrackerValue(null, 0)));
        Assert.Null(CalendarTrackers.Mark(AsTracker(Quantity("Water", "glasses")), new TrackerValue(null, 0, Goal: 8)));
        Assert.Null(CalendarTrackers.Mark(AsTracker(Check("Vitamins")), new TrackerValue(null, 0)));
    }

    [Fact]
    public void A_scale_takes_the_level_color_unless_scale_colors_are_off()
    {
        var mood = AsTracker(Mood());
        var bad = mood.Options[0];

        Assert.Equal(new CalendarMark("#ff0000", 1, ""), CalendarTrackers.Mark(mood, new TrackerValue(bad, 0)));

        mood.UseScaleColors = false;
        Assert.Equal(new CalendarMark("#123456", 1, ""), CalendarTrackers.Mark(mood, new TrackerValue(bad, 0)));
    }

    [Fact]
    public void A_level_without_a_valid_color_falls_back_to_the_tracker_color()
    {
        var mood = AsTracker(Mood());
        mood.Options[0].Color = "";
        Assert.Equal("#123456", CalendarTrackers.Mark(mood, new TrackerValue(mood.Options[0], 0))!.Color);
    }

    [Fact]
    public void A_check_is_full_once_done()
    {
        var vitamins = AsTracker(Check("Vitamins"));

        Assert.Equal(new CalendarMark("#123456", 1, "✓"), CalendarTrackers.Mark(vitamins, new TrackerValue(null, 1)));
        Assert.Equal(new CalendarMark("#123456", 1, "×3"), CalendarTrackers.Mark(vitamins, new TrackerValue(null, 3)));
    }

    [Theory]
    [InlineData(2, 8, 0.51, "2/8")]
    [InlineData(4, 8, 0.68, "4/8")]
    [InlineData(8, 8, 1, "8/8")]
    [InlineData(10, 8, 1, "10/8")]
    public void A_quantity_gets_stronger_toward_its_daily_goal(double total, double goal, double strength, string text)
    {
        var water = AsTracker(Quantity("Water", "glasses"));
        var mark = CalendarTrackers.Mark(water, new TrackerValue(null, total, Goal: goal))!;

        Assert.Equal("#123456", mark.Color);
        Assert.Equal(strength, mark.Strength);
        Assert.Equal(text, mark.Text);
    }

    [Fact]
    public void A_quantity_without_a_target_is_full_and_a_limit_counts_as_the_target()
    {
        var water = AsTracker(Quantity("Water", "glasses"));
        Assert.Equal(new CalendarMark("#123456", 1, "2.5"), CalendarTrackers.Mark(water, new TrackerValue(null, 2.5)));

        var coffee = AsTracker(Quantity("Coffee", "cups"));
        Assert.Equal(new CalendarMark("#123456", 0.51, "1/4"), CalendarTrackers.Mark(coffee, new TrackerValue(null, 1, Limit: 4)));
        Assert.Equal(1, CalendarTrackers.Mark(coffee, new TrackerValue(null, 5, Limit: 4))!.Strength);
    }

    [Fact]
    public async Task The_background_tracker_tints_the_days_with_its_value()
    {
        Assert.Null(_sut.CalendarTintOn(Monday)); // no background tracker

        var mood = AsTracker(Mood());
        mood.CalendarBackground = true;
        await _sut.SaveActivityAsync(mood);
        Assert.Null(_sut.CalendarTintOn(Monday)); // nothing logged

        await _sut.LogAsync(mood.Id, optionId: "great", at: Monday.ToDateTime(new TimeOnly(8, 0)));
        await _sut.LogAsync(mood.Id, optionId: "bad", at: Monday.AddDays(-1).ToDateTime(new TimeOnly(8, 0)));
        Assert.Equal("#00ff00", _sut.CalendarTintOn(Monday)?.Color);
        Assert.Equal("#ff0000", _sut.CalendarTintOn(Monday.AddDays(-1))?.Color);
        Assert.Null(_sut.CalendarTintOn(Monday.AddDays(-2)));

        await _sut.SetTrackerActiveAsync(mood.Id, false);
        Assert.Null(_sut.CalendarTintOn(Monday)); // an inactive tracker no longer tints
    }
}
