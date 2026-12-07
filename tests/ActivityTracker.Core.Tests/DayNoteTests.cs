using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using Microsoft.Extensions.Time.Testing;
using static ActivityTracker.Core.Tests.TestData;

namespace ActivityTracker.Core.Tests;

/// <summary>The calendar's day panel (#115): a note per day, and trackers stepped on another day than today.</summary>
public class DayNoteTests
{
    private readonly InMemoryTrackerStore _store = EmptyStore();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 16, 9, 30, 0, TimeSpan.Zero));
    private readonly TrackerService _sut;

    public DayNoteTests()
    {
        _time.SetLocalTimeZone(TimeZoneInfo.Utc);
        _sut = new TrackerService(_store, _time);
        _sut.EnsureLoadedAsync().GetAwaiter().GetResult();
    }

    [Fact]
    public async Task A_note_belongs_to_its_day_trimmed()
    {
        await _sut.SetNoteAsync(Monday, "  Rainy, stayed in  ");

        Assert.Equal("Rainy, stayed in", _sut.NoteOn(Monday));
        Assert.True(_sut.HasNote(Monday));
        Assert.Null(_sut.NoteOn(Monday.AddDays(1)));
        Assert.False(_sut.HasNote(Monday.AddDays(-1)));
    }

    [Fact]
    public async Task An_empty_note_removes_it()
    {
        await _sut.SetNoteAsync(Monday, "Something");
        await _sut.SetNoteAsync(Monday, "   ");

        Assert.Null(_sut.NoteOn(Monday));
        Assert.False(_sut.HasNote(Monday));
    }

    [Fact]
    public async Task The_same_note_is_not_saved_again()
    {
        await _sut.SetNoteAsync(Monday, "Hello");
        var saves = _store.SaveCount;

        await _sut.SetNoteAsync(Monday, "Hello ");
        await _sut.SetNoteAsync(Monday.AddDays(1), null);

        Assert.Equal(saves, _store.SaveCount);
    }

    [Fact]
    public async Task Notes_are_saved_by_date_and_reloaded()
    {
        await _sut.SetNoteAsync(Monday, "Hello");

        Assert.Contains("\"notes\":{\"2026-11-16\":\"Hello\"}", _sut.Export());
        var reloaded = new TrackerService(_store, _time);
        await reloaded.EnsureLoadedAsync();
        Assert.Equal("Hello", reloaded.NoteOn(Monday));
    }

    [Fact]
    public async Task Notes_go_through_a_backup_and_its_import()
    {
        await _sut.SetNoteAsync(Monday, "Concert");
        await _sut.SetNoteAsync(Monday.AddDays(-3), "Tired");
        var backup = _sut.Export();

        var other = new TrackerService(EmptyStore(), _time);
        await other.EnsureLoadedAsync();
        await other.ImportAsync(backup);

        Assert.Equal("Concert", other.NoteOn(Monday));
        Assert.Equal("Tired", other.NoteOn(Monday.AddDays(-3)));
    }

    [Fact]
    public void Data_without_notes_or_with_null_notes_loads_with_none()
    {
        Assert.Empty(TrackerJson.Deserialize("""{"schemaVersion":2,"activities":[]}""").Notes);
        Assert.Empty(TrackerJson.Deserialize("""{"schemaVersion":2,"notes":null}""").Notes);
    }

    [Fact]
    public async Task Clearing_the_data_removes_the_notes()
    {
        await _sut.SetNoteAsync(Monday, "Hello");
        await _sut.ClearAsync();
        Assert.False(_sut.HasNote(Monday));
    }

    [Fact]
    public async Task A_tracker_steps_on_another_day_at_the_current_time()
    {
        var water = Quantity("Water", "glasses");
        water.IsTracker = true;
        await _sut.SaveActivityAsync(water);
        var friday = Monday.AddDays(-3);

        await _sut.StepTrackerAsync(water.Id, +1, on: friday);
        await _sut.StepTrackerAsync(water.Id, +1, on: friday);
        await _sut.StepTrackerAsync(water.Id, -1, on: friday);

        var entry = Assert.Single(_sut.EntriesFor(water.Id));
        Assert.Equal(friday.ToDateTime(new TimeOnly(9, 30)), entry.Timestamp);
        Assert.Equal(1, _sut.TrackerValueOn(water, friday).Total);
        Assert.True(_sut.TrackerValueOn(water, Monday).IsEmpty);
    }

    [Fact]
    public async Task A_scale_and_a_check_step_on_another_day_without_touching_today()
    {
        var mood = Mood();
        mood.IsTracker = true;
        var done = Check("Stretch");
        done.IsTracker = true;
        await _sut.SaveActivityAsync(mood);
        await _sut.SaveActivityAsync(done);
        var sunday = Monday.AddDays(-1);
        await _sut.StepTrackerAsync(mood.Id, +1); // today
        await _sut.StepTrackerAsync(done.Id, +1, wrap: true); // today

        await _sut.StepTrackerAsync(mood.Id, +1, on: sunday);
        await _sut.StepTrackerAsync(mood.Id, +1, on: sunday);
        await _sut.StepTrackerAsync(done.Id, +1, wrap: true, on: sunday);
        await _sut.StepTrackerAsync(done.Id, +1, wrap: true, on: sunday); // toggled back off

        Assert.Equal("ok", _sut.TrackerValueOn(mood, sunday).Level?.Id);
        Assert.Equal(sunday, Assert.Single(_sut.EntriesOn(sunday, mood.Id)).Date);
        Assert.Equal("bad", _sut.TrackerValueOn(mood, Monday).Level?.Id);
        Assert.True(_sut.TrackerValueOn(done, sunday).IsEmpty);
        Assert.Equal(1, _sut.TrackerValueOn(done, Monday).Total);
    }

    [Fact]
    public async Task A_scale_level_is_picked_on_any_day_and_cleared()
    {
        var mood = Mood();
        mood.IsTracker = true;
        await _sut.SaveActivityAsync(mood);
        var sunday = Monday.AddDays(-1);

        await _sut.SetTrackerLevelAsync(mood.Id, "great", on: sunday); // the palette picks, no stepping (#181)
        await _sut.SetTrackerLevelAsync(mood.Id, "bad", on: sunday);
        Assert.Equal("bad", Assert.Single(_sut.EntriesOn(sunday, mood.Id)).OptionId);
        Assert.True(_sut.TrackerValueOn(mood, Monday).IsEmpty);

        await _sut.SetTrackerLevelAsync(mood.Id, null, on: sunday);
        Assert.Empty(_sut.EntriesOn(sunday, mood.Id));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.SetTrackerLevelAsync(mood.Id, "nope"));
    }

    [Theory]
    [InlineData(ActivityKind.Check, 0, "")]
    [InlineData(ActivityKind.Check, 1, "✓")]
    [InlineData(ActivityKind.Check, 2, "2")]
    [InlineData(ActivityKind.Quantity, 1.5, "1.5")]
    [InlineData(ActivityKind.Quantity, 0, "")]
    public void The_week_placeholder_shows_a_check_or_the_number(ActivityKind kind, double total, string expected)
    {
        var tracker = new Activity { Name = "T", Kind = kind, IsTracker = true };
        Assert.Equal(expected, CalendarTrackers.ChipText(tracker, new TrackerValue(null, total)));
    }

    [Theory]
    [InlineData(0, 30, true)]
    [InlineData(-30, 30, true)]
    [InlineData(-31, 30, false)]
    [InlineData(-1, 0, false)]
    [InlineData(0, 0, true)]
    [InlineData(1, 30, false)]
    public void A_tracker_is_editable_back_to_its_retroactive_days_and_never_in_the_future(int offset, int days, bool expected)
    {
        var tracker = new Activity { Name = "T", IsTracker = true, EditableDays = days };
        Assert.Equal(expected, CalendarTrackers.IsEditable(tracker, Monday.AddDays(offset), Monday));
    }

    [Fact]
    public void A_scale_placeholder_has_no_text_its_level_shows()
    {
        var mood = Mood();
        Assert.Equal("", CalendarTrackers.ChipText(mood, new TrackerValue(mood.Options[0], 0)));
    }
}
