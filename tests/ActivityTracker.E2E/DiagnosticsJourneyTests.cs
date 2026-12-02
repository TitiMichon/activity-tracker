using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>Diagnostic log on the web (#88): Send log downloads a text file with the header and no personal data.</summary>
[Collection(E2ECollection.Name)]
public class DiagnosticsJourneyTests(AppFixture app)
{
    [E2EFact]
    public async Task Send_log_downloads_the_log_with_its_header_and_clear_empties_it()
    {
        var page = await app.NewPageAsync();
        await page.SetViewportSizeAsync(320, 780);

        // A new app has the Mood tracker: one tap logs it. Its name must not reach the log.
        await page.GetByTestId("tracker").Locator(".tracker-circle").ClickAsync();
        await page.GetByTestId("settings-link").ClickAsync();

        var card = page.GetByTestId("diagnostics");
        await Expect(card.GetByTestId("diagnostics-count")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^[1-9]\d* entr(y|ies) in the log\.$"));

        var download = await page.RunAndWaitForDownloadAsync(() => card.GetByRole(AriaRole.Button, new() { Name = "Send log" }).ClickAsync());
        Assert.Matches(@"^activity-tracker-log-\d{4}-\d{2}-\d{2}\.txt$", download.SuggestedFilename);
        var file = Path.Combine(Path.GetTempPath(), $"e2e-{Guid.NewGuid():N}.txt");
        await download.SaveAsAsync(file);
        var text = await File.ReadAllTextAsync(file);
        File.Delete(file);

        Assert.StartsWith("Activity Tracker diagnostic log\nApp version: ", text);
        Assert.Contains("\nPlatform: Web: Mozilla/5.0", text);
        Assert.Contains("\nTime zone: ", text);
        Assert.Contains("\nUpdate channel: none (the web app updates itself)\n", text);
        Assert.Contains("[app] Started v", text);
        Assert.DoesNotContain("Mood", text);

        // Large or wide fonts must not make Settings scroll sideways on a small phone, reminder choices shown.
        await page.GetByTestId("tracker-reminders").CheckAsync();
        await Expect(page.GetByTestId("reminder-hour")).ToBeVisibleAsync();
        await page.AddStyleTagAsync(new() { Content = "* { font-family: Verdana, 'DejaVu Sans', sans-serif !important; }" });
        var wide = await page.EvaluateAsync<string[]>(@"() => {
            const w = document.documentElement.clientWidth;
            return [...document.querySelectorAll('body *')]
                .filter(e => e.getBoundingClientRect().right > w + 0.5)
                .map(e => e.tagName.toLowerCase() + (e.className ? '.' + String(e.className).trim().replace(/\s+/g, '.') : '') + ' ' + Math.round(e.getBoundingClientRect().right) + 'px');
        }");
        Assert.True(wide.Length == 0, "Wider than the phone: " + string.Join(", ", wide));

        await card.GetByRole(AriaRole.Button, new() { Name = "Clear log" }).ClickAsync();
        await Expect(card.GetByTestId("diagnostics-count")).ToHaveTextAsync("0 entries in the log.");

        // The log is kept across reloads: opening the app again adds its start.
        await page.ReloadAsync();
        await Expect(page.GetByTestId("diagnostics").GetByTestId("diagnostics-count")).ToHaveTextAsync("1 entry in the log.");
    }
}
