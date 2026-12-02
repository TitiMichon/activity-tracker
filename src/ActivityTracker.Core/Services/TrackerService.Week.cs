using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public sealed partial class TrackerService
{
    /// <summary>The days of a tracker in the week containing <paramref name="date"/>, for the Track tab's week view (#99).</summary>
    public IReadOnlyList<TrackerDay> TrackerWeekDays(Activity tracker, DateOnly date) =>
        TrackerWeek.Days(date, FirstDayOfWeek)
            .Select(d => TrackerWeek.Day(tracker, TrackerValueOn(tracker, d), d, Today))
            .ToList();

    /// <summary>
    /// Sets a scale's level on <paramref name="day"/> (the Track tab's day editor, #131): a single entry that day, or none
    /// when <paramref name="optionId"/> is null. A day other than today is logged at the current time of day.
    /// </summary>
    public async Task SetTrackerLevelAsync(Guid id, string? optionId, DateOnly day)
    {
        var tracker = GetActivity(id) ?? throw new KeyNotFoundException($"Activity {id} not found.");
        if (tracker.Kind != ActivityKind.Scale)
        {
            throw new InvalidOperationException($"{tracker.Name} has no levels.");
        }

        var dayEntries = EntriesOn(day, id).ToList();
        if (optionId is null || tracker.FindOption(optionId) is null)
        {
            if (dayEntries.Count > 0)
            {
                _data.Entries.RemoveAll(e => e.ActivityId == id && e.Date == day);
                await PersistAsync();
            }

            return;
        }

        DateTime? at = day == Today ? null : day.ToDateTime(TimeOnly.FromDateTime(Now));
        if (dayEntries.Count == 0)
        {
            await LogAsync(id, optionId: optionId, at: at);
            return;
        }

        var last = dayEntries[^1];
        foreach (var extra in dayEntries.SkipLast(1))
        {
            _data.Entries.Remove(extra); // one level per day
        }

        last.OptionId = optionId;
        last.Timestamp = at ?? Now;
        await PersistAsync();
    }
}
