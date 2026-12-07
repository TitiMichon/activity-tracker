using ActivityTracker.Core.Services;
using ActivityTracker.UI.Platform;
using Android.Content;
using Android.Content.PM;

namespace ActivityTracker.Mobile.Platform;

/// <summary>
/// The launcher icon (#165): each icon is an activity alias of the manifest (<c>AppIcon_&lt;id&gt;</c>); exactly one is
/// enabled. The new one is enabled before the others are turned off, so the app always has an icon.
/// </summary>
public sealed class AndroidAppIconSwitcher : IAppIconSwitcher
{
    private static Context Context => global::Android.App.Application.Context;

    public bool IsSupported => true;

    public string Current => AppIcons.All.FirstOrDefault(i => IsEnabled(i.Id))?.Id ?? AppIcons.DefaultId;

    public void Use(string id)
    {
        if (AppIcons.Find(id) is null)
        {
            throw new ArgumentException($"Unknown app icon {id}.", nameof(id));
        }

        Set(id, ComponentEnabledState.Enabled);
        foreach (var other in AppIcons.All.Where(i => i.Id != id))
        {
            Set(other.Id, ComponentEnabledState.Disabled);
        }
    }

    private static ComponentName Alias(string id) => new(Context, $"com.titimichon.activitytracker.AppIcon_{id}");

    private static bool IsEnabled(string id) => Context.PackageManager!.GetComponentEnabledSetting(Alias(id)) switch
    {
        ComponentEnabledState.Enabled => true,
        ComponentEnabledState.Default => id == AppIcons.DefaultId, // as the manifest says
        _ => false,
    };

    private static void Set(string id, ComponentEnabledState state) =>
        Context.PackageManager!.SetComponentEnabledSetting(Alias(id), state, ComponentEnableOption.DontKillApp);
}
