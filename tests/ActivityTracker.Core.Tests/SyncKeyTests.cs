using ActivityTracker.Core.Sync;

namespace ActivityTracker.Core.Tests;

/// <summary>The link code shared by synced devices (#214) and what they put in the mailbox.</summary>
public class SyncKeyTests
{
    [Fact]
    public void A_code_gives_back_the_same_key_room_and_token()
    {
        var key = SyncKey.Create();

        var read = SyncKey.Parse($"  {key.Code.ToLowerInvariant()[..5]}{key.Code[5..]} \n")!;

        Assert.StartsWith(SyncKey.Prefix, key.Code);
        Assert.Equal(key.Bytes, read.Bytes);
        Assert.Equal((key.Room, key.Token), (read.Room, read.Token));
        Assert.Matches("^[0-9a-f]{64}$", key.Room);
        Assert.NotEqual(key.Room, key.Token); // the relay's address never opens the mailbox by itself
        Assert.NotEqual(key.Room, SyncKey.Create().Room);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com")]
    [InlineData("ATS1-tooshort")]
    [InlineData("ATS1-***")]
    public void Other_texts_are_not_codes(string? text) => Assert.Null(SyncKey.Parse(text));

    [Fact]
    public void An_envelope_keeps_the_data_and_knows_a_newer_app()
    {
        var at = new DateTime(2026, 12, 8, 15, 0, 0);
        var envelope = SyncEnvelope.Of("{\"a\":1}", "1.24.0", at);

        var read = SyncEnvelope.Parse(envelope.Serialize())!;

        Assert.Equal(("{\"a\":1}", at), (read.Json, read.ChangedAt));
        Assert.True(read.IsNewerThan("1.23.9"));
        Assert.False(read.IsNewerThan("1.24.0-dev"));
        Assert.False(read.IsNewerThan("1.25.0"));
        Assert.Null(SyncEnvelope.Parse("not json"));
    }
}
