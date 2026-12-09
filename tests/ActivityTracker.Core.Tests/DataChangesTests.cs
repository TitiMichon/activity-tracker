using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Tests;

/// <summary>What each change of the history (#128) is called.</summary>
public class DataChangesTests
{
    private readonly TrackerData _before;
    private readonly Activity _sport = TestData.Check("Sport");

    public DataChangesTests()
    {
        // As saved: loading runs the one-time upgrades, so "before" must have had them too.
        var data = new TrackerData();
        data.Activities.Add(_sport);
        _before = TrackerJson.Deserialize(TrackerJson.Serialize(data));
    }

    private TrackerData After(Action<TrackerData> change)
    {
        var after = TrackerJson.Deserialize(TrackerJson.Serialize(_before));
        change(after);
        return after;
    }

    private string Describe(Action<TrackerData> change) => DataChanges.Describe(_before, After(change));

    [Fact]
    public void Entries_name_their_activity()
    {
        var entry = TestData.On(_sport, TestData.Monday);
        Assert.Equal("Sport logged", Describe(d => d.Entries.Add(entry)));

        _before.Entries.Add(entry);
        Assert.Equal("Sport entry removed", Describe(d => d.Entries.Clear()));
        Assert.Equal("Sport entry edited", Describe(d => d.Entries[0].Note = "Long run"));
    }

    [Fact]
    public void Tasks_show_their_title()
    {
        Assert.Equal("Task added: Repair the car", Describe(d => d.Tasks.Add(new TaskItem { Title = "Repair the car" })));

        _before.Tasks.Add(new TaskItem { Title = "Repair the car" });
        Assert.Equal("Task done: Repair the car", Describe(d => d.Tasks[0].DoneAt = TestData.Monday.ToDateTime(TimeOnly.MinValue)));
        Assert.Equal("Task edited: Repair the car", Describe(d => d.Tasks[0].Notes = "Brakes"));
        Assert.Equal("Task deleted: Repair the car", Describe(d => d.Tasks.Clear()));
    }

    [Fact]
    public void Activities_notes_settings_and_big_changes()
    {
        Assert.Equal("Yoga added", Describe(d => d.Activities.Add(TestData.Check("Yoga"))));
        Assert.Equal("Sport deleted", Describe(d => d.Activities.Clear()));
        Assert.Equal("Sport edited", Describe(d => d.Activities[0].Color = "#000000"));
        Assert.Equal("Day note", Describe(d => d.Notes[TestData.Monday] = "Rainy"));
        Assert.Equal("Settings", Describe(d => d.Settings.FirstDayOfWeek = DayOfWeek.Sunday));
        Assert.Equal("Colors: Gold", Describe(d =>
        {
            d.Settings.Look = "mono-gold";
            d.Activities[0].Color = "#D4AF37";
        }));

        Assert.Equal("Many changes", Describe(d =>
        {
            for (var i = 0; i < 4; i++)
            {
                d.Entries.Add(TestData.On(_sport, TestData.Monday.AddDays(-i)));
            }
        }));
    }

    [Fact]
    public void The_shop_items_seen_are_no_change()
    {
        Assert.True(DataChanges.OnlyNotes(_before, After(d => d.Shop = new ShopData { Seen = ["look:ocean"] })));
        Assert.False(DataChanges.OnlyNotes(_before, After(d => d.Shop = new ShopData { Seen = ["look:ocean"], Bonus = 1000 })));
        Assert.False(DataChanges.OnlyNotes(_before, After(d => d.Activities.Clear())));
    }
}
