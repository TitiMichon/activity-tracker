using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Restore points (#44) in the browser: a checkpoint survives "Delete all data", and a restore can be undone.</summary>
[Collection(E2ECollection.Name)]
public class RestorePointJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Checkpoint_restores_deleted_data_and_the_restore_can_be_undone()
    {
        var page = await app.NewPageAsync();
        await page.GetByTestId("tracker").Locator(".tracker-circle").ClickAsync(); // one Mood entry
        await page.GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();
        var main = page.Locator("main");
        await Expect(main).ToContainTextAsync("1 entries");

        var card = page.GetByTestId("restore-points");
        await card.GetByTestId("checkpoint-name").FillAsync("Before cleanup");
        await card.GetByTestId("checkpoint-create").ClickAsync();
        await Expect(card.GetByTestId("restore-point")).ToContainTextAsync("Before cleanup");

        await page.GetByRole(AriaRole.Button, new() { Name = "Delete all data" }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Really delete everything?" }).ClickAsync();
        await Expect(main).ToContainTextAsync("0 entries");
        // The data just deleted is the checkpoint's: no second copy.
        await Expect(card.GetByTestId("restore-point")).ToHaveCountAsync(1);

        // Survives a reload: the points are in the browser storage, compressed.
        await page.ReloadAsync();
        var checkpoint = card.GetByTestId("restore-point").Filter(new() { HasText = "Before cleanup" });
        await checkpoint.GetByRole(AriaRole.Button, new() { Name = "Restore" }).ClickAsync();
        await checkpoint.GetByRole(AriaRole.Button, new() { Name = "Replace your data?" }).ClickAsync();
        await Expect(main).ToContainTextAsync("1 entries");

        await page.GetByRole(AriaRole.Button, new() { Name = "Undo" }).ClickAsync();
        await Expect(main).ToContainTextAsync("0 entries");
    }
}
