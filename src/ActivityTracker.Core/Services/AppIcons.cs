using System.Globalization;
using System.Text;

namespace ActivityTracker.Core.Services;

/// <summary>
/// A launcher icon (#165): the same logo on a background of one color or of a flag's stripes, top to bottom. Android
/// only: each one is an activity alias with its own adaptive icon (see the Android project's manifest and resources).
/// </summary>
/// <param name="Id">The resource and alias name on Android (lowercase letters): never change it.</param>
public sealed record AppIcon(string Id, string Name, string Family, IReadOnlyList<string> Stripes);

public static class AppIcons
{
    public const string Classic = "Colors";

    public const string Pride = "Pride";

    /// <summary>The icon of a fresh install: the app's indigo.</summary>
    public const string DefaultId = "indigo";

    public static IReadOnlyList<AppIcon> All { get; } =
    [
        new("indigo", "Indigo", Classic, ["#4F46E5"]),
        new("black", "Black", Classic, ["#18181B"]),
        new("red", "Red", Classic, ["#DC2626"]),
        new("orange", "Orange", Classic, ["#EA580C"]),
        new("green", "Green", Classic, ["#16A34A"]),
        new("teal", "Teal", Classic, ["#0D9488"]),
        new("blue", "Blue", Classic, ["#2563EB"]),
        new("pink", "Pink", Classic, ["#DB2777"]),
        new("rainbow", "Rainbow", Pride, ["#E40303", "#FF8C00", "#FFED00", "#008026", "#24408E", "#732982"]),
        new("trans", "Trans", Pride, ["#5BCEFA", "#F5A9B8", "#FFFFFF", "#F5A9B8", "#5BCEFA"]),
        new("bi", "Bi", Pride, ["#D60270", "#D60270", "#9B4F96", "#0038A8", "#0038A8"]),
        new("pan", "Pan", Pride, ["#FF218C", "#FFD800", "#21B1FF"]),
        new("ace", "Ace", Pride, ["#000000", "#A3A3A3", "#FFFFFF", "#800080"]),
        new("aro", "Aro", Pride, ["#3DA542", "#A7D379", "#FFFFFF", "#A9A9A9", "#000000"]),
        new("lesbian", "Lesbian", Pride, ["#D52D00", "#EF7627", "#FF9A56", "#FFFFFF", "#D162A4", "#B55690", "#A30262"]),
        new("nonbinary", "Non-binary", Pride, ["#FCF434", "#FFFFFF", "#9C59D1", "#2C2C2C"]),
    ];

    public static AppIcon? Find(string? id) => All.FirstOrDefault(i => i.Id == id);

    /// <summary>A CSS background drawing the icon's stripes, hard-edged, for the previews in Settings.</summary>
    public static string Background(AppIcon icon)
    {
        if (icon.Stripes.Count == 1)
        {
            return icon.Stripes[0];
        }

        var css = new StringBuilder("linear-gradient(to bottom");
        var step = 100.0 / icon.Stripes.Count;
        for (var i = 0; i < icon.Stripes.Count; i++)
        {
            css.Append(CultureInfo.InvariantCulture, $", {icon.Stripes[i]} {i * step:0.##}% {(i + 1) * step:0.##}%");
        }

        return css.Append(')').ToString();
    }
}
