namespace ActivityTracker.Core.Models;

/// <summary>Where a layer sits on the screen; its offset counts from that edge or corner (#150).</summary>
public enum ThemeAnchor
{
    TopLeft,
    Top,
    TopRight,
    Left,
    Center,
    Right,
    BottomLeft,
    Bottom,
    BottomRight,
}

/// <summary>How a layer repeats: not at all (one moon), everywhere (a starry tile), or along one edge (a hill).</summary>
public enum ThemeRepeat
{
    None,
    Both,
    X,
    Y,
}

/// <summary>A pixel-art PNG of a theme, in its folder, with its size in art pixels (checked by the tests).</summary>
public sealed record ThemeImage(string File, int Width, int Height);

/// <summary>One layer of a theme's background, drawn under the app, bottom to top.</summary>
/// <param name="X">Offset from the anchor's side, in art pixels.</param>
/// <param name="Y">Offset from the anchor's top or bottom, in art pixels.</param>
/// <param name="Blink">
/// Seconds before the layer starts to blink (#174): hidden most of the time, it flashes now and then (twinkling stars).
/// Null for a layer always shown. Blinking layers stay hidden when the phone asks for less motion.
/// </param>
public sealed record ThemeLayer(ThemeImage Image, ThemeAnchor Anchor = ThemeAnchor.TopLeft, int X = 0, int Y = 0,
    ThemeRepeat Repeat = ThemeRepeat.None, double? Blink = null);

/// <summary>
/// A box drawn as a 9-slice: its corners stay as drawn, its edges and middle repeat to fit, so one small image makes
/// every card or button whatever its size.
/// </summary>
/// <param name="Slice">The size of the corners, in art pixels.</param>
public sealed record ThemeBox(ThemeImage Image, int Slice);

/// <summary>
/// A theme (#150): the colors of a preset (<see cref="ColorPreset"/>), background layers and, optionally, the cards and
/// buttons drawn as 9-slices. Pixel art is shown <see cref="Scale"/> times bigger, without smoothing.
/// </summary>
/// <param name="Id">Its folder under wwwroot/themes, and the value saved in the settings: never change it.</param>
public sealed record Theme(string Id, string Name, string PresetId, IReadOnlyList<ThemeLayer> Layers, ThemeBox? Card = null,
    ThemeBox? Button = null, int Scale = 2);
