using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Trying a look before buying it (#252): the app shows it for a while, nothing is saved, and the items keep their
/// colors. Over with <see cref="StopTrial"/>, a purchase, or a restart.
/// </summary>
public sealed partial class TrackerService
{
    /// <summary>The look being tried: a preset, or a theme (its id, with its preset); null when none.</summary>
    public (string? PresetId, string? ThemeId)? Trial { get; private set; }

    /// <summary>The preset the app shows: the one tried, or the one in use.</summary>
    public ColorPreset? ShownLook => Trial is { } trial ? Preset(trial.PresetId) : Look;

    /// <summary>The theme the app shows: the one tried (none while trying a preset), or the one in use.</summary>
    public string? ShownThemeId => Trial is { } trial ? trial.ThemeId : ThemeId;

    public void TryLook(string presetId) => StartTrial((presetId, null));

    public void TryTheme(Theme theme) => StartTrial((theme.PresetId, theme.Id));

    /// <summary>Back to the look in use.</summary>
    public void StopTrial() => StartTrial(null);

    /// <summary>Buys what is tried, and uses it; false without enough gold.</summary>
    public async Task<bool> BuyTrialAsync(Func<string, Theme?> findTheme)
    {
        if (Trial is not { } trial)
        {
            return false;
        }

        var bought = trial.ThemeId is { } themeId && findTheme(themeId) is { } theme
            ? await BuyThemeAsync(theme)
            : trial.PresetId is { } presetId && await BuyLookAsync(presetId);
        if (bought)
        {
            StopTrial();
        }

        return bought;
    }

    private void StartTrial((string? PresetId, string? ThemeId)? trial)
    {
        Trial = trial;
        Changed?.Invoke();
    }
}
