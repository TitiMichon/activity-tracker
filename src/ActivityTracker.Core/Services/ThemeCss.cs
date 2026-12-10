using System.Globalization;
using System.Text;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The CSS of a theme (#150): its layers as backgrounds, scaled by whole numbers without smoothing, and its cards and
/// buttons as border images (9-slices).
/// </summary>
public static class ThemeCss
{
    /// <summary>The folder of a theme's images, as the app serves them.</summary>
    public static string Folder(Theme theme) => $"_content/ActivityTracker.UI/themes/{theme.Id}/";

    public static string Url(Theme theme, ThemeImage image) => $"url('{Folder(theme)}{image.File}')";

    /// <summary>The inline style of one layer.</summary>
    public static string Layer(Theme theme, ThemeLayer layer)
    {
        var s = theme.Scale;
        var style = string.Join(";",
            $"background-image:{Url(theme, layer.Image)}",
            $"background-size:{Px(layer.Image.Width * s)} {Px(layer.Image.Height * s)}",
            $"background-repeat:{Repeat(layer.Repeat)}",
            $"background-position:{Position(layer.Anchor, layer.X * s, layer.Y * s)}");
        return layer.Blink is { } delay
            ? style + FormattableString.Invariant($";opacity:0;animation:theme-blink {BlinkSeconds}s {delay:0.##}s infinite")
            : style;
    }

    /// <summary>How long one blink takes, flash included (see theme-blink in app.css).</summary>
    public const int BlinkSeconds = 6;

    /// <summary>
    /// The inline style of a shooting star (#203): its size, where it comes in and its pass (theme-shoot in app.css: the
    /// pass takes the first <see cref="ShootPart"/> of each period).
    /// </summary>
    public static string ShootingStar(Theme theme, ThemeShootingStar star) => FormattableString.Invariant(
        $"width:{star.Image.Width * theme.Scale}px;height:{star.Image.Height * theme.Scale}px;top:{star.Top}%;animation:theme-shoot {star.Every:0.##}s linear {star.Delay:0.##}s infinite");

    /// <summary>The share of a shooting star's period its pass takes (see theme-shoot in app.css).</summary>
    public const double ShootPart = .14;

    /// <summary>
    /// The inline style of a sprite on the tab bar (#216): its place, size and rhythm (theme-sprite in app.css).
    /// </summary>
    public static string StandingSprite(Theme theme, ThemeSprite sprite) => StandingSprite(sprite, theme.Scale);

    /// <summary>The same for a sprite drawn <paramref name="scale"/> times bigger: a prop's (#274).</summary>
    public static string StandingSprite(ThemeSprite sprite, int scale) => FormattableString.Invariant(
        $"left:{sprite.Left:0.##}%;width:{sprite.Image.Width * scale}px;height:{sprite.Image.Height * scale}px;--every:{sprite.Every:0.##}s;--delay:{(sprite.Delay == 0 ? 0 : -sprite.Delay):0.##}s{(sprite.Flip ? ";--flip:-1" : "")}");

    /// <summary>One of the two images of a shooting star or a sprite, filling it.</summary>
    public static string Sprite(Theme theme, ThemeImage image) => $"background-image:{Url(theme, image)}";

    /// <summary>
    /// How much of the cards' color hides the theme behind them, and the blur through them (#227, Titi's pick on the
    /// preview page): a little of the background shows, without getting in the way.
    /// </summary>
    public const int CardOpacity = 90;

    public const int CardBlur = 1;

    /// <summary>
    /// The rules for the cards and buttons, and the sprites on the cards. Cards the theme doesn't draw let a little of
    /// it through (#227).
    /// </summary>
    /// <summary>
    /// The cards that hold their pseudo-elements: not the windows, which are cards too but stay fixed over the page
    /// (#241: the day panel opened at the end of the page).
    /// </summary>
    private const string Placed = ".app .card:not(.modal,.day-panel,.shop-offer,.gold-recap)"; // not the floating ones (#299)

    public static string Boxes(Theme theme)
    {
        var css = new StringBuilder();
        var see = $"color-mix(in srgb,var(--surface) {CardOpacity}%,transparent)";
        if (theme.Card is null && (theme.CardSprites ?? []).Count == 0)
        {
            // The blur on a layer under the card, not on the card: a filter there would trap the windows it opens.
            css.Append($"{Placed}{{position:relative}}.app .card{{background:transparent}}")
                .Append($".app .card::before{{content:\"\";position:absolute;inset:-1px;z-index:-1;border-radius:inherit;pointer-events:none;background:{see};")
                .Append($"-webkit-backdrop-filter:blur({CardBlur}px);backdrop-filter:blur({CardBlur}px)}}");
        }
        else if (theme.Card is null)
        {
            css.Append($".app .card{{background-color:{see}}}"); // its pseudo-elements carry sprites: no blur
        }

        var sprites = theme.CardSprites ?? [];
        if (sprites.Count > 0)
        {
            css.Append($"{Placed}{{position:relative}}");
        }

        for (var i = 0; i < Math.Min(2, sprites.Count); i++)
        {
            // One sprite per pseudo-element: two at most. It stands on the card's top edge, and switches images.
            var s = sprites[i];
            var name = $"theme-card-{i}";
            var part = i == 0 ? "before" : "after";
            var width = Px(s.Image.Width * theme.Scale);
            css.Append(FormattableString.Invariant(
                $".app .card::{part}{{content:\"\";position:absolute;bottom:100%;{(s.Right ? "right" : "left")}:{Px(s.Inset * theme.Scale)};width:{width};height:{Px(s.Image.Height * theme.Scale)};"))
                .Append($"background:{Url(theme, s.Image)} 0 0/100% 100%;image-rendering:pixelated;pointer-events:none;")
                .Append(FormattableString.Invariant($"animation:{name} {s.Every:0.##}s steps(1,end) infinite}}"))
                .Append($".app .card:nth-child(even)::{part}{{transform:scaleX(-1)}}")
                .Append($"@keyframes {name}{{0%{{background-image:{Url(theme, s.Image)}}}50%{{background-image:{Url(theme, s.Twin)}}}}}");
        }

        if (theme.Card is { } card)
        {
            css.Append(".app .card{").Append(Box(theme, card)).Append('}');
        }

        if (theme.Button is { } button)
        {
            css.Append(".app .btn{").Append(Box(theme, button)).Append('}');
        }

        return css.ToString();
    }

    private static string Box(Theme theme, ThemeBox box)
    {
        var edge = Px(box.Slice * theme.Scale);
        return $"border-style:solid;border-width:{edge};border-image:{Url(theme, box.Image)} {box.Slice} fill / {edge} repeat;"
            + "background:transparent;box-shadow:none;border-radius:0;image-rendering:pixelated";
    }

    private static string Repeat(ThemeRepeat repeat) => repeat switch
    {
        ThemeRepeat.Both => "repeat",
        ThemeRepeat.X => "repeat-x",
        ThemeRepeat.Y => "repeat-y",
        _ => "no-repeat",
    };

    /// <summary>A CSS position counted from the anchor's edges, e.g. "right 24px top 40px".</summary>
    private static string Position(ThemeAnchor anchor, int x, int y)
    {
        var horizontal = anchor switch
        {
            ThemeAnchor.TopLeft or ThemeAnchor.Left or ThemeAnchor.BottomLeft => $"left {Px(x)}",
            ThemeAnchor.TopRight or ThemeAnchor.Right or ThemeAnchor.BottomRight => $"right {Px(x)}",
            _ => $"center",
        };
        var vertical = anchor switch
        {
            ThemeAnchor.TopLeft or ThemeAnchor.Top or ThemeAnchor.TopRight => $"top {Px(y)}",
            ThemeAnchor.BottomLeft or ThemeAnchor.Bottom or ThemeAnchor.BottomRight => $"bottom {Px(y)}",
            _ => "center",
        };
        return $"{horizontal} {vertical}";
    }

    private static string Px(int value) => value.ToString(CultureInfo.InvariantCulture) + "px";
}
