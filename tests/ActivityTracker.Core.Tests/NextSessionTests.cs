using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The next session of an activity, in the Activities list (#157).</summary>
public class NextSessionTests
{
    private static Activity Weekly(params DayOfWeek[] days)
    {
        var a = Check("Piano", Frequency.Weekly);
        a.Schedule.DaysOfWeek = [.. days];
        return a;
    }

    [Fact]
    public void Today_until_done_then_the_next_planned_day()
    {
        var a = Weekly(DayOfWeek.Monday, DayOfWeek.Thursday);

        Assert.Equal("Today", NextSession.Text(a, [], Monday));
        Assert.Equal("Thursday", NextSession.Text(a, [On(a, Monday)], Monday));
        Assert.Equal("Tomorrow", NextSession.Text(a, [], Monday.AddDays(2)));
    }

    [Fact]
    public void Twice_a_day_stays_today_until_both_are_done()
    {
        var a = Check("Teeth", Frequency.Daily);
        a.Schedule.TimesPerDay = 2;

        Assert.Equal("Today", NextSession.Text(a, [On(a, Monday)], Monday));
        Assert.Equal("Tomorrow", NextSession.Text(a, [On(a, Monday), On(a, Monday, hour: 20)], Monday));
    }

    [Fact]
    public void Further_than_a_week_shows_the_date()
    {
        var a = Check("Bills", Frequency.Monthly);
        a.Schedule.DayOfMonth = 5;

        Assert.Equal("5 Dec", NextSession.Text(a, [], Monday));
    }

    [Fact]
    public void Anytime_ended_and_archived()
    {
        Assert.Equal("Anytime", NextSession.Text(Check("Free"), [], Monday));

        var ended = Check("Course", Frequency.Daily);
        ended.Deadline = Monday.AddDays(-1);
        Assert.Equal("Ended", NextSession.Text(ended, [], Monday));
        Assert.Null(NextSession.Date(ended, [], Monday));

        var archived = Check("Old", Frequency.Daily);
        archived.Archived = true;
        Assert.Equal("Archived", NextSession.Text(archived, [], Monday));
    }
}
