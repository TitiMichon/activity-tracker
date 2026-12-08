using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

public static class ActivityValidator
{
    public static IReadOnlyList<string> Validate(Activity activity)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(activity.Name))
        {
            errors.Add("Name is required.");
        }

        if (!activity.IsTracker && string.IsNullOrWhiteSpace(activity.Icon)) // a tracker's icon is optional
        {
            errors.Add("Icon is required.");
        }

        if (!EntryAppearance.IsHexColor(activity.Color))
        {
            errors.Add("Color must be a hex value like #4f46e5.");
        }

        if (activity.Kind == ActivityKind.Scale)
        {
            if (activity.Options.Count == 0)
            {
                errors.Add("A scale activity needs at least one option.");
            }
            else if (!activity.IsTracker && activity.Options.Any(o => string.IsNullOrWhiteSpace(o.Label))) // a tracker's levels are colors
            {
                errors.Add("Every option needs a label.");
            }
        }

        if (activity.Schedule.Frequency == Frequency.EveryNDays && activity.Schedule.Interval < 1)
        {
            errors.Add("Interval must be at least 1 day.");
        }

        if (activity.Schedule.Frequency == Frequency.Monthly && activity.Schedule.DayOfMonth is < 1 or > 31)
        {
            errors.Add("Day of month must be between 1 and 31.");
        }

        if (activity.Schedule.TimesPerDay is < 1 or > 100)
        {
            errors.Add("Times per day must be between 1 and 100.");
        }

        // A limit of 0 ("no cigarettes at all") is a valid objective; a target to reach must be positive.
        if (activity.Goal is { Direction: GoalDirection.AtMost, Target: < 0 })
        {
            errors.Add("Objective limit cannot be negative.");
        }
        else if (activity.Goal is { Direction: GoalDirection.AtLeast, Target: <= 0 })
        {
            errors.Add("Objective target must be greater than 0.");
        }

        if (activity.DailyGoal is <= 0)
        {
            errors.Add("Goal must be greater than 0.");
        }

        if (activity.DailyStretchGoal is { } stretch && stretch <= (activity.DailyGoal ?? 0))
        {
            errors.Add("The second goal must be above the first one.");
        }

        if (activity.DailyLimit is < 0)
        {
            errors.Add("Limit cannot be negative.");
        }

        if (activity.EditableDays < 0)
        {
            errors.Add("Retroactive days cannot be negative.");
        }

        if (activity.Deadline is { } deadline && deadline < activity.StartDate)
        {
            errors.Add("Deadline must be on or after the start date.");
        }

        return errors;
    }
}
