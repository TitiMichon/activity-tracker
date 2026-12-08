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
/// A shooting star (#203): now and then it crosses the screen along its diagonal, from the top right to the bottom left,
/// over the background layers and under the app. On its way it switches between its image and <paramref name="Twin"/>
/// (the same, mirrored over that diagonal), so it sparkles. None when the phone asks for less motion.
/// </summary>
/// <param name="Every">Seconds between two passes.</param>
/// <param name="Delay">Seconds before the first pass.</param>
/// <param name="Top">Where it comes in, in % of the screen's height from the top.</param>
public sealed record ThemeShootingStar(ThemeImage Image, ThemeImage Twin, double Every = 12, double Delay = 2, int Top = 0);

/// <summary>
/// A small animated sprite standing on the tab bar (#216), like a mushroom: it switches between its image and
/// <paramref name="Twin"/>, half of <paramref name="Every"/> each. Over the background layers and under the app. It
/// stays still on its first image when the phone asks for less motion.
/// </summary>
/// <param name="Left">Where its middle is, in % of the screen's width.</param>
/// <param name="Every">Seconds for both images.</param>
/// <param name="Delay">Seconds into its rhythm, so sprites don't all switch together.</param>
/// <param name="Flip">Mirrored left to right, for variety.</param>
public sealed record ThemeSprite(ThemeImage Image, ThemeImage Twin, double Left, double Every = 1.6, double Delay = 0, bool Flip = false);

/// <summary>
/// A small animated sprite standing on a top corner of every card (#218), switching between its image and
/// <paramref name="Twin"/> like a <see cref="ThemeSprite"/>; every other card has it mirrored. Still under less motion.
/// </summary>
/// <param name="Right">On the top right corner; else the top left.</param>
/// <param name="Inset">From the corner's side, in art pixels.</param>
public sealed record ThemeCardSprite(ThemeImage Image, ThemeImage Twin, bool Right, int Inset = 6, double Every = 1.6);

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
    ThemeBox? Button = null, int Scale = 2, IReadOnlyList<ThemeShootingStar>? ShootingStars = null,
    IReadOnlyList<ThemeSprite>? Sprites = null, IReadOnlyList<ThemeCardSprite>? CardSprites = null)
{
    /// <summary>Every image of the theme: layers, boxes, shooting stars and sprites.</summary>
    public IEnumerable<ThemeImage> Images =>
        Layers.Select(l => l.Image)
            .Concat(new[] { Card?.Image, Button?.Image }.OfType<ThemeImage>())
            .Concat((ShootingStars ?? []).SelectMany(s => new[] { s.Image, s.Twin }))
            .Concat((Sprites ?? []).SelectMany(s => new[] { s.Image, s.Twin }))
            .Concat((CardSprites ?? []).SelectMany(s => new[] { s.Image, s.Twin }));
}
