using System.Text.Json.Nodes;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Services;
using ActivityTracker.Core.Sync;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using ActivityTracker.UI.Sync;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ActivityTracker.Web.Tests;

/// <summary>Two devices linked by a code and kept in sync through the relay (#214).</summary>
public class SyncTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeSyncRelay _relay = new();

    private sealed record Device(TrackerService Tracker, SyncService Sync);

    private Device NewDevice()
    {
        var store = new InMemoryTrackerStore();
        var tracker = new TrackerService(store, _time);
        tracker.EnsureLoadedAsync().GetAwaiter().GetResult();
        var history = new RestorePointService(tracker, new RestorePointStore(new MemoryKeyValueStorage()), store);
        return new Device(tracker, new SyncService(tracker, history, _relay, new FakeSyncCipher(), new MemoryKeyValueStorage(), _time));
    }

    private static async Task<Device> WithMusicAsync(Device device)
    {
        var music = new Activity { Name = "Music", Kind = ActivityKind.Quantity, Unit = "min", StartDate = new DateOnly(2026, 12, 1) };
        await device.Tracker.SaveActivityAsync(music);
        await device.Tracker.LogAsync(music.Id, 30);
        return device;
    }

    private static string Data(Device device) => device.Tracker.Export();

    [Fact]
    public async Task A_new_device_takes_the_data_of_the_device_showing_the_code()
    {
        var phone = await WithMusicAsync(NewDevice());
        var pc = NewDevice();

        var code = await phone.Sync.StartLinkAsync();
        var preview = await pc.Sync.PreviewAsync(code);
        await pc.Sync.JoinAsync(keepTheirs: true);
        await pc.Sync.SyncAsync();
        await phone.Sync.SyncAsync();

        Assert.Equal(phone.Tracker.Activities.Count, preview!.Activities);
        Assert.Equal(1, preview.Entries);
        Assert.Equal(Data(phone), Data(pc));
        Assert.True(pc.Sync.IsLinked);
        Assert.Equal(code, pc.Sync.Code);
    }

    [Fact]
    public async Task A_device_can_give_its_data_to_the_others_instead()
    {
        var phone = NewDevice();
        var pc = await WithMusicAsync(NewDevice());

        await pc.Sync.PreviewAsync(await phone.Sync.StartLinkAsync());
        await pc.Sync.JoinAsync(keepTheirs: false);
        await phone.Sync.SyncAsync();
        await pc.Sync.SyncAsync();

        Assert.Contains(phone.Tracker.Activities, a => a.Name == "Music");
        Assert.Equal(Data(pc), Data(phone));
    }

    [Fact]
    public async Task Changes_made_on_both_devices_end_up_on_both()
    {
        var phone = await WithMusicAsync(NewDevice());
        var pc = NewDevice();
        await pc.Sync.PreviewAsync(await phone.Sync.StartLinkAsync());
        await pc.Sync.JoinAsync(keepTheirs: true);

        var music = phone.Tracker.Activities.Single(a => a.Name == "Music");
        await phone.Tracker.LogAsync(music.Id, 15); // offline on the phone
        _time.Advance(TimeSpan.FromMinutes(5));
        await pc.Tracker.SaveActivityAsync(new Activity { Name = "Reading", StartDate = new DateOnly(2026, 12, 1) });

        await pc.Sync.SyncAsync();
        await phone.Sync.SyncAsync();
        await pc.Sync.SyncAsync();

        Assert.Equal(Data(phone), Data(pc));
        Assert.Equal(2, pc.Tracker.EntriesFor(music.Id).Count());
        Assert.Contains(phone.Tracker.Activities, a => a.Name == "Reading");
        Assert.Null(phone.Sync.Error);
    }

    [Fact]
    public async Task The_same_value_changed_on_both_devices_keeps_the_latest_change()
    {
        var phone = await WithMusicAsync(NewDevice());
        var pc = NewDevice();
        await pc.Sync.PreviewAsync(await phone.Sync.StartLinkAsync());
        await pc.Sync.JoinAsync(keepTheirs: true);
        var id = phone.Tracker.Activities.Single(a => a.Name == "Music").Id;

        await Rename(pc, id, "Piano");
        _time.Advance(TimeSpan.FromMinutes(1));
        await Rename(phone, id, "Guitar"); // the latest
        await pc.Sync.SyncAsync();
        await phone.Sync.SyncAsync();
        await pc.Sync.SyncAsync();

        Assert.Equal("Guitar", pc.Tracker.GetActivity(id)!.Name);
        Assert.Equal(Data(phone), Data(pc));
    }

    private static async Task Rename(Device device, Guid id, string name)
    {
        var activity = TrackerJson.Clone(device.Tracker.GetActivity(id)!);
        activity.Name = name;
        await device.Tracker.SaveActivityAsync(activity);
    }

    [Fact]
    public async Task Wrong_codes_and_newer_apps_are_told_apart()
    {
        var pc = NewDevice();

        Assert.Null(await pc.Sync.PreviewAsync("hello"));
        await Assert.ThrowsAsync<SyncException>(() => pc.Sync.PreviewAsync(SyncKey.Create().Code)); // no device behind it

        // Data in a newer format: this one must update first, and changes nothing meanwhile.
        var phone = await WithMusicAsync(NewDevice());
        var code = await phone.Sync.StartLinkAsync();
        await pc.Sync.PreviewAsync(code);
        await pc.Sync.JoinAsync(keepTheirs: true);
        var key = SyncKey.Parse(code)!;
        await WriteFromNewerAppAsync(key, """{"schemaVersion":99}""");
        var before = Data(pc);

        await pc.Sync.SyncAsync();

        Assert.True(pc.Sync.NeedsUpdate);
        Assert.NotNull(pc.Sync.Error);
        Assert.Equal(before, Data(pc));
    }

    [Fact]
    public async Task An_older_app_keeps_what_a_newer_one_added_and_syncs_the_rest()
    {
        var pc = await WithMusicAsync(NewDevice()); // the older app
        var code = await pc.Sync.StartLinkAsync();
        var key = SyncKey.Parse(code)!;
        var id = pc.Tracker.Activities.Single(a => a.Name == "Music").Id;

        // A newer app adds a field to an activity and a list this app doesn't know.
        var newer = JsonNode.Parse(Data(pc))!.AsObject();
        Item(newer, id)["sticker"] = "cat";
        newer["purchases"] = new JsonArray(new JsonObject { ["id"] = "p1", ["item"] = "oak" });
        await WriteFromNewerAppAsync(key, newer.ToJsonString());

        // This app changes what it knows: the rest goes on as it was.
        _time.Advance(TimeSpan.FromMinutes(1));
        await pc.Sync.SyncAsync();
        await Rename(pc, id, "Piano");
        await pc.Sync.SyncAsync();

        var box = await MailboxAsync(key);
        Assert.Null(pc.Sync.Error);
        Assert.False(pc.Sync.NeedsUpdate);
        Assert.Equal("Piano", Item(box, id)["name"]!.GetValue<string>());
        Assert.Equal("cat", Item(box, id)["sticker"]!.GetValue<string>());
        Assert.Equal("oak", box["purchases"]![0]!["item"]!.GetValue<string>());

        // The newer app changes its field while this one logs: both changes are kept.
        Item(box, id)["sticker"] = "dog";
        await WriteFromNewerAppAsync(key, box.ToJsonString());
        _time.Advance(TimeSpan.FromMinutes(1));
        await pc.Tracker.LogAsync(id, 10);
        await pc.Sync.SyncAsync();

        box = await MailboxAsync(key);
        Assert.Equal("dog", Item(box, id)["sticker"]!.GetValue<string>());
        Assert.Equal(2, box["entries"]!.AsArray().Count);
        Assert.Equal("oak", box["purchases"]![0]!["item"]!.GetValue<string>());
    }

    private static JsonObject Item(JsonObject data, Guid id) =>
        data["activities"]!.AsArray().Single(a => a!["id"]!.GetValue<Guid>() == id)!.AsObject();

    private async Task WriteFromNewerAppAsync(SyncKey key, string json)
    {
        var envelope = SyncEnvelope.Of(json, "99.0.0", _time.GetLocalNow().DateTime).Serialize();
        await _relay.WriteAsync(key, _relay.VersionOf(key), await new FakeSyncCipher().EncryptAsync(key, envelope));
    }

    private async Task<JsonObject> MailboxAsync(SyncKey key)
    {
        var read = await _relay.ReadAsync(key, null);
        var envelope = SyncEnvelope.Parse(await new FakeSyncCipher().DecryptAsync(key, read.Data!))!;
        return JsonNode.Parse(envelope.Json)!.AsObject();
    }

    [Fact]
    public async Task Offline_is_reported_and_unlinking_forgets_the_link()
    {
        var phone = await WithMusicAsync(NewDevice());
        await phone.Sync.StartLinkAsync();

        _relay.Failure = new HttpRequestException("offline");
        await phone.Sync.SyncAsync();
        Assert.Contains("Can't reach", phone.Sync.Error);

        _relay.Failure = null;
        await phone.Sync.SyncAsync();
        Assert.Null(phone.Sync.Error);

        await phone.Sync.UnlinkAsync();
        Assert.False(phone.Sync.IsLinked);
    }
}

