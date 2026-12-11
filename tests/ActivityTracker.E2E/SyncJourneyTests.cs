using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace ActivityTracker.E2E;

/// <summary>
/// Sync (#214) between two browsers, like a phone and a computer: linked by a code, then each one's changes reach the
/// other. The data is really encrypted in the page (WebCrypto); the relay is played by the test, with the rules of
/// relay/src/mailbox.js, so the test needs no network.
/// </summary>
[Collection(E2ECollection.Name)]
public class SyncJourneyTests(AppFixture app)
{
    private readonly Dictionary<string, (long Version, string Data)> _boxes = [];

    [E2EFact]
    public async Task Two_devices_linked_by_a_code_share_their_changes()
    {
        var phone = await DeviceAsync();
        var pc = await DeviceAsync();

        await AddTaskAsync(phone, "Buy milk");
        await phone.GetByTestId("settings-link").ClickAsync();
        await phone.GetByTestId("sync-show").ClickAsync();
        var code = (await phone.GetByTestId("sync-code").TextContentAsync())!.Trim();
        Assert.StartsWith("ATS1-", code);
        Assert.DoesNotContain("Buy milk", string.Concat(_boxes.Values.Select(b => b.Data))); // encrypted

        await pc.GetByTestId("settings-link").ClickAsync();
        await pc.GetByTestId("sync-input").FillAsync(code);
        await pc.GetByTestId("sync-join").ClickAsync();
        await Expect(pc.GetByTestId("sync-preview")).ToContainTextAsync("1 to-dos");
        await pc.GetByTestId("sync-keep-theirs").ClickAsync();
        await Expect(pc.GetByTestId("sync-status")).ToContainTextAsync("Linked");
        await pc.GetByTestId("settings-back").ClickAsync();
        await Expect(pc.GetByTestId("day-task")).ToContainTextAsync("Buy milk");

        // A change on the computer reaches the phone.
        await AddTaskAsync(pc, "Call mum");
        await pc.GetByTestId("settings-link").ClickAsync();
        await pc.GetByTestId("sync-now").ClickAsync();
        await phone.GetByTestId("sync-done").ClickAsync();
        await phone.GetByTestId("sync-now").ClickAsync();
        await phone.GetByTestId("settings-back").ClickAsync();
        await Expect(phone.GetByTestId("day-task")).ToHaveCountAsync(2);
        await Expect(phone.GetByTestId("day-task").First).ToContainTextAsync("Call mum");
    }

    private static async Task AddTaskAsync(IPage page, string title)
    {
        await page.GetByTestId("day-add").ClickAsync();
        var input = page.GetByTestId("day-add-input");
        await input.FillAsync(title);
        await input.PressAsync("Enter");
        await Expect(page.GetByTestId("day-task").Filter(new() { HasText = title })).ToBeVisibleAsync();
    }

    private async Task<IPage> DeviceAsync()
    {
        var page = await app.NewPageAsync();
        await page.Context.RouteAsync("**/v1/rooms/**", RelayAsync);
        return page;
    }

    private async Task RelayAsync(IRoute route)
    {
        var request = route.Request;
        var headers = new Dictionary<string, string>
        {
            ["Access-Control-Allow-Origin"] = "*",
            ["Access-Control-Allow-Methods"] = "GET, PUT, DELETE, OPTIONS",
            ["Access-Control-Allow-Headers"] = "Authorization, Content-Type",
            ["Content-Type"] = "application/json",
        };
        var url = new Uri(request.Url);
        var room = url.AbsolutePath.Split('/').Last();
        string? body = null;
        var status = 200;
        lock (_boxes)
        {
            _boxes.TryGetValue(room, out var box);
            switch (request.Method)
            {
                case "OPTIONS":
                    status = 204;
                    break;
                case "GET" when box.Data is null:
                    (status, body) = (404, "{\"version\":0}");
                    break;
                case "GET" when url.Query.StartsWith("?after=", StringComparison.Ordinal) && long.Parse(url.Query[7..]) >= box.Version:
                    status = 204;
                    break;
                case "GET":
                    body = JsonSerializer.Serialize(new { version = box.Version, data = box.Data });
                    break;
                case "PUT":
                    var put = JsonNode.Parse(request.PostData!)!;
                    if (put["base"]!.GetValue<long>() != box.Version)
                    {
                        (status, body) = (409, JsonSerializer.Serialize(new { version = box.Version }));
                    }
                    else
                    {
                        _boxes[room] = (box.Version + 1, put["data"]!.GetValue<string>());
                        body = JsonSerializer.Serialize(new { version = box.Version + 1 });
                    }

                    break;
            }
        }

        await route.FulfillAsync(new() { Status = status, Headers = headers, Body = body });
    }
}
