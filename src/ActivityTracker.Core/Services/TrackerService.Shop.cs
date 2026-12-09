using ActivityTracker.Core.Gamification;
using ActivityTracker.Core.Models;

namespace ActivityTracker.Core.Services;

/// <summary>
/// The shop (#236): color presets and themes bought with gold. What is in use counts as owned, so nobody loses the
/// look they had before the shop.
/// </summary>
public sealed partial class TrackerService
{
    /// <summary>Whether <paramref name="presetId"/> can be used: "My colors", bought, or in use.</summary>
    public bool OwnsLook(string? presetId) =>
        presetId is null || presetId == ColorPresets.MineId
        || (_data.Settings.Theme is null && _data.Settings.Look == presetId) || Bought(ShopItems.Look(presetId));

    /// <summary>Whether the theme <paramref name="themeId"/> can be used: bought, or in use.</summary>
    public bool OwnsTheme(string themeId) => _data.Settings.Theme == themeId || Bought(ShopItems.Theme(themeId));

    /// <summary>The shop's items that came since it was last opened (#269); none before the first note.</summary>
    public IReadOnlyList<string> NewInShop(IEnumerable<string> items) =>
        _data.Shop?.Seen is { } seen ? items.Except(seen).ToList() : [];

    /// <summary>
    /// Notes the shop's items as seen (#269): all of them when the shop opens; only the first time
    /// (<paramref name="firstTime"/>) when the app starts, so what is there already isn't new.
    /// </summary>
    public async Task SeeShopAsync(IReadOnlyCollection<string> items, bool firstTime = false)
    {
        var seen = _data.Shop?.Seen;
        if (firstTime ? seen is not null : seen is not null && seen.ToHashSet().SetEquals(items))
        {
            return;
        }

        (_data.Shop ??= new()).Seen = [.. items];
        await PersistAsync();
    }

    /// <summary>Whether the prop <paramref name="propId"/> was bought (#262).</summary>
    public bool OwnsProp(string propId) => Bought(ShopItems.PropItem(propId));

    /// <summary>The props shown on the app, in the shop's order (#262).</summary>
    public IReadOnlyList<Prop> ShownProps =>
        ShopItems.Props.Where(p => OwnsProp(p.Id) && _data.Shop!.Shown.Contains(p.Id)).ToList();

    /// <summary>Buys a prop and shows it; false without enough gold.</summary>
    /// <exception cref="ArgumentException">There is no such prop.</exception>
    public async Task<bool> BuyPropAsync(string propId)
    {
        if (ShopItems.FindProp(propId) is null)
        {
            throw new ArgumentException($"No prop named {propId}.", nameof(propId));
        }

        if (!OwnsProp(propId) && !Pay(ShopItems.PropItem(propId), ShopItems.PropPrice))
        {
            return false;
        }

        await ShowPropAsync(propId, true);
        return true;
    }

    /// <summary>Shows or hides a prop bought (#262).</summary>
    public async Task ShowPropAsync(string propId, bool shown)
    {
        if (!OwnsProp(propId))
        {
            return;
        }

        var list = _data.Shop!.Shown;
        list.Remove(propId);
        if (shown)
        {
            list.Add(propId);
        }

        await PersistAsync();
    }

    private bool Bought(string item) => _data.Shop?.Bought.Any(p => p.Id == item) == true;

    /// <summary>Buys a preset and uses it; false without enough gold.</summary>
    /// <exception cref="ArgumentException">There is no such preset.</exception>
    public async Task<bool> BuyLookAsync(string presetId)
    {
        if (ColorPresets.Find(presetId) is null)
        {
            throw new ArgumentException($"No color preset named {presetId}.", nameof(presetId));
        }

        if (!OwnsLook(presetId) && !Pay(ShopItems.Look(presetId), ShopItems.PresetPrice))
        {
            return false;
        }

        await ApplyLookAsync(presetId);
        return true;
    }

    /// <summary>Buys a theme and uses it; false without enough gold.</summary>
    public async Task<bool> BuyThemeAsync(Theme theme)
    {
        if (!OwnsTheme(theme.Id) && !Pay(ShopItems.Theme(theme.Id), ShopItems.ThemePrice))
        {
            return false;
        }

        await ApplyThemeAsync(theme);
        return true;
    }

    private bool Pay(string item, int price)
    {
        if (Progress().Gold < price)
        {
            return false;
        }

        (_data.Shop ??= new()).Bought.Add(new Purchase { Id = item, Price = price, At = Now });
        return true;
    }

    /// <summary>Runs a test command checked as a to-do (#236); the to-do goes away. False when the title is no command.</summary>
    private async Task<bool> RunCommandAsync(TaskItem task)
    {
        if (ShopItems.Match(task.Title) is not { } command)
        {
            return false;
        }

        _data.Tasks.Remove(task);
        switch (command)
        {
            case ShopItems.Command.GiveCredit:
                (_data.Shop ??= new()).Bonus += ShopItems.CreditGift;
                await PersistAsync();
                break;
            case ShopItems.Command.ResetShop:
                _data.Shop = null;
                if (_data.Settings.Theme is not null || _data.Settings.Look is { } look && look != ColorPresets.MineId)
                {
                    await ApplyAsync(null, null); // back to "My colors", to buy it all again
                }
                else
                {
                    await PersistAsync();
                }

                break;
            case ShopItems.Command.LevelUp:
                var progress = Progress();
                (_data.Shop ??= new()).BonusXp += progress.LevelNeeded - progress.LevelXp;
                await PersistAsync();
                break;
            case ShopItems.Command.UnlockAll:
                var shop = _data.Shop ??= new();
                foreach (var item in ShopItems.All(ThemeCatalog.Default).Where(i => !Bought(i)))
                {
                    shop.Bought.Add(new Purchase { Id = item, Price = 0, At = Now });
                }

                await PersistAsync();
                break;
            case ShopItems.Command.NewInShop:
                (_data.Shop ??= new()).Seen = [];
                await PersistAsync();
                break;
        }

        return true;
    }
}