/// <summary>Settings → Sync (#214).</summary>
public class SyncCardTests : WebTestBase
{
    [Fact]
    public void Showing_a_code_links_this_device_and_shows_the_code()
    {
        var card = Render<SyncCard>();

        card.Find("[data-testid=sync-show]").Click();

        card.WaitForAssertion(() => Assert.StartsWith(SyncKey.Prefix, card.Find("[data-testid=sync-code]").TextContent));
        card.Find("[data-testid=sync-done]").Click();
        Assert.Contains("Linked", card.Find("[data-testid=sync-status]").TextContent);
    }

    [Fact]
    public async Task A_pasted_code_asks_whose_data_to_keep()
    {
        var other = SyncKey.Create();
        var envelope = SyncEnvelope.Of(TrackerJson.Serialize(new TrackerData()), AppInfo.Version, Time.GetLocalNow().DateTime).Serialize();
        await SyncRelay.WriteAsync(other, 0, await new FakeSyncCipher().EncryptAsync(other, envelope));
        var card = Render<SyncCard>();

        card.Find("[data-testid=sync-input]").Input(other.Code);
        card.Find("form.sync-paste").Submit();

        card.WaitForAssertion(() => Assert.Contains("0 activities", card.Find("[data-testid=sync-preview]").TextContent));
        card.Find("[data-testid=sync-keep-theirs]").Click();
        card.WaitForAssertion(() => Assert.NotNull(card.Find("[data-testid=sync-status]")));
    }

