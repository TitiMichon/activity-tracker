using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;

namespace ActivityTracker.Core.Gamification;

/// <summary>What the shop sells (#236), and its test commands.</summary>
public static class ShopItems
{
    /// <summary>A color preset: "My colors" is free.</summary>
    public const int PresetPrice = 10;

    /// <summary>A theme: its background, its boxes and its colors.</summary>
    public const int ThemePrice = 70;

    /// <summary>
    /// A prop (#262): a little character that lives on the app. Tino and Khadgar, Titi's cats, cost 10 gold during the
    /// beta so the testers can have them, for good; later they'll be a "buy me a coffee" thank-you, and generic cats
    /// will be for gold.
    /// </summary>
    public const int PropPrice = 10;

    // Before Props, which uses it.
    private static readonly IReadOnlyList<ThemeSprite> Grass =
    [
        Tuft(6, 1.5, 0), Tuft(14, 1.9, .6, flip: true), Tuft(22, 1.3, 1.1), Tuft(33, 1.7, .3, flip: true), Tuft(44, 1.4, .9),
        Tuft(52, 2, .2, flip: true), Tuft(63, 1.6, 1.3), Tuft(71, 1.4, .5, flip: true), Tuft(80, 1.8, .8), Tuft(88, 1.5, .1, flip: true),
        Tuft(95, 1.7, 1),
    ];

    private static ThemeSprite Tuft(double left, double every, double delay, bool flip = false) =>
        new(new("grass-1.png", 10, 9), new("grass-2.png", 10, 9), left, every, delay, flip);

    // The Mushroom theme's mushrooms, one color each (#276); before Props too.
    private static readonly IReadOnlyList<ThemeSprite> RedMushrooms =
    [
        Red(4, 1.4, 0), Red(13, 1.8, .7, flip: true), Red(24, 1.5, 1.1), Red(31, 1.9, .3, flip: true), Red(42, 1.3, .9),
        Red(53, 1.7, .2, flip: true), Red(61, 1.6, 1.2), Red(72, 1.4, .5, flip: true), Red(81, 2, .8), Red(92, 1.5, .1, flip: true),
    ];

    private static readonly IReadOnlyList<ThemeSprite> BrownMushrooms =
    [
        Brown(8, 1.6, .4), Brown(18, 1.3, 1, flip: true), Brown(28, 1.9, .1), Brown(37, 1.5, .8, flip: true), Brown(48, 1.7, .3),
        Brown(57, 1.4, 1.3, flip: true), Brown(67, 1.8, .6), Brown(76, 1.5, 0, flip: true), Brown(86, 1.6, .9), Brown(97, 1.3, .5, flip: true),
    ];

    private static ThemeSprite Red(double left, double every, double delay, bool flip = false) =>
        new(new("red-1.png", 11, 9), new("red-2.png", 11, 9), left, every, delay, flip);

    private static ThemeSprite Brown(double left, double every, double delay, bool flip = false) =>
        new(new("brown-1.png", 9, 9), new("brown-2.png", 9, 9), left, every, delay, flip);

    /// <summary>The props for sale (#262), each drawn from the front and from the side.</summary>
    public static IReadOnlyList<Prop> Props { get; } =
    [
        new("tino", "Tino"),
        new("khadgar", "Khadgar"),
        // Scenery (#274): Titi's grass, here and there on the tab bar, and the Mushroom theme's mushrooms, red or brown
        // (#276; "mushrooms" was both, it keeps its id for those who bought it).
        new("grass", "Grass", "img/props/grass", "grass-1.png", Grass),
        new("mushrooms", "Red mushrooms", "themes/mushroom", "red-1.png", RedMushrooms),
        new("brown-mushrooms", "Brown mushrooms", "themes/mushroom", "brown-1.png", BrownMushrooms),
    ];


    public static Prop? FindProp(string? id) => Props.FirstOrDefault(p => p.Id == id);

    /// <summary>The gold the <c>give me credit</c> command gives.</summary>
    public const int CreditGift = 1000;

    public static string Look(string presetId) => $"look:{presetId}";

    public static string Theme(string themeId) => $"theme:{themeId}";

    public static string PropItem(string propId) => $"prop:{propId}";

    /// <summary>Everything the shop has: presets, themes and props.</summary>
    public static IReadOnlyList<string> All(ThemeCatalog themes) =>
    [
        .. ColorPresets.All.Select(p => Look(p.Id)),
        .. themes.All.Select(t => Theme(t.Id)),
        .. Props.Select(p => PropItem(p.Id)),
    ];

    /// <summary>A test command, as a to-do checked (listed in docs/COMMANDS.md).</summary>
    public enum Command
    {
        /// <summary><c>give me credit</c> or <c>give me money</c>: 1000 gold more.</summary>
        GiveCredit,

        /// <summary><c>reset shop</c>: the extra gold and XP and everything bought taken back.</summary>
        ResetShop,

        /// <summary><c>level up</c>: the XP missing to reach the next level (#280).</summary>
        LevelUp,

        /// <summary><c>unlock everything</c>: every item of the shop, for free (#280).</summary>
        UnlockAll,

        /// <summary><c>new in shop</c>: every item of the shop new again, with its NEW! tags (#280).</summary>
        NewInShop,
    }

    /// <summary>The command a to-do's title is, whatever the case, spaces and final punctuation; null for none.</summary>
    public static Command? Match(string title)
    {
        var words = string.Join(' ', title.Trim().TrimEnd('.', '!', '?').Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        return words switch
        {
            "give me credit" or "give me credits" or "give me money" or "show me the money" => Command.GiveCredit,
            "reset shop" or "reset the shop" => Command.ResetShop,
            "level up" => Command.LevelUp,
            "unlock everything" or "unlock all" => Command.UnlockAll,
            "new in shop" or "new in the shop" => Command.NewInShop,
            _ => null,
        };
    }

    /// <summary>The gold spent.</summary>
    public static int Spent(ShopData? shop) => shop?.Bought.Sum(p => p.Price) ?? 0;
}

/// <summary>
/// A prop of the shop (#262). A character (a cat) sits on the app, its images <c>{Id}-front.png</c> and <c>-side.png</c>
/// in <paramref name="Folder"/>; scenery (#274) stands on the tab bar: its <paramref name="Bar"/> sprites, like a theme's.
/// </summary>
/// <param name="Folder">Where its images are, in the app's files.</param>
/// <param name="Picture">Its picture in the shop; the front image for a character.</param>
public sealed record Prop(string Id, string Name, string Folder = "img/props", string? Picture = null, IReadOnlyList<ThemeSprite>? Bar = null)
{
    /// <summary>Scenery on the tab bar, not a character.</summary>
    public bool IsScenery => Bar is { Count: > 0 };

    public string PictureFile => Picture ?? $"{Id}-front.png";
}
