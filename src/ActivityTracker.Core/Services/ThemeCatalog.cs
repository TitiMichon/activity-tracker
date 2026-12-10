using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The themes the app ships (#150), each with its images in wwwroot/themes/&lt;id&gt;. Titi draws them: a theme is added
/// here once its images are in.
/// </summary>
public sealed class ThemeCatalog(IReadOnlyList<Theme> themes)
{
    /// <summary>The Mushroom theme's forest on the tab bar (#216), also sold as a prop (#274). Before <see cref="Default"/>, which uses it.</summary>
    public static IReadOnlyList<ThemeSprite> MushroomForest { get; } =
    [
        Red(3, 1.4, 0), Pair(9, 1.8, .4, flip: true), Trio(18, 1.6, 1.1), Brown(25, 1.3, .7), Red(30, 1.9, .2, flip: true),
        Pair(38, 1.5, .9), Trio(49, 1.7, .3, flip: true), Red(56, 1.4, 1.2), Brown(61, 2, .5, flip: true),
        Pair(67, 1.6, 0), Trio(77, 1.9, .8), Red(85, 1.5, .4, flip: true), Pair(91, 1.3, 1), Brown(97, 1.8, .6),
    ];

    public static ThemeCatalog Default { get; } = new(
    [
        // Titi's three star tiles (art/themes/starry-night), mixed, turned and flipped into one sky; two layers of
        // sparkles on some of its stars blink in turn (#174).
        new("starry-night", "Starry night", "starry-night",
        [
            new(new("sky.png", 256, 384), Repeat: ThemeRepeat.Both),
            new(new("twinkle-a.png", 256, 384), Repeat: ThemeRepeat.Both, Blink: 0),
            new(new("twinkle-b.png", 256, 384), Repeat: ThemeRepeat.Both, Blink: 3),
        ],
        // Titi's shooting star (art/themes/starry-night/effects), twice, at its own pace each (#203).
        ShootingStars:
        [
            new(new("shooting-star.png", 66, 66), new("shooting-star-b.png", 66, 66), Every: 11, Delay: 3, Top: 4),
            new(new("shooting-star.png", 66, 66), new("shooting-star-b.png", 66, 66), Every: 17, Delay: 10, Top: 30),
        ]),
        // Titi's leopard tile (art/themes/Leopard), turned and mirrored at random into one fur (#203).
        new("leopard", "Leopard", "leopard", [new(new("fur.png", 256, 384), Repeat: ThemeRepeat.Both)]),
        // Titi's wood (art/themes/Mushroom) repeated as drawn, its columns shifted in height, and Titi's mushrooms (#216):
        // a small forest of them and of their clusters on the tab bar, and a cluster on the top corners of every card
        // (#218), each switching between its two images at its own pace.
        new("mushroom", "Mushroom", "woodland", [new(new("wood.png", 256, 64), Repeat: ThemeRepeat.Both)],
            Sprites: MushroomForest,
            CardSprites:
            [
                new(new("pair-1.png", 17, 9), new("pair-2.png", 17, 9), Right: false, Inset: 7, Every: 1.7),
                new(new("trio-1.png", 23, 9), new("trio-2.png", 23, 9), Right: true, Inset: 9, Every: 1.4),
            ]),
    ]);

    public IReadOnlyList<Theme> All { get; } = themes;


    /// <summary>One of Titi's red mushrooms, also sold as a prop (#276).</summary>
    internal static ThemeSprite Red(double left, double every, double delay, bool flip = false) =>
        new(new("red-1.png", 11, 9), new("red-2.png", 11, 9), left, every, delay, flip);

    /// <summary>One of Titi's brown mushrooms, also sold as a prop (#276).</summary>
    internal static ThemeSprite Brown(double left, double every, double delay, bool flip = false) =>
        new(new("brown-1.png", 9, 9), new("brown-2.png", 9, 9), left, every, delay, flip);

    private static ThemeSprite Pair(double left, double every, double delay, bool flip = false) =>
        new(new("pair-1.png", 17, 9), new("pair-2.png", 17, 9), left, every, delay, flip);

    private static ThemeSprite Trio(double left, double every, double delay, bool flip = false) =>
        new(new("trio-1.png", 23, 9), new("trio-2.png", 23, 9), left, every, delay, flip);

    public Theme? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);
}