    private async Task<SyncKey> OtherDeviceAsync()
    {
        var other = SyncKey.Create();
        var envelope = SyncEnvelope.Of(TrackerJson.Serialize(new TrackerData()), AppInfo.Version, Time.GetLocalNow().DateTime).Serialize();
        await SyncRelay.WriteAsync(other, 0, await new FakeSyncCipher().EncryptAsync(other, envelope));
        return other;
    }

    private static string[] Choices(IRenderedComponent<SyncCard> card) =>
        card.FindAll("[data-testid^=sync-keep]").Select(b => b.GetAttribute("data-testid") + (b.ClassList.Contains("primary") ? "*" : "")).ToArray();

    [Fact]
    public async Task A_computer_pasting_the_phones_code_highlights_the_other_devices_data()
    {
        var other = await OtherDeviceAsync();
        var card = Render<SyncCard>();

        card.Find("[data-testid=sync-input]").Input(other.Code);
        card.Find("form.sync-paste").Submit();

        card.WaitForAssertion(() => Assert.Equal(["sync-keep-theirs*", "sync-keep-mine"], Choices(card)));
    }

    [Fact]
    public async Task The_phone_app_highlights_its_own_data_first()
    {
        Services.AddSingleton(ActivityTracker.UI.Platform.PlatformInfo.Android);
        var other = await OtherDeviceAsync();
        var card = Render<SyncCard>();

        card.Find("[data-testid=sync-input]").Input(other.Code);
        card.Find("form.sync-paste").Submit();

        card.WaitForAssertion(() => Assert.Equal(["sync-keep-mine*", "sync-keep-theirs"], Choices(card)));
    }

    [Fact]
    public async Task The_device_that_scanned_the_code_highlights_its_own_data_first()
    {
        var other = await OtherDeviceAsync();
        var card = Render<SyncCard>();

        await card.InvokeAsync(() => card.Instance.Scanned(other.Code));

        card.WaitForAssertion(() => Assert.Equal(["sync-keep-mine*", "sync-keep-theirs"], Choices(card)));
    }

    [Fact]
    public async Task A_linked_phone_can_scan_another_code()
    {
        JSInterop.Setup<bool>("tracker.canScan").SetResult(true);
        await Services.GetRequiredService<SyncService>().StartLinkAsync();
        var card = Render<SyncCard>();

        card.WaitForAssertion(() => Assert.NotNull(card.Find("[data-testid=sync-status] ~ .actions [data-testid=sync-scan]")));
    }

    [Fact]
    public void A_wrong_code_says_so()
    {
        var card = Render<SyncCard>();

        card.Find("[data-testid=sync-input]").Input("hello");
        card.Find("form.sync-paste").Submit();

        card.WaitForAssertion(() => Assert.Contains("not a link code", card.Find("[data-testid=sync-error]").TextContent));
    }

    [Fact]
    public async Task A_blocked_sync_puts_a_dot_on_Todays_settings_icon()
    {
        var sync = Services.GetRequiredService<SyncService>();
        await sync.StartLinkAsync();
        var home = Render<ActivityTracker.UI.Pages.Home>();
        Assert.Empty(home.FindAll("[data-testid=sync-dot]"));

        SyncRelay.Failure = new HttpRequestException("offline");
        await sync.SyncAsync();

        home.WaitForAssertion(() => Assert.NotNull(home.Find("[data-testid=sync-dot]")));
        Assert.Equal("Settings, sync problem", home.Find("[data-testid=settings-link]").GetAttribute("aria-label"));
    }
}
