using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>Color presets (#148): slots, painting, "My colors", and colors picked by hand.</summary>
public class ColorPresetTests
{
    private static readonly ColorPreset Pastel = ColorPresets.Find("pastel-lavender")!;
    private static readonly ColorPreset Neon = ColorPresets.Find("neon-green")!;

    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public ColorPresetTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    private async Task<Activity> AddAsync(string name, string color)
    {
        var activity = Check(name);
        activity.Color = color;
        await _sut.SaveActivityAsync(_sut.PaintNewActivity(activity));
        return activity;
    }

    [Fact]
    public void Older_data_gives_its_activities_then_its_lists_the_slots_in_turn()
    {
        var data = new TrackerData { Upgrades = [.. TrackerUpgrades.Keys.Where(k => k != TrackerUpgrades.ColorSlots)] };
        for (var i = 0; i < 7; i++)
        {
            data.Activities.Add(new Activity { Name = $"A{i}", SortOrder = 6 - i });
        }

        data.Lists.Add(new TodoList { Name = "Holiday" });
        data.Lists.Add(new TodoList { Id = TodoList.TodayId, Name = "Today", Color = "#ffeeee" });

        TrackerUpgrades.Apply(data);

        Assert.Equal([0, 5, 4, 3, 2, 1, 0], data.Activities.Select(a => a.ColorSlot)); // in their order: A6 first
        Assert.Equal(1, data.Lists[0].ColorSlot);
        Assert.Null(data.Lists[1].ColorSlot); // Today keeps its own color
    }

    [Fact]
    public async Task A_preset_paints_the_items_and_my_colors_brings_theirs_back()
    {
        var run = await AddAsync("Run", "#ef4444");
        var read = await AddAsync("Read", "#3b82f6");
        var holiday = await _sut.CreateListAsync("Holiday");

        await _sut.ApplyLookAsync(Pastel.Id);

        Assert.Equal(Pastel, _sut.Look);
        Assert.Equal([Pastel.Palette[0], Pastel.Palette[1]], new[] { run, read }.Select(a => _sut.GetActivity(a.Id)!.Color));
        Assert.Equal(Pastel.Palette[2], _sut.GetList(holiday.Id)!.Color); // pastel lists take the color itself

        await _sut.ApplyLookAsync(Neon.Id); // from one preset to another: the own colors stay
        Assert.Equal(Neon.Palette[0], _sut.GetActivity(run.Id)!.Color);
        Assert.Equal(ColorPresets.ListColor(Neon, 2), _sut.GetList(holiday.Id)!.Color);
        Assert.NotEqual(Neon.Palette[2], _sut.GetList(holiday.Id)!.Color); // a tint of the cards' color

        await _sut.ApplyLookAsync(null);

        Assert.Null(_sut.Look);
        Assert.Equal(["#ef4444", "#3b82f6"], new[] { run, read }.Select(a => _sut.GetActivity(a.Id)!.Color));
        Assert.Null(_sut.GetList(holiday.Id)!.Color);
        Assert.All(_sut.Activities, a => Assert.Null(a.OwnColor));
    }

    [Fact]
    public async Task My_own_colors_are_a_preset_and_reset_brings_the_items_colors_back()
    {
        var run = await AddAsync("Run", "#ef4444");
        var mine = new MyColors { Background = "#101820", Surface = "#1c2733", Text = "#f0f0f0", Accent = "#ffd166" };
        mine.Palette[0] = "#06d6a0";

        await _sut.SaveMyColorsAsync(mine);

        Assert.Equal(ColorPresets.MineId, _sut.Look!.Id);
        Assert.True(_sut.Look.Dark); // from the background
        Assert.Equal("#111111", _sut.Look.AccentText); // dark text on a light accent
        Assert.Equal("#06d6a0", _sut.GetActivity(run.Id)!.Color);

        await _sut.ApplyLookAsync(Neon.Id);
        await _sut.ApplyLookAsync(null); // "My colors" again: yours
        Assert.Equal("#06d6a0", _sut.GetActivity(run.Id)!.Color);

        await _sut.ResetMyColorsAsync();

        Assert.Null(_sut.Look);
        Assert.Null(_sut.MyColors);
        Assert.Equal("#ef4444", _sut.GetActivity(run.Id)!.Color);
    }

    [Fact]
    public void My_colors_fill_a_missing_or_broken_item_color()
    {
        var preset = ColorPresets.Mine(new MyColors { Palette = ["#123456", "nope"] });

        Assert.Equal(ColorPresets.Slots, preset.Palette.Count);
        Assert.Equal("#123456", preset.Palette[0]);
        Assert.Equal(new MyColors().Palette[1], preset.Palette[1]);
        Assert.False(preset.Dark);
        Assert.Equal("#ffffff", preset.AccentText);
    }

    [Fact]
    public async Task The_look_and_the_own_colors_are_kept_after_a_reload()
    {
        var run = await AddAsync("Run", "#ef4444");
        await _sut.ApplyLookAsync(Pastel.Id);

        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Equal(Pastel, reloaded.Look);
        await reloaded.ApplyLookAsync(null);
        Assert.Equal("#ef4444", reloaded.GetActivity(run.Id)!.Color);
    }

    [Fact]
    public async Task A_color_picked_by_hand_stays_under_every_preset()
    {
        var run = await AddAsync("Run", "#ef4444");
        var holiday = await _sut.CreateListAsync("Holiday");
        await _sut.ApplyLookAsync(Pastel.Id);

        var edited = TrackerJson.Clone(_sut.GetActivity(run.Id)!);
        TrackerService.PickColor(edited, "#123456");
        await _sut.SaveActivityAsync(edited);
        await _sut.SetListColorsAsync(holiday.Id, "#abcdef", null);
        await _sut.ApplyLookAsync(Neon.Id);
        await _sut.ApplyLookAsync(null);

        Assert.Equal("#123456", _sut.GetActivity(run.Id)!.Color);
        Assert.Equal("#abcdef", _sut.GetList(holiday.Id)!.Color);
    }

    [Fact]
    public async Task Changing_only_the_text_color_of_a_list_keeps_its_slot()
    {
        var holiday = await _sut.CreateListAsync("Holiday");
        await _sut.ApplyLookAsync(Pastel.Id);

        await _sut.SetListColorsAsync(holiday.Id, _sut.GetList(holiday.Id)!.Color, "#000000");
        await _sut.ApplyLookAsync(Neon.Id);

        Assert.Equal(ColorPresets.ListColor(Neon, 0), _sut.GetList(holiday.Id)!.Color);
    }

    [Fact]
    public async Task New_items_under_a_preset_take_the_next_slot_and_keep_a_color_for_my_colors()
    {
        await _sut.ApplyLookAsync(Pastel.Id);

        var run = await AddAsync("Run", _sut.DefaultNewColor());
        var holiday = await _sut.CreateListAsync("Holiday");

        Assert.Equal(Pastel.Palette[0], run.Color);
        Assert.Equal(ColorPresets.DefaultPalette[0], run.OwnColor);
        Assert.Equal(Pastel.Palette[1], holiday.Color);

        await _sut.ApplyLookAsync(null);
        Assert.Equal(ColorPresets.DefaultPalette[0], _sut.GetActivity(run.Id)!.Color);
        Assert.Null(_sut.GetList(holiday.Id)!.Color);
    }

    [Fact]
    public async Task An_unknown_preset_is_refused()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _sut.ApplyLookAsync("nope"));
        Assert.Null(_sut.Look);
    }

    [Fact]
    public void Every_preset_has_six_item_colors_and_a_unique_id()
    {
        Assert.All(ColorPresets.All, p => Assert.Equal(ColorPresets.Slots, p.Palette.Count));
        Assert.All(ColorPresets.All.SelectMany(p => p.Palette.Append(p.Background).Append(p.Surface).Append(p.Text).Append(p.Accent)),
            c => Assert.True(EntryAppearance.IsHexColor(c), c));
        Assert.Equal(ColorPresets.All.Count, ColorPresets.All.Select(p => p.Id).Distinct().Count());
    }

    [Fact]
    public void The_css_variables_mix_the_in_between_colors()
    {
        var vars = ColorPresets.CssVariables(Neon);

        Assert.Equal("dark", vars["color-scheme"]);
        Assert.Equal(Neon.Background, vars["--bg"]);
        Assert.Equal(Neon.Accent, vars["--accent"]);
        Assert.Equal("#808080", ColorMath.Mix("#000000", "#ffffff", 0.5));
        Assert.Equal("#ff0000", ColorMath.Mix("#ff0000", "#0000ff", 0));
    }

    [Fact]
    public void Tab_icons_take_the_accents_hue_but_not_a_grey_one()
    {
        Assert.Equal("sepia(1) hue-rotate(5deg) saturate(3.4)", ColorPresets.NavTint("#FFD66B")); // Night: yellow stars
        Assert.Contains("hue-rotate(52deg)", ColorPresets.NavTint("#6B8F47")); // Forest: green
        Assert.Equal("none", ColorPresets.NavTint("#111111")); // Ink
        Assert.Equal(ColorPresets.NavTint("#FFD66B"), ColorPresets.CssVariables(ColorPresets.Find("starry-night")!)["--nav-tint"]);
    }
}
