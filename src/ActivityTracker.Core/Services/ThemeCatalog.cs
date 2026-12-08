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
        ]),
        // A seamless leopard print: rosettes and spots on tan fur (#183).
        new("leopard", "Leopard", "leopard", [new(new("fur.png", 96, 96), Repeat: ThemeRepeat.Both)]),
    ]);

    public IReadOnlyList<Theme> All { get; } = themes;

    public Theme? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);
}
