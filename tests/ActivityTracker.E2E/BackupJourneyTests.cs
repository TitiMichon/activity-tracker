using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Backups on the web (#45, #128): Backup now downloads a file, Restore backup uploads it back.</summary>
[Collection(E2ECollection.Name)]
public class BackupJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Backup_now_downloads_a_file_that_restores_back()
    {
        var page = await app.NewPageAsync();

        // A new app has the Mood tracker: one tap logs it, so there is something to lose.
        await page.GetByTestId("tracker").Locator(".tracker-circle").ClickAsync();
        await page.GetByTestId("settings-link").ClickAsync();

        var status = page.GetByTestId("backup-status");
        await Expect(status).ToContainTextAsync("No backup yet");
        await Expect(status).ToHaveClassAsync("backup-old");

        var download = await page.RunAndWaitForDownloadAsync(() => page.GetByTestId("backup-now").ClickAsync());
        Assert.Matches(@"^activity-tracker-backup-\d{4}-\d{2}-\d{2}\.json$", download.SuggestedFilename);
        var file = Path.Combine(Path.GetTempPath(), $"e2e-{Guid.NewGuid():N}.json");
        await download.SaveAsAsync(file);

        await Expect(status).ToContainTextAsync("(today)");
        await Expect(status).Not.ToHaveClassAsync("backup-old");

        // The last backup is remembered across reloads.
        await page.ReloadAsync();
        await Expect(page.GetByTestId("backup-status")).ToContainTextAsync("(today)");

        // Resetting everything and restoring the file brings the entry back.
        var reset = page.GetByTestId("reset-data");
        await reset.GetByRole(AriaRole.Button, new() { Name = "Reset all data" }).ClickAsync();
        await reset.GetByRole(AriaRole.Button, new() { Name = "Really reset everything?" }).ClickAsync();
        await page.GetByTestId("settings-back").ClickAsync();
        await Expect(page.GetByTestId("tracker")).ToHaveCountAsync(0);

        await page.GetByTestId("settings-link").ClickAsync();
        await page.GetByTestId("import-file").SetInputFilesAsync(file);
        await Expect(page.GetByTestId("history-change").First).ToContainTextAsync("Backup restored");
        await page.GetByTestId("settings-back").ClickAsync();
        await Expect(page.GetByTestId("tracker")).ToHaveCountAsync(1);
        File.Delete(file);
    }
}