using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>The change history (#128) in the browser: the last changes are listed and undone in one tap.</summary>
[Collection(E2ECollection.Name)]
public class HistoryJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task A_change_is_undone_in_one_tap_and_the_undo_too()
    {
        var page = await app.NewPageAsync();
        await page.GetByTestId("day-add").ClickAsync();
        var input = page.GetByTestId("day-add-input");
        foreach (var task in new[] { "Buy milk", "Call mum" })
        {
            await input.FillAsync(task);
            await input.PressAsync("Enter");
        }

        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(2);

        await page.GetByTestId("settings-link").ClickAsync();
        var history = page.GetByTestId("history");
        await Expect(history.GetByTestId("history-change")).ToHaveCountAsync(2);
        await Expect(history.GetByTestId("history-change").First).ToContainTextAsync("Task added: Call mum");

        // Survives a reload: the history is in the browser storage, compressed.
        await page.ReloadAsync();
        await history.GetByTestId("history-change").First.GetByTestId("history-undo").ClickAsync();
        await Expect(history.GetByTestId("history-change").First).ToContainTextAsync("Undo");

        await page.GetByTestId("settings-back").ClickAsync();
        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(1);
        await Expect(page.GetByTestId("day-task")).ToContainTextAsync("Buy milk");

        await page.GetByTestId("settings-link").ClickAsync();
        await page.GetByTestId("history").GetByTestId("history-undo").First.ClickAsync();
        await page.GetByTestId("settings-back").ClickAsync();
        await Expect(page.GetByTestId("day-task")).ToHaveCountAsync(2);
    }
}