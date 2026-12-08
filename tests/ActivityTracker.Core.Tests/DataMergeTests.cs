using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Sync;

namespace ActivityTracker.Core.Tests;

/// <summary>Merging the data of two devices from the copy they last synced (#212, sync #49).</summary>
public class DataMergeTests
{
    private static readonly DateTime Morning = TestData.Monday.ToDateTime(new TimeOnly(8, 0));

    /// <summary>Data as the app holds it: loaded, so with its upgrades done.</summary>
    private static TrackerData Synced() => Copy(TrackerJson.Deserialize(TrackerJson.Serialize(Raw())));

    private static TrackerData Raw()
    {
        var music = TestData.Quantity("Music");
        var sport = TestData.Check("Sport");
        return new TrackerData
        {
            Activities = [music, sport],
            Entries = [new Entry { ActivityId = music.Id, Timestamp = Morning, Value = 30 }],
            Tasks = [new TaskItem { Title = "Buy strings", Subtasks = [new Subtask { Title = "Nylon" }] }],
            Upgrades = ["mood-tracker"],
        };
    }

    private static TrackerData Copy(TrackerData data) => TrackerJson.Clone(data);

    private static TrackerData Merge(TrackerData synced, TrackerData local, TrackerData remote, bool localIsNewer = true) =>
        DataMerge.Merge(synced, local, remote, localIsNewer);

    [Fact]
    public void Changes_on_each_side_are_all_kept()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        // The phone logs sport in the morning, the PC adds a to-do in the afternoon.
        phone.Entries.Add(new Entry { ActivityId = synced.Activities[1].Id, Timestamp = Morning.AddHours(1) });
        pc.Tasks.Add(new TaskItem { Title = "Call Léa" });

        var merged = Merge(synced, phone, pc);

        Assert.Equal(2, merged.Entries.Count);
        Assert.Equal(["Buy strings", "Call Léa"], merged.Tasks.Select(t => t.Title));
        Assert.Equal(Serialize(merged), Serialize(Merge(synced, pc, phone)));
    }

    [Fact]
    public void Two_fields_of_the_same_item_changed_on_two_devices_are_both_kept()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Activities[0].Icon = "🎸";
        pc.Activities[0].Name = "Guitar";

        var merged = Merge(synced, phone, pc, localIsNewer: false);

        Assert.Equal(("Guitar", "🎸"), (merged.Activities[0].Name, merged.Activities[0].Icon));
    }

    [Fact]
    public void The_same_value_changed_on_both_sides_takes_the_newer_change()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Activities[0].Name = "Guitar";
        pc.Activities[0].Name = "Piano";

        Assert.Equal("Guitar", Merge(synced, phone, pc, localIsNewer: true).Activities[0].Name);
        Assert.Equal("Piano", Merge(synced, phone, pc, localIsNewer: false).Activities[0].Name);
    }

    [Fact]
    public void An_item_deleted_on_one_side_is_deleted_unless_the_other_side_edited_it()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Entries.Clear();
        phone.Tasks.Clear();
        pc.Tasks[0].Title = "Buy new strings";

        var merged = Merge(synced, phone, pc);

        Assert.Empty(merged.Entries); // untouched on the PC: deleted
        Assert.Equal("Buy new strings", Assert.Single(merged.Tasks).Title); // edited on the PC: kept
    }

    [Fact]
    public void Nested_items_merge_one_by_one()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Tasks[0].Subtasks[0].Done = true;
        pc.Tasks[0].Subtasks.Add(new Subtask { Title = "Picks" });

        var subtasks = Merge(synced, phone, pc).Tasks[0].Subtasks;

        Assert.Equal([("Nylon", true), ("Picks", false)], subtasks.Select(s => (s.Title, s.Done)));
    }

    [Fact]
    public void A_reorder_on_one_side_is_kept_with_the_items_added_on_the_other()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Activities.Reverse();
        pc.Activities.Add(TestData.Check("Reading"));

        var merged = Merge(synced, pc, phone);

        Assert.Equal(["Sport", "Music", "Reading"], merged.Activities.Select(a => a.Name));
    }

    [Fact]
    public void Notes_settings_and_upgrades_merge_by_key()
    {
        var synced = Synced();
        var phone = Copy(synced);
        var pc = Copy(synced);

        phone.Notes[TestData.Monday] = "Great day";
        phone.Settings.Theme = "woodland";
        phone.Upgrades.Add("phone-upgrade");
        pc.Upgrades.Add("pc-upgrade");
        pc.Notes[TestData.Monday.AddDays(1)] = "Rain";
        pc.Settings.FirstDayOfWeek = DayOfWeek.Sunday;

        var merged = Merge(synced, phone, pc);

        Assert.Equal(2, merged.Notes.Count);
        Assert.Equal(("woodland", DayOfWeek.Sunday), (merged.Settings.Theme, merged.Settings.FirstDayOfWeek));
        Assert.Equal(["phone-upgrade", "pc-upgrade"], merged.Upgrades.TakeLast(2));
        Assert.Equal(merged.Upgrades.Count, merged.Upgrades.Distinct().Count());
    }

    [Fact]
    public void Nothing_changed_on_one_side_gives_the_other_side()
    {
        var synced = Synced();
        var phone = Copy(synced);
        phone.Activities[1].Archived = true;
        phone.Entries.Add(new Entry { ActivityId = synced.Activities[0].Id, Timestamp = Morning, Value = 10 });

        Assert.Equal(Serialize(phone), Serialize(Merge(synced, Copy(synced), phone)));
        Assert.Equal(Serialize(phone), Serialize(Merge(synced, phone, Copy(synced))));
    }

    [Fact]
    public void Without_a_synced_copy_both_sides_are_put_together()
    {
        var phone = Synced();
        var pc = Copy(new TrackerData { Activities = [TestData.Check("Reading")], Upgrades = phone.Upgrades });

        var merged = DataMerge.Merge(null, pc, phone, localIsNewer: false);

        Assert.Equal(["Reading", "Music", "Sport"], merged.Activities.Select(a => a.Name));
        Assert.Single(merged.Entries);
    }

    private static string Serialize(TrackerData data) => TrackerJson.Serialize(data);
}
