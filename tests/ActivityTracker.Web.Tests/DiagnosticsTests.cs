using System.Net.Http;
using ActivityTracker.Core.Models;
using ActivityTracker.Core.Services;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using ActivityTracker.UI.Platform;
using ActivityTracker.UI.Services;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ActivityTracker.Web.Tests;

/// <summary>The diagnostic log (#88): what is written, its bounds, and Settings → Diagnostics.</summary>
public class DiagnosticsTests : WebTestBase
{
    private async Task<string> LogTextAsync() => await Diagnostics.ReadAsync() ?? "";

    [Fact]
    public async Task Entries_are_kept_in_their_own_storage_key_with_the_time_of_the_clock()
    {
        await Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", "Started v1.3.3");

        Assert.Equal([DiagnosticLog.StorageKey], LogStorage.Keys);
        Assert.Equal("2026-11-16T09:30:00.000Z INFO  [app] Started v1.3.3", await LogTextAsync());
        Assert.Equal(1, await Diagnostics.CountAsync());
    }

    [Fact]
    public async Task An_exception_adds_its_type_and_messages()
    {
        await Diagnostics.WriteAsync(DiagnosticLevel.Warning, "update", "Check failed", new HttpRequestException("Unable to resolve host", new IOException("no network")));

        Assert.EndsWith("[update] Check failed: HttpRequestException: Unable to resolve host → IOException: no network", await LogTextAsync());
    }

