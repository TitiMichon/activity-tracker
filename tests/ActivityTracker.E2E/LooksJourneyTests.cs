using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Color presets (#148): the 🛍 of Today opens the looks; a tap repaints the app, and it stays after a reload.</summary>
[Collection(E2ECollection.Name)]
public class LooksJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task A_preset_repaints_the_app_and_my_colors_brings_it_back()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(360, 780);
        var background = () => page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor");
        var normal = await background();

        await page.GetByTestId("looks-link").ClickAsync();
        await page.GetByTestId("look-neon-green").ClickAsync();

        await Expect(page.GetByTestId("look-neon-green")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal("rgb(10, 10, 10)", await background());

        await page.ReloadAsync();
        await Expect(page.GetByTestId("look-neon-green")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal("rgb(10, 10, 10)", await background());

        await page.GetByTestId("look-mine").ClickAsync();
        await Expect(page.GetByTestId("look-mine")).ToHaveAttributeAsync("aria-pressed", "true");
        Assert.Equal(normal, await background());
    }
}
