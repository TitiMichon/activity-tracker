using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The themes the app ships (#150), each with its images in wwwroot/themes/&lt;id&gt;. Titi draws them: a theme is added
/// here once its images are in.
/// </summary>
public sealed class ThemeCatalog(IReadOnlyList<Theme> themes)
{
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
        // Titi's wood (art/themes/Mushroom) repeated as drawn, its columns shifted in height, and Titi's mushrooms on the
        // tab bar, each switching between its two images at its own pace (#216).
        new("mushroom", "Mushroom", "woodland", [new(new("wood.png", 256, 64), Repeat: ThemeRepeat.Both)],
            Sprites:
            [
                Red(4, 1.4, 0), Brown(15, 1.9, .5), Red(27, 1.6, .9), Brown(41, 1.3, .2),
                Red(56, 1.8, .6), Brown(70, 1.5, 1.1), Red(83, 1.7, .3), Brown(95, 1.4, .8),
            ]),
    ]);

    public IReadOnlyList<Theme> All { get; } = themes;

    private static ThemeSprite Red(double left, double every, double delay) =>
        new(new("red-1.png", 11, 9), new("red-2.png", 11, 9), left, every, delay);

    private static ThemeSprite Brown(double left, double every, double delay) =>
        new(new("brown-1.png", 9, 9), new("brown-2.png", 9, 9), left, every, delay);

    public Theme? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);
}
