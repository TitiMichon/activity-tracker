using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The themes the app ships (#150), each with its images in wwwroot/themes/&lt;id&gt;. Titi draws them: a theme is added
/// here once its images are in.
/// </summary>
public sealed class ThemeCatalog(IReadOnlyList<Theme> themes)
{
    public static ThemeCatalog Default { get; } = new([]);

    public IReadOnlyList<Theme> All { get; } = themes;

    public Theme? Find(string? id) => id is null ? null : All.FirstOrDefault(t => t.Id == id);
}
