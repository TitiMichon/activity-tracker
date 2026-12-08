using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    /// <summary>
    /// The amount one + adds to a <see cref="ActivityKind.Quantity"/> activity on Today (#132): its default value
    /// (e.g. 30 min), or 1 when it has none (activities made before the step was required).
    /// </summary>
    public static double StepOf(Activity activity) => activity.DefaultValue is { } value && value > 0 ? value : 1;

    /// <summary>
    /// Adds the steps the phone counted to today's total of the Steps activity (#193), in a single entry a day.
    /// Nothing happens for no steps.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The activity does not exist.</exception>
    public async Task AddStepsAsync(Guid id, double steps)
    {
        _ = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        if (steps <= 0)
        {
            return;
        }

        if (EntriesOn(Today, id).LastOrDefault() is { } entry)
        {
            entry.Value = (entry.Value ?? 0) + steps;
            entry.Timestamp = Now;
            await PersistAsync();
            return;
        }

        await LogAsync(id, steps);
    }

    /// <summary>The sum of the values logged on <paramref name="date"/> for a quantity activity, e.g. 60 (min).</summary>
    public double TotalOn(Activity activity, DateOnly date) => EntriesOn(date, activity.Id).Sum(e => e.Value ?? 0);

    /// <summary>
    /// One step up (+1) or down (−1) of a quantity activity on Today's list (#132).
    /// Up logs a new entry of one <see cref="StepOf"/> while the day has fewer entries than its times per day (each one
    /// counts toward "2 / 8"), then adds the step to the day's last entry: one session of 60 min, not two of 30.
    /// Down takes a step off the day's last entry, and removes that entry when it holds one step or less.
    /// Returns the entry changed or added, or null when one was removed or there was nothing to remove.
    /// </summary>
    public async Task<Entry?> StepActivityAsync(Guid id, int direction)
    {
        var activity = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        if (activity.Kind != ActivityKind.Quantity)
        {
            throw new InvalidOperationException($"{activity.Name} is not a quantity activity.");
        }

        var step = StepOf(activity);
        var entries = EntriesOn(Today, id).ToList();
        if (direction > 0)
        {
            if (entries.Count < DayProgress.RequiredFor(activity))
            {
                return await LogAsync(id, step);
            }

            var last = entries[^1];
            last.Value = Round((last.Value ?? 0) + step);
            await PersistAsync();
            return last;
        }

        if (direction == 0 || entries.Count == 0)
        {
            return null;
        }

        var latest = entries[^1];
        var left = Round((latest.Value ?? 0) - step);
        if (left <= 0)
        {
            await DeleteEntryAsync(latest.Id);
            return null;
        }

        latest.Value = left;
        await PersistAsync();
        return latest;
    }

    /// <summary>Keeps sums of decimal steps (0.1 + 0.2) from drifting.</summary>
    private static double Round(double value) => Math.Round(value, 6);
}
