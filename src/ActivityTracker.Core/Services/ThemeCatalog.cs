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
        // Light wood planks (art/themes/woodland), a base for Titi's mushrooms and effects to come (#207).
        new("woodland", "Woodland", "woodland", [new(new("planks.png", 256, 384), Repeat: ThemeRepeat.Both)]),
    ]);

    public IReadOnlyList<Theme> All { get; } = themes;

    public Theme? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);
}
