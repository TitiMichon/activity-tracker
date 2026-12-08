using System.Text.Json.Nodes;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Persistence;
using ActivityTracker.Core.Sync;

namespace ActivityTracker.Core.Tests;

/// <summary>Fields added by a newer app are kept by an older one (#222).</summary>
public class UnknownFieldsTests
{
    private static readonly Guid Music = Guid.NewGuid();
    private static readonly Guid Reading = Guid.NewGuid();

    private static string Export(params (Guid Id, string Name)[] activities) => TrackerJson.Serialize(new TrackerData
    {
        Activities = activities.Select(a => new Activity { Id = a.Id, Name = a.Name, StartDate = new DateOnly(2026, 12, 1) }).ToList(),
    });

    private static JsonObject Newer()
    {
        var json = JsonNode.Parse(Export((Music, "Music"), (Reading, "Reading")))!.AsObject();
        json["activities"]![0]!["sticker"] = "cat";
        json["activities"]![1]!["sticker"] = "fox";
        json["purchases"] = new JsonArray("oak");
        return json;
    }

    [Fact]
    public void Reading_keeps_the_fields_this_app_does_not_know()
    {
        var read = UnknownFields.Read(Newer().ToJsonString());

        Assert.Equal("cat", read["activities"]![0]!["sticker"]!.GetValue<string>());
        Assert.Equal("oak", read["purchases"]![0]!.GetValue<string>());
        Assert.Equal("Music", read["activities"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public void They_go_back_onto_this_apps_data_where_the_items_still_are()
    {
        var newer = UnknownFields.Read(Newer().ToJsonString());

        var kept = UnknownFields.Keep(Export((Music, "Piano")), newer); // Reading deleted here

        var activity = Assert.Single(kept["activities"]!.AsArray())!;
        Assert.Equal("Piano", activity["name"]!.GetValue<string>());
        Assert.Equal("cat", activity["sticker"]!.GetValue<string>());
        Assert.Equal("oak", kept["purchases"]![0]!.GetValue<string>());
    }

    [Fact]
    public void A_newer_data_format_is_refused()
    {
        Assert.Throws<FormatException>(() => UnknownFields.Read("""{"schemaVersion":99}"""));
    }
}
