using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Gamification;

/// <summary>What the shop sells (#236), and its test commands.</summary>
public static class ShopItems
{
    /// <summary>A color preset: "My colors" is free.</summary>
    public const int PresetPrice = 10;

    /// <summary>A theme: its background, its boxes and its colors.</summary>
    public const int ThemePrice = 70;

    /// <summary>The gold the <c>give me credit</c> command gives.</summary>
    public const int CreditGift = 1000;

    public static string Look(string presetId) => $"look:{presetId}";

    public static string Theme(string themeId) => $"theme:{themeId}";

    /// <summary>A test command, as a to-do checked.</summary>
    public enum Command
    {
        /// <summary><c>give me credit</c>: 1000 gold more.</summary>
        GiveCredit,

        /// <summary><c>reset shop</c>: the extra gold and everything bought taken back.</summary>
        ResetShop,
    }

    /// <summary>The command a to-do's title is, whatever the case, spaces and final punctuation; null for none.</summary>
    public static Command? Match(string title)
    {
        var words = string.Join(' ', title.Trim().TrimEnd('.', '!', '?').Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        return words switch
        {
            "give me credit" or "give me credits" => Command.GiveCredit,
            "reset shop" or "reset the shop" => Command.ResetShop,
            _ => null,
        };
    }

    /// <summary>The gold spent.</summary>
    public static int Spent(ShopData? shop) => shop?.Bought.Sum(p => p.Price) ?? 0;
}
