using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>How far an activity is on a given day, e.g. "3 / 8" glasses of water.</summary>
public sealed record DayProgress(int Count, int Required)
{
    public bool IsDone => Count >= Required;

    public int Remaining => Math.Max(0, Required - Count);

    /// <summary>"Done ✓", "3 / 8" or "To do".</summary>
    public string Text => IsDone ? "Done ✓" : Required > 1 ? $"{Count} / {Required}" : "To do";

    public static int RequiredFor(Activity activity) => Math.Max(1, activity.Schedule.TimesPerDay);

    /// <remarks>The Steps activity (#198) is done once the day's steps reach its objective, not when it has an entry.</remarks>
    public static DayProgress Of(Activity activity, IEnumerable<Entry> entries, DateOnly date)
    {
        var day = entries.Where(e => e.ActivityId == activity.Id && e.Date == date);
        if (activity is { IsSteps: true, Goal: { Period: GoalPeriod.Day, IsLimit: false } goal })
        {
            return new(day.Sum(e => e.Value ?? 0) >= goal.Target ? 1 : 0, 1);
        }

        return new(day.Count(), RequiredFor(activity));
    }
}