    [Fact]
    public async Task Clear_empties_the_log_and_tells_the_listeners()
    {
        var changes = 0;
        Diagnostics.Changed += () => changes++;
        await Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", "one");

        await Diagnostics.ClearAsync();

        Assert.Null(await Diagnostics.ReadAsync());
        Assert.Equal(0, await Diagnostics.CountAsync());
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task The_log_stays_within_its_bounds()
    {
        for (var i = 0; i < DiagnosticLogFormat.MaxEntries + 5; i++)
        {
            await Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", $"entry {i}");
        }

        Assert.Equal(DiagnosticLogFormat.MaxEntries, await Diagnostics.CountAsync());
        Assert.DoesNotContain("entry 4\n", await LogTextAsync());
    }

    [Fact]
    public async Task A_failing_storage_never_throws()
    {
        var log = new DiagnosticLog(new FailingStorage(), Time);

        await log.WriteAsync(DiagnosticLevel.Error, "app", "lost");
    }

    [Fact]
    public async Task The_log_is_not_in_the_data_or_its_exports()
    {
        Add(Check("Secret activity"));
        await Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", "Started");

        Assert.DoesNotContain("Started", Tracker.Export());
        Assert.DoesNotContain("Started", Store.Json);
    }

    [Fact]
    public async Task Each_release_host_says_what_it_answered()
    {
        var ok = new FakeReleaseSource();
        ok.Add("v1.3.3");
        var down = new FakeReleaseSource { Failure = new HttpRequestException("Unable to resolve host \"api.github.com\"") };

        await new LoggedReleaseSource(ok, "github.com", Diagnostics).GetReleasesAsync();
        await Assert.ThrowsAsync<HttpRequestException>(() => new LoggedReleaseSource(down, "api.github.com", Diagnostics).GetReleasesAsync());

        var text = await LogTextAsync();
        Assert.Contains("INFO  [update] github.com: 1 versions", text);
        Assert.Contains("WARN  [update] api.github.com: HttpRequestException: Unable to resolve host \"api.github.com\"", text);
    }

    [Fact]
    public async Task Update_checks_and_installs_are_logged()
    {
        Updater.IsSupported = true;
        Services.AddSingleton<IKeyValueStorage>(new MemoryKeyValueStorage());
        var updates = Services.GetRequiredService<UpdateService>();
        updates.CurrentVersion = "1.3.2";

        Releases.Failure = new HttpRequestException("Connection refused", new IOException("socket"));
        await updates.CheckAsync();
        Releases.Failure = null;
        Releases.Add("v1.3.3");
        await updates.CheckAsync();
        await updates.InstallAsync();
        Updater.Failure = new IOException("disk full");
        await updates.InstallAsync();

        var entries = DiagnosticLogFormat.Entries(await LogTextAsync());
        Assert.Contains(entries, e => e.Contains("WARN  [update] Check v1.3.2 failed: HttpRequestException: Connection refused → IOException: socket"));
        Assert.Contains(entries, e => e.Contains("INFO  [update] Check v1.3.2: v1.3.3 available"));
        Assert.Contains(entries, e => e.Contains("[update] Install v1.3.3: installer opened"));
        Assert.Contains(entries, e => e.Contains("ERROR [update] Install v1.3.3 failed: IOException: disk full"));
    }

    [Fact]
    public async Task Reminder_scheduling_is_logged_only_when_it_changes()
    {
        var reminders = new ReminderService(Tracker, new ToastService(), new BrowserNotificationPlatform(JSInterop.JSRuntime), new MemoryKeyValueStorage(), new BackgroundScheduler(), Time, Diagnostics);
        var guitar = Check("Guitar", Frequency.Daily);
        guitar.ReminderTime = new TimeOnly(18, 0);
        Add(guitar);

        await reminders.ScheduleAsync();
        await reminders.ScheduleAsync();

        var text = await LogTextAsync();
        Assert.Equal(1, await Diagnostics.CountAsync());
        Assert.Contains("[reminders] Next reminder check 2026-11-16 18:00 (local time)", text);
        Assert.DoesNotContain("Guitar", text);
    }

    [Fact]
    public async Task Framework_errors_are_written_to_the_log()
    {
        using var provider = new DiagnosticLoggerProvider(Services);
        var logger = provider.CreateLogger("Microsoft.AspNetCore.Components.WebAssembly.Rendering.WebAssemblyRenderer");

        logger.LogWarning("ignored");
        logger.LogCritical(new InvalidOperationException("render failed"), "Unhandled exception rendering component: render failed");

        await Task.Yield();
        var text = await LogTextAsync();
        Assert.Equal(1, await Diagnostics.CountAsync());
        Assert.Contains("ERROR [WebAssemblyRenderer] InvalidOperationException: render failed", text);
    }

    [Fact]
    public void A_page_error_is_caught_and_logged()
    {
        var cut = Render<LoggedErrorBoundary>(p => p
            .Add(b => b.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<Throwing>(0);
                builder.CloseComponent();
            }))
            .Add(b => b.ErrorContent, (RenderFragment<Exception>)(_ => builder => builder.AddMarkupContent(0, "<p class=\"caught\">caught</p>"))));

