using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>The color presets of the Looks page (#148), and the CSS variables a preset gives the app.</summary>
public static class ColorPresets
{
    /// <summary>Item colors without a preset: the color picker's swatches, the first one new items get in turn.</summary>
    public static readonly IReadOnlyList<string> DefaultPalette =
    [
        "#ef4444", "#f97316", "#f59e0b", "#eab308", "#84cc16", "#22c55e",
        "#14b8a6", "#0ea5e9", "#3b82f6", "#4f46e5", "#8b5cf6", "#d946ef", "#ec4899", "#64748b",
    ];

    /// <summary>Items take the slots 0 to 5 in turn.</summary>
    public const int Slots = 6;

    /// <remarks>
    /// Forest, Sunset and Ocean have a tinted background, not a near-white one (#175). Short names, shown in one block on
    /// the Looks page (#199); the themes' own colors are there too, under plain names (Night, Savanna, Oak).
    /// </remarks>
    public static readonly IReadOnlyList<ColorPreset> All =
    [
        new("pastel-lavender", "Lavender", "Pastel", "#FBF7F4", "#FFFFFF", "#3D3550", "#9C82D1", "#FFFFFF", false,
            ["#FFD8B1", "#E0C3FC", "#FFC8DD", "#FFF1B5", "#C8E7D8", "#BDE0FE"]),
        new("pastel-mint", "Mint", "Pastel", "#F5FBF7", "#FFFFFF", "#2F4038", "#5BB592", "#FFFFFF", false,
            ["#B8E6CF", "#FFC6D3", "#D7F2E3", "#F9B8C8", "#C9E4DE", "#FADADD"]),
        new("pastel-sky", "Sky", "Pastel", "#F6F9FD", "#FFFFFF", "#2D3A4F", "#5F9FE3", "#FFFFFF", false,
            ["#BDE0FE", "#FFF3B0", "#A2D2FF", "#FDE68A", "#CFE8FF", "#FFE8A3"]),
        new("neon-green", "Acid", "Neon", "#0A0A0A", "#161616", "#EDEDED", "#39FF14", "#0A0A0A", true,
            ["#39FF14", "#00F5D4", "#B8FF00", "#00FF85", "#7CFFCB", "#E6FF00"], 0.3),
        new("neon-blue", "Electric", "Neon", "#05060F", "#0F1226", "#E6F0FF", "#00B3FF", "#05060F", true,
            ["#00B3FF", "#3D5AFE", "#00E5FF", "#7C4DFF", "#18FFFF", "#2979FF"], 0.3),
        new("neon-red", "Cherry", "Neon", "#FFFFFF", "#FFF3F4", "#1A1A1A", "#FF1744", "#FFFFFF", false,
            ["#FF1744", "#FF6E40", "#FF0055", "#FF4081", "#D50000", "#FF8A80"], 0.3),
        new("neon-pink", "Synthwave", "Neon", "#12001F", "#1F0936", "#FCE7FF", "#FF2EC4", "#12001F", true,
            ["#FF2EC4", "#B026FF", "#FF6AD5", "#8C1EFF", "#F72585", "#C77DFF"], 0.3),
        new("mono-bw", "Ink", "Classic", "#FFFFFF", "#F3F3F3", "#111111", "#111111", "#FFFFFF", false,
            ["#111111", "#3A3A3A", "#5E5E5E", "#8A8A8A", "#B5B5B5", "#DADADA"], 0.3),
        new("mono-gold", "Gold", "Classic", "#0D0D0D", "#1A1A1A", "#F5E6C4", "#D4AF37", "#0D0D0D", true,
            ["#D4AF37", "#E6C76A", "#B8860B", "#F0D78C", "#C9A227", "#A67C00"], 0.3),
        new("starry-night", "Night", "Elements", "#0B1A3A", "#15274F", "#FFF6D5", "#FFD66B", "#0B1A3A", true,
            ["#FFD66B", "#8FB3FF", "#F2E8C9", "#6C8CD5", "#FFB347", "#B8C7FF"], 0.3),
        new("forest", "Forest", "Elements", "#DCE5CF", "#F4F2E6", "#2E3B2C", "#6B8F47", "#FFFFFF", false,
            ["#6B8F47", "#C9A66B", "#8A9A5B", "#B5651D", "#A3B18A", "#DDA15E"], 0.35),
        new("sunset", "Sunset", "Elements", "#FBDFCB", "#FFF5EC", "#3A2A2A", "#F2643A", "#FFFFFF", false,
            ["#FF7B54", "#FFB26B", "#FFD56F", "#E85D75", "#C8406A", "#939B62"], 0.35),
        new("ocean", "Ocean", "Elements", "#D2EBE9", "#F2FAF9", "#173B45", "#1F8A8A", "#FFFFFF", false,
            ["#1F8A8A", "#64C4C0", "#F2D7A7", "#2D6E7E", "#9ED9D4", "#E8B17A"], 0.35),
        new("leopard", "Savanna", "Elements", "#E2B670", "#FFF6E6", "#3B2414", "#9A4E17", "#FFFFFF", false,
            ["#C8802F", "#6B4226", "#E0A84B", "#9A4E17", "#B8946A", "#D9673A"], 0.35),
        new("woodland", "Oak", "Elements", "#EBCDA3", "#FFF9EF", "#3E2A1A", "#B8402A", "#FFFFFF", false,
            ["#C8452F", "#6E8B3D", "#8B5A2B", "#D9A441", "#4F7942", "#B5651D"], 0.35),
    ];

    public static ColorPreset? Find(string? id) => id is null ? null : All.FirstOrDefault(p => p.Id == id);

    /// <summary>The id of "My colors" with colors of your own (#225).</summary>
    public const string MineId = "mine";

    /// <summary>
    /// Your own colors as a preset (#225). Whether the app is dark, and the text on the accent, follow from the colors
    /// picked, so there are fewer of them to pick.
    /// </summary>
    public static ColorPreset Mine(MyColors colors)
    {
        var palette = Enumerable.Range(0, Slots)
            .Select(i => i < colors.Palette.Count && EntryAppearance.IsHexColor(colors.Palette[i]) ? colors.Palette[i] : new MyColors().Palette[i])
            .ToList();
        var dark = ColorMath.FromHex(colors.Background).Lightness < .5;
        var onAccent = ColorMath.FromHex(colors.Accent).Lightness > .62 ? "#111111" : "#ffffff";
        return new(MineId, "My colors", "", colors.Background, colors.Surface, colors.Text, colors.Accent, onAccent, dark, palette, dark ? 0.3 : 1);
    }

    /// <summary>The color of an item in <paramref name="slot"/> under <paramref name="preset"/>.</summary>
    public static string ItemColor(ColorPreset preset, int slot) => preset.Palette[Math.Abs(slot) % preset.Palette.Count];

    /// <summary>The card color of a list in <paramref name="slot"/>: the item color, or a tint of the cards' color.</summary>
    public static string ListColor(ColorPreset preset, int slot) =>
        preset.ListTint >= 1 ? ItemColor(preset, slot) : ColorMath.Mix(preset.Surface, ItemColor(preset, slot), preset.ListTint);

    /// <summary>
    /// The app's CSS variables under <paramref name="preset"/> (see app.css): its own colors, and the in-between ones
    /// (second surface, muted text, borders, empty heatmap cells, switches) mixed from them.
    /// </summary>
    public static IReadOnlyDictionary<string, string> CssVariables(ColorPreset preset) => new Dictionary<string, string>
    {
        ["color-scheme"] = preset.Dark ? "dark" : "light",
        ["--bg"] = preset.Background,
        ["--surface"] = preset.Surface,
        ["--surface-2"] = ColorMath.Mix(preset.Surface, preset.Text, 0.06),
        ["--text"] = preset.Text,
        ["--muted"] = ColorMath.Mix(preset.Text, preset.Background, 0.42),
        ["--border"] = ColorMath.Mix(preset.Surface, preset.Text, 0.13),
        ["--accent"] = preset.Accent,
        ["--accent-text"] = preset.AccentText,
        ["--danger"] = preset.Dark ? "#f87171" : "#dc2626",
        ["--warning"] = preset.Dark ? "#fb923c" : "#c2410c",
        ["--heat-empty"] = ColorMath.Mix(preset.Background, preset.Text, 0.08),
        ["--switch-off"] = ColorMath.Mix(preset.Surface, preset.Text, 0.25),
        ["--tint-max"] = preset.Dark ? "30%" : "26%",
        ["--shadow"] = preset.Dark ? "none" : "0 1px 2px rgb(0 0 0 / 5%), 0 2px 8px rgb(0 0 0 / 4%)",
        ["--nav-tint"] = NavTint(preset.Accent),
    };

    /// <summary>
    /// A CSS filter that tints the grey pixel-art tab icons with the accent's hue (#218): yellow stars under Night,
    /// green under Forest. Sepia first gives the greys a hue (about 38°), turned to the accent's and saturated like it.
    /// None for a grey accent (Ink), which would only turn them brown.
    /// </summary>
    public static string NavTint(string accent)
    {
        var color = ColorMath.FromHex(accent);
        if (color.Saturation < .2)
        {
            return "none";
        }

        var turn = (int)Math.Round((color.Hue - 38 + 540) % 360 - 180);
        return FormattableString.Invariant($"sepia(1) hue-rotate({turn}deg) saturate({1.4 + 2 * color.Saturation:0.##})");
    }
}
