using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace ActivityTracker.Desktop;

/// <summary>
/// The Windows app's place in Windows (#324): opening with Windows (the user's Run key) and a shortcut on the desktop.
/// </summary>
public static class WindowsShortcuts
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Activity Tracker";

    private static string App => Path.Combine(AppContext.BaseDirectory, "ActivityTracker.Desktop.exe");

    public static bool StartsWithWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(Name) is string;
        }
    }

    public static void SetStartsWithWindows(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on)
        {
            key.SetValue(Name, $"\"{App}\"");
        }
        else
        {
            key.DeleteValue(Name, false);
        }
    }

    /// <summary>
    /// Made by Windows' own PowerShell: the desktop is a protected folder when Controlled Folder Access is on, and the
    /// app itself may not write there.
    /// </summary>
    public static async Task<bool> AddDesktopShortcutAsync()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var link = Path.Combine(desktop, Name + ".lnk");
        var script = $"""
            $s = (New-Object -ComObject WScript.Shell).CreateShortcut('{Quote(link)}')
            $s.TargetPath = '{Quote(App)}'
            $s.WorkingDirectory = '{Quote(AppContext.BaseDirectory)}'
            $s.IconLocation = '{Quote(App)},0'
            $s.Save()
            """;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        using var process = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand {encoded}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        });
        if (process is null)
        {
            return false;
        }

        await process.WaitForExitAsync();
        return File.Exists(link);
    }

    private static string Quote(string text) => text.Replace("'", "''");
}
