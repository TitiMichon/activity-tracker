namespace ActivityTracker.Core.Models;

/// <summary>
/// A color preset (#148): the app's colors (background, cards, text, accent) and six colors given in turn to the
/// activities, trackers and lists, so they stay coherent. See <c>Services.ColorPresets</c> for the list.
/// </summary>
/// <param name="Id">Saved in <see cref="TrackerSettings.Look"/>: never change it.</param>
/// <param name="Family">Pastel, Neon, Classic or Elements: the folds of the Looks page (#252).</param>
/// <param name="Dark">Light text on a dark background: the app draws its controls for it.</param>
/// <param name="Palette">The six item colors, slot 0 to 5.</param>
/// <param name="ListTint">How much of an item color a list's card takes (1: all of it; 0.3: a tint of the cards' color).</param>
public sealed record ColorPreset(
    string Id,
    string Name,
    string Family,
    string Background,
    string Surface,
    string Text,
    string Accent,
    string AccentText,
    bool Dark,
    IReadOnlyList<string> Palette,
    double ListTint = 1);