        cut.Find(".caught");
        cut.WaitForAssertion(() => Assert.Contains("ERROR [page] Unhandled exception on a page: InvalidOperationException: page broke", Sync(Diagnostics.ReadAsync())));
    }

    [Fact]
    public void Card_shows_how_many_entries_and_follows_new_ones()
    {
        Sync(Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", "Started"));
        var cut = Render<DiagnosticsCard>();
        cut.WaitForAssertion(() => Assert.Equal("1 entry in the log.", cut.Find("[data-testid=diagnostics-count]").TextContent));

        Sync(Diagnostics.WriteAsync(DiagnosticLevel.Warning, "update", "Check failed"));

        cut.WaitForAssertion(() => Assert.Equal("2 entries in the log.", cut.Find("[data-testid=diagnostics-count]").TextContent));
    }

    [Fact]
    public void Send_log_hands_a_text_file_with_the_header_and_no_personal_data()
    {
        Add(Check("Secret activity"));
        Sync(Diagnostics.WriteAsync(DiagnosticLevel.Warning, "update", "api.github.com: HttpRequestException: Unable to resolve host"));
        var cut = Render<DiagnosticsCard>();

        cut.Find("[data-testid=diagnostics-send]").Click();

        var call = JSInterop.VerifyInvoke("tracker.download");
        Assert.Equal("activity-tracker-log-2026-11-16.txt", call.Arguments[0]);
        Assert.Equal("text/plain", call.Arguments[2]);
        var report = (string)call.Arguments[1]!;
        Assert.StartsWith("Activity Tracker diagnostic log\nApp version: ", report);
        Assert.Contains("Platform: Android 14 (API 34)\n", report);
        Assert.Contains("Device: Google Pixel 8\n", report);
        Assert.Contains("Time zone: UTC (UTC+00:00)\n", report);
        Assert.DoesNotContain("Update channel", report);
        Assert.Contains("Entries: 1", report);
        Assert.EndsWith("WARN  [update] api.github.com: HttpRequestException: Unable to resolve host\n", report);
        Assert.DoesNotContain("Secret activity", report);
    }

    [Fact]
    public void Send_log_shows_an_error_when_sharing_fails()
    {
        Services.AddSingleton<IFileExporter>(new FailingExporter());
        var cut = Render<DiagnosticsCard>();

        cut.Find("[data-testid=diagnostics-send]").Click();

        Assert.Contains("could not be sent: no share sheet", cut.Find("[data-testid=diagnostics-error]").TextContent);
    }

    [Fact]
    public void When_sending_fails_the_log_can_be_copied_as_text()
    {
        Services.AddSingleton<IFileExporter>(new FailingExporter());
        var copy = JSInterop.Setup<bool>("tracker.copyText", _ => true).SetResult(true);
        Sync(Diagnostics.WriteAsync(DiagnosticLevel.Info, "sync", "Linked"));
        var cut = Render<DiagnosticsCard>();
        Assert.Empty(cut.FindAll("[data-testid=diagnostics-copy]"));

        cut.Find("[data-testid=diagnostics-send]").Click();
        cut.Find("[data-testid=diagnostics-copy]").Click();

        var text = (string)copy.Invocations.Single().Arguments[0]!;
        Assert.Contains("Linked", text);
        Assert.Contains(AppInfo.Version, text);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=diagnostics-error]")));
    }

    [Fact]
    public void Clear_log_empties_it()
    {
        Sync(Diagnostics.WriteAsync(DiagnosticLevel.Info, "app", "Started"));
        var cut = Render<DiagnosticsCard>();
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=diagnostics-clear]").HasAttribute("disabled")));

        cut.Find("[data-testid=diagnostics-clear]").Click();

        cut.WaitForAssertion(() => Assert.Equal("0 entries in the log.", cut.Find("[data-testid=diagnostics-count]").TextContent));
        Assert.True(cut.Find("[data-testid=diagnostics-clear]").HasAttribute("disabled"));
        Assert.Null(Sync(Diagnostics.ReadAsync()));
    }

    [Fact]
    public void Settings_has_the_diagnostics_card_and_logs_what_happens_to_the_data()
    {
        var cut = Render<SettingsPage>();
        Assert.NotNull(cut.Find("[data-testid=diagnostics]"));

        cut.Find("[data-testid=diagnostics-send]").Click(); // kept for bug reports (#88)
        cut.Find("[data-testid=backup-now]").Click();

        cut.WaitForAssertion(() => Assert.Contains("[backup] Backup downloaded / shared", Sync(Diagnostics.ReadAsync())));
    }

    private sealed class Throwing : ComponentBase
    {
        protected override void OnInitialized() => throw new InvalidOperationException("page broke");
    }

    private sealed class BackgroundScheduler : IReminderScheduler
    {
        public bool NotifiesInBackground => true;

        public Task ScheduleAsync(DateTime? at) => Task.CompletedTask;
    }

    private sealed class FailingExporter : IFileExporter
    {
        public Task ExportAsync(string fileName, string contentType, string content) => throw new IOException("no share sheet");
    }

    private sealed class FailingStorage : IKeyValueStorage
    {
        public Task<string?> GetAsync(string key) => throw new IOException("full");

        public Task SetAsync(string key, string value) => throw new IOException("full");

        public Task RemoveAsync(string key) => throw new IOException("full");
    }
}
