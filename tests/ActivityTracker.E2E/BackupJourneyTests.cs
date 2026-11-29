using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Backups on the web (#45): Settings reminds to back up, one tap downloads a file that imports back.</summary>
[Collection(E2ECollection.Name)]
public class BackupJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Reminder_downloads_a_backup_that_imports_back()
    {
        var page = await app.NewPageAsync();

        // A new app has the Mood tracker: one tap logs it, so there is something to lose.
        await page.GetByTestId("tracker").Locator(".tracker-circle").ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();

        var reminder = page.GetByTestId("backup-reminder");
        await Expect(reminder).ToContainTextAsync("never backed up");

        var download = await page.RunAndWaitForDownloadAsync(() => reminder.GetByRole(AriaRole.Button, new() { Name = "Back up now" }).ClickAsync());
        Assert.Matches(@"^activity-tracker-backup-\d{4}-\d{2}-\d{2}\.json$", download.SuggestedFilename);
        var file = Path.Combine(Path.GetTempPath(), $"e2e-{Guid.NewGuid():N}.json");
        await download.SaveAsAsync(file);

        await Expect(reminder).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("backup-status")).ToContainTextAsync("(today)");

        // The last backup is remembered across reloads.
        await page.ReloadAsync();
        await Expect(page.GetByTestId("backup-status")).ToContainTextAsync("(today)");
        await Expect(page.GetByTestId("backup-reminder")).ToHaveCountAsync(0);

        // The file is a normal export: deleting everything and importing it brings the entry back.
        await page.GetByRole(AriaRole.Button, new() { Name = "Delete all data" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Really delete everything?" }).ClickAsync();
        await Expect(page.Locator("main")).ToContainTextAsync("0 entries");
        await page.GetByTestId("import-file").SetInputFilesAsync(file);
        await Expect(page.Locator("main")).ToContainTextAsync("1 entries");
        File.Delete(file);
    }
}
