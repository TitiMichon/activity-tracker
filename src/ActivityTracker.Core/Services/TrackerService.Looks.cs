using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;

namespace ActivityTracker.Core.Services;

/// <summary>
/// Color presets (#148). Activities, trackers and the lists you make have a slot (0 to 5); a preset paints each of them
/// with its slot's color and keeps the color it had in <see cref="Activity.OwnColor"/>, which "My colors" brings back.
/// A color picked by hand clears the slot: that item keeps its color under every preset.
/// </summary>
public sealed partial class TrackerService
{
    /// <summary>The preset in use; null for "My colors" without colors of your own.</summary>
    public ColorPreset? Look => Preset(_data.Settings.Look);

    /// <summary>The colors picked for "My colors" (#225); null for the app's own.</summary>
    public MyColors? MyColors => _data.Settings.MyColors;

    /// <summary>Makes <paramref name="colors"/> "My colors" (#225) and uses them, repainting the items that have a slot.</summary>
    public Task SaveMyColorsAsync(MyColors colors)
    {
        _data.Settings.MyColors = TrackerJson.Clone(colors);
        return ApplyAsync(ColorPresets.MineId, null);
    }

    /// <summary>Back to the app's own colors for "My colors", and uses them.</summary>
    public Task ResetMyColorsAsync()
    {
        _data.Settings.MyColors = null;
        return ApplyAsync(null, null);
    }

    private ColorPreset? Preset(string? id) =>
        id == ColorPresets.MineId
            ? _data.Settings.MyColors is { } mine ? ColorPresets.Mine(mine) : null
            : ColorPresets.Find(id);

    /// <summary>The slot of the next new item: items take the six slots in turn.</summary>
    public int NextColorSlot() => (_data.Activities.Count + _data.Lists.Count(l => !TodoList.IsBuiltIn(l.Id))) % ColorPresets.Slots;

    /// <summary>The color a new activity or tracker gets without a preset: the swatches in turn.</summary>
    public string DefaultNewColor() => ColorPresets.DefaultPalette[_data.Activities.Count % ColorPresets.DefaultPalette.Count];

    /// <summary>
    /// Gives a new activity or tracker (not saved yet) the next slot and, under a preset, that slot's color; the color
    /// it came with is kept for "My colors".
    /// </summary>
    public Activity PaintNewActivity(Activity activity)
    {
        activity.ColorSlot = NextColorSlot();
        activity.OwnColor = null;
        if (Look is { } preset)
        {
            activity.OwnColor = activity.Color;
            activity.Color = ColorPresets.ItemColor(preset, activity.ColorSlot.Value);
        }

        return activity;
    }

    /// <summary>A color picked by hand: the item keeps it under every preset.</summary>
    public static void PickColor(Activity activity, string color)
    {
        activity.Color = color;
        activity.ColorSlot = null;
        activity.OwnColor = null;
    }

    /// <summary>The id of the theme in use (#150), null for none.</summary>
    public string? ThemeId => _data.Settings.Theme;

    /// <summary>
    /// Uses <paramref name="presetId"/>, or "My colors" when null (with your own colors, if you picked some), and repaints the items that have a slot. Leaves the
    /// theme, if one was in use.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such preset.</exception>
    public Task ApplyLookAsync(string? presetId) => ApplyAsync(presetId, null);

    /// <summary>Uses a theme (#150): its background and boxes, and the colors of its preset.</summary>
    /// <exception cref="ArgumentException">Its preset does not exist.</exception>
    public Task ApplyThemeAsync(Theme theme) => ApplyAsync(theme.PresetId, theme.Id);

    private async Task ApplyAsync(string? presetId, string? themeId)
    {
        if (presetId is null && _data.Settings.MyColors is not null)
        {
            presetId = ColorPresets.MineId;
        }

        var preset = Preset(presetId);
        if (presetId is not null && preset is null)
        {
            throw new ArgumentException($"No color preset named {presetId}.", nameof(presetId));
        }

        _data.Settings.Look = preset?.Id;
        _data.Settings.Theme = themeId;
        foreach (var activity in _data.Activities.Where(a => a.ColorSlot is not null))
        {
            if (preset is not null)
            {
                activity.OwnColor ??= activity.Color;
                activity.Color = ColorPresets.ItemColor(preset, activity.ColorSlot!.Value);
            }
            else if (activity.OwnColor is { } own)
            {
                activity.Color = own;
                activity.OwnColor = null;
            }
        }

        foreach (var list in _data.Lists.Where(l => l.ColorSlot is not null && !TodoList.IsBuiltIn(l.Id)))
        {
            if (preset is not null)
            {
                list.OwnColor ??= list.Color ?? "";
                list.Color = ColorPresets.ListColor(preset, list.ColorSlot!.Value);
            }
            else if (list.OwnColor is { } own)
            {
                list.Color = own.Length == 0 ? null : own;
                list.OwnColor = null;
            }
        }

        await PersistAsync();
    }

    /// <summary>Gives a new list its slot, and its color under the preset in use.</summary>
    /// <param name="color">A color picked for it (#294): it keeps it under every preset.</param>
    private void PaintNewList(TodoList list, string? color = null)
    {
        if (color is not null)
        {
            list.Color = color;
            return;
        }

        list.ColorSlot = NextColorSlot();
        if (Look is { } preset)
        {
            list.OwnColor = list.Color ?? "";
            list.Color = ColorPresets.ListColor(preset, list.ColorSlot.Value);
        }
    }
}
