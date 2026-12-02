namespace ActivityTracker.Core.Services;

/// <summary>A note per day (#115), written in the calendar's day panel. It belongs to the day only.</summary>
public sealed partial class TrackerService
{
    /// <summary>The day's note, or null when it has none.</summary>
    public string? NoteOn(DateOnly date) => _data.Notes.GetValueOrDefault(date);

    public bool HasNote(DateOnly date) => _data.Notes.ContainsKey(date);

    /// <summary>Writes the day's note, trimmed; an empty text removes it. Nothing is saved when it does not change.</summary>
    public async Task SetNoteAsync(DateOnly date, string? text)
    {
        var note = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        if (note == NoteOn(date))
        {
            return;
        }

        if (note is null)
        {
            _data.Notes.Remove(date);
        }
        else
        {
            _data.Notes[date] = note;
        }

        await PersistAsync();
    }
}
