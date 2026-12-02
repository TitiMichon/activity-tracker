namespace ActivityTracker.Core.Services;

/// <summary>
/// The periods of the Activities tab's heatmaps (#125), in the "range" query value: the last 30 days, 3, 6 or 12 months
/// (the default) up to today, or a calendar year ("2025", as old heatmap links have it).
/// </summary>
public static class HeatmapRange
{
    public const string Default = "12m";

    /// <summary>The periods up to today, shortest first, with their labels.</summary>
    public static IReadOnlyList<(string Key, string Label)> Recent { get; } =
    [
        ("30d", "Last 30 days"),
        ("3m", "Last 3 months"),
        ("6m", "Last 6 months"),
        (Default, "Last 12 months"),
    ];

    /// <summary>A known period or a year; <see cref="Default"/> for anything else.</summary>
    public static string Normalize(string? key) => Recent.Any(r => r.Key == key) || Year(key) is not null ? key! : Default;

    /// <summary>The first and last days of the period <paramref name="key"/>, ending today (or with its year).</summary>
    public static (DateOnly From, DateOnly To) Resolve(string? key, DateOnly today)
    {
        if (Year(key) is { } year)
        {
            return (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        }

        var from = Normalize(key) switch
        {
            "30d" => today.AddDays(-29),
            "3m" => today.AddMonths(-3).AddDays(1),
            "6m" => today.AddMonths(-6).AddDays(1),
            _ => today.AddYears(-1).AddDays(1),
        };
        return (from, today);
    }

    /// <summary>The years to offer, newest first: this year, and the years of <paramref name="dates"/> (those with data).</summary>
    public static IReadOnlyList<int> Years(IEnumerable<DateOnly> dates, DateOnly today) =>
        [.. dates.Select(d => d.Year).Where(y => y <= today.Year).Append(today.Year).Distinct().OrderDescending()];

    private static int? Year(string? key) =>
        key is { Length: 4 } && int.TryParse(key, out var year) && year is >= 1 and <= 9999 ? year : null;
}
