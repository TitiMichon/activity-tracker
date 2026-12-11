using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

public class TodayViewTests : WebTestBase
{
    [Fact]
    public void Title_is_the_short_date()
    {
        var title = Render<Home>().Find("[data-testid=today-title]");

        Assert.Equal("16 Nov", title.TextContent);
        Assert.Equal("Monday 16 November 2026", title.GetAttribute("title"));
    }

    [Fact]
    public void Typing_a_task_and_pressing_enter_puts_it_in_today()
    {
        var cut = RenderToday();
        Assert.Empty(cut.FindAll("[data-testid=day-add-input]")); // behind the little +

        cut.Find("[data-testid=day-add]").Click();
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(cut.Find("[data-testid=day-add-input]")); // the keyboard opens (#257)
        cut.Find("[data-testid=day-add-input]").Input("  Groceries ");
        cut.Find("form.todo-add").Submit();

        var task = Assert.Single(Tracker.Tasks);
        Assert.Equal("Groceries", task.Title);
        Assert.Equal(TodoList.TodayId, task.ListId);
        cut.WaitForAssertion(() => Assert.Contains("Groceries", cut.Find("[data-testid=day-task]").TextContent));
        Assert.Equal("", cut.Find("[data-testid=day-add-input]").GetAttribute("value"));
    }

    [Fact]
    public void Blank_tasks_cannot_be_added()
    {
        var cut = RenderToday();
        cut.Find("[data-testid=day-add]").Click();

        cut.Find("[data-testid=day-add-input]").Input("   ");

        Assert.True(cut.Find("form.todo-add button[type=submit]").HasAttribute("disabled"));
        cut.Find("form.todo-add").Submit();
        Assert.Empty(Tracker.Tasks);
    }

    [Fact]
    public void To_dos_and_planned_activities_are_in_two_cards_open_first()
    {
        var stretch = Add(Check("Stretch", Frequency.Daily));
        Add(Check("Unplanned"));
        var done = Sync(Tracker.AddTaskAsync("Call the bank", TodoList.TodayId));
        Sync(Tracker.SetTaskDoneAsync(done.Id, true));
        Sync(Tracker.AddTaskAsync("Get a present", TodoList.TodayId));
        Sync(Tracker.AddTaskAsync("Repair the car")); // backlog

        var cut = RenderToday();

        // the item checked before Today opened is not shown, but still counted (#177)
        var todo = Assert.Single(cut.FindAll("[data-testid=day-todo] .todo-list > li")).TextContent;
        Assert.Contains("Get a present", todo);
        Assert.Equal("1 / 2", cut.Find("[data-testid=day-summary]").TextContent);
        Assert.Equal(stretch.Name, Assert.Single(cut.FindAll("[data-testid=day-list] .day-activity-name")).TextContent);
        Assert.Equal("0 / 1 done", cut.Find("[data-testid=activities-summary]").TextContent);
    }

    [Fact]
    public void Overdue_and_later_dates_are_tagged()
    {
        Sync(Tracker.AddTaskAsync("Window", TodoList.TodayId, dueDate: Today.AddDays(5)));
        Sync(Tracker.AddTaskAsync("Pay the rent", dueDate: Today.AddDays(-2)));

        var cut = RenderToday();

        var rows = cut.FindAll("[data-testid=day-task]");
        Assert.Contains("overdue", rows[0].ClassName);
        Assert.Equal("overdue, was due Sat 14 Nov", rows[0].QuerySelector("[data-testid=task-tag]")!.TextContent);
        Assert.Equal("due Sat 21 Nov", rows[1].QuerySelector("[data-testid=task-tag]")!.TextContent);
    }

    [Fact]
    public void Ticking_a_task_marks_it_done_and_moves_it_down()
    {
        var first = Sync(Tracker.AddTaskAsync("First", TodoList.TodayId));
        Sync(Tracker.AddTaskAsync("Second", TodoList.TodayId));
        var cut = RenderToday();

        cut.Find("[aria-label='Done: First']").Change(true);

        Assert.True(Tracker.GetTask(first.Id)!.IsDone);
        cut.WaitForAssertion(() =>
        {
            var rows = cut.FindAll("[data-testid=day-task]");
            Assert.Contains("Second", rows[0].TextContent);
            Assert.Contains("done", rows[1].ClassName);
        });
    }

    [Fact]
    public void On_Today_an_item_opens_no_editor_and_a_checked_one_goes_next_time()
    {
        Sync(Tracker.AddTaskAsync("Groceries", TodoList.TodayId));
        var cut = RenderToday();

        Assert.Equal("SPAN", cut.Find("[data-testid=day-task] .todo-title").TagName); // not a button: no editor here (#177)
        cut.Find("[aria-label='Done: Groceries']").Change(true);
        cut.WaitForAssertion(() => Assert.Contains("done", cut.Find("[data-testid=day-task]").ClassName)); // can still be unchecked

        Assert.Empty(RenderToday().FindAll("[data-testid=day-task]")); // gone when Today opens again
        Assert.Single(RenderList(TodoList.TodayId).FindAll("[data-testid=list-item]")); // the Todo tab still has it
    }

    [Fact]
    public void Tapping_an_item_in_its_list_renames_it()
    {
        var task = Sync(Tracker.AddTaskAsync("Grocries", TodoList.TodayId));
        var cut = RenderList(TodoList.TodayId);

        cut.Find("[data-testid=list-item] .todo-title").Click();
        Assert.Equal("true", cut.Find("[data-testid=list-item] .todo-title").GetAttribute("aria-expanded"));
        cut.Find("[data-testid=task-edit] input").Input("Groceries");
        cut.Find("[data-testid=task-edit]").Submit();

        Assert.Equal("Groceries", Tracker.GetTask(task.Id)!.Title);
        Assert.Empty(cut.FindAll("[data-testid=task-edit]"));
    }

    [Fact]
    public void Deleting_a_task_can_be_undone()
    {
        var task = Sync(Tracker.AddTaskAsync("Get a present", TodoList.TodayId));
        var toast = Render<ToastHost>();
        var cut = RenderList(TodoList.TodayId);

        cut.Find("[data-testid=list-item] .todo-title").Click();
        cut.Find("[data-testid=task-delete]").Click();
        Assert.Empty(Tracker.Tasks);

        toast.WaitForAssertion(() => Assert.Contains("“Get a present” deleted", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Equal(task.Id, Assert.Single(Tracker.Tasks).Id);
    }

    [Fact]
    public void Ticking_a_check_activity_logs_it_and_unticking_removes_the_entry_with_undo()
    {
        var stretch = Add(Check("Stretch", Frequency.Daily));
        var toast = Render<ToastHost>();
        var cut = RenderToday();

        cut.Find("[aria-label='Log Stretch']").Click();
        var entry = Assert.Single(Tracker.Entries);
        Assert.Equal(stretch.Id, entry.ActivityId);
        cut.WaitForAssertion(() => Assert.Contains("done", cut.Find("[data-testid=day-activity]").ClassName));

        cut.Find("[aria-label='Untick Stretch']").Click();
        Assert.Empty(Tracker.Entries);

        toast.WaitForAssertion(() => Assert.Contains("Stretch unticked", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Equal(entry.Id, Assert.Single(Tracker.Entries).Id);
    }

    [Fact]
    public void Several_times_a_day_counts_each_tap()
    {
        var water = Check("Water", Frequency.Daily);
        water.Schedule.TimesPerDay = 3;
        Add(water);
        var cut = RenderToday();

        cut.Find("[aria-label='Log Water']").Click();
        cut.Find("[aria-label='Log Water']").Click();

        Assert.Equal(2, Tracker.Entries.Count);
        cut.WaitForAssertion(() => Assert.Contains("2/3", cut.Find("[data-testid=day-activity]").TextContent));
    }

    [Fact]
    public void Plus_adds_the_step_and_minus_appears_with_the_total()
    {
        var music = AddTemplate("music"); // daily, 30 min a step
        var cut = RenderToday();
        var row = () => cut.Find("[data-testid=day-activity]");

        Assert.Empty(cut.FindAll("[data-testid=step-down]")); // nothing to remove yet
        Assert.Empty(cut.FindAll("[data-testid=step-total]"));

        cut.Find("[aria-label='Log Music practice']").Click();
        Assert.Equal(30, Assert.Single(Tracker.Entries).Value);
        cut.WaitForAssertion(() => Assert.Equal("30 min", cut.Find("[data-testid=step-total]").TextContent));

        cut.Find("[aria-label='Log Music practice']").Click();
        Assert.Equal(60, Assert.Single(Tracker.Entries).Value);
        cut.WaitForAssertion(() => Assert.Equal("− 60 min", System.Text.RegularExpressions.Regex.Replace(row().QuerySelector(".day-step")!.TextContent, @"\s+", " ").Trim()));
        Assert.Empty(cut.FindAll("[data-testid=qa-panel]")); // no panel: + logs right away

        cut.Find("[aria-label='Remove 30 min of Music practice']").Click();
        Assert.Equal(30, Assert.Single(Tracker.Entries).Value);
        cut.Find("[aria-label='Remove 30 min of Music practice']").Click();
        Assert.Empty(Tracker.Entries);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=step-down]")));
        Assert.Equal(music.Id, Assert.Single(Tracker.Activities).Id);
    }

    [Fact]
    public void A_tap_on_the_total_opens_the_entry_for_an_exact_value()
    {
        AddTemplate("music");
        Time.Advance(TimeSpan.FromSeconds(15));
        var cut = RenderToday();
        cut.Find("[aria-label='Log Music practice']").Click();

        cut.Find("[data-testid=step-total]").Click();
        var editor = cut.Find("[data-testid=entry-editor]");
        editor.QuerySelector("input[type=number]")!.Change("45");
        cut.Find("[data-testid=entry-save]").Click();

        Assert.Equal(45, Assert.Single(Tracker.Entries).Value);
        Assert.Equal(15, Tracker.Entries[0].Timestamp.Second); // the time is kept to the second: still the day's last entry
        cut.WaitForAssertion(() => Assert.Equal("45 min", cut.Find("[data-testid=step-total]").TextContent));
        Assert.Empty(cut.FindAll("[data-testid=entry-editor]"));
    }

    [Fact]
    public void Several_times_a_day_quantities_show_their_progress()
    {
        var water = AddTemplate("music");
        water.Schedule.TimesPerDay = 3;
        Sync(Tracker.SaveActivityAsync(water));
        var cut = RenderToday();

        cut.Find("[aria-label='Log Music practice']").Click();
        cut.Find("[aria-label='Log Music practice']").Click();

        Assert.Equal(2, Tracker.Entries.Count);
        cut.WaitForAssertion(() => Assert.Equal("2 / 3", cut.Find("[data-testid=activity-detail]").TextContent));
        Assert.Equal("60 min", cut.Find("[data-testid=step-total]").TextContent);
    }

    [Fact]
    public void An_older_scale_activity_still_opens_the_log_panel_in_the_row()
    {
        var energy = Add(new Activity
        {
            Name = "Energy", Kind = ActivityKind.Scale, StartDate = Today, Schedule = new Schedule { Frequency = Frequency.Daily },
            Options = [new ActivityOption { Id = "high", Label = "High", Score = 1 }],
        });
        var cut = RenderToday();

        cut.Find("[aria-label='Log Energy']").Click();
        cut.Find("[data-testid=day-activity] [aria-label=High]").Click();

        Assert.Equal("high", Assert.Single(Tracker.Entries).OptionId);
        Assert.Empty(cut.FindAll("[data-testid=step-up]"));
        Assert.Equal(energy.Id, Tracker.Entries[0].ActivityId);
    }

    [Fact]
    public void Reminder_time_shows_until_done()
    {
        var stretch = Check("Stretch", Frequency.Daily);
        stretch.ReminderTime = new TimeOnly(18, 30);
        Add(stretch);
        var cut = RenderToday();

        Assert.Contains("⏰ 18:30", cut.Find("[data-testid=day-activity]").TextContent);
        cut.Find("[aria-label='Log Stretch']").Click();
        cut.WaitForAssertion(() => Assert.DoesNotContain("⏰", cut.Find("[data-testid=day-activity]").TextContent));
    }

    [Fact]
    public void An_empty_day_keeps_the_to_do_card_and_hides_the_activities_card()
    {
        var cut = RenderToday();

        Assert.NotNull(cut.Find("[data-testid=day-todo] [data-testid=day-add]"));
        Assert.Empty(cut.FindAll("[data-testid=day-summary]"));
        Assert.Empty(cut.FindAll("[data-testid=day-list]"));
    }

    [Fact]
    public void Pinned_activities_show_every_day_after_the_planned_ones_and_more_for_today_is_gone()
    {
        Add(Check("Stretch", Frequency.Daily));
        Add(Check("Unplanned"));
        var guitar = Check("Guitar");
        guitar.PinnedOnToday = true;
        Add(guitar);

        var cut = Render<Home>();

        Assert.Equal(["Stretch", "Guitar"], cut.FindAll("[data-testid=day-activity] .day-activity-name").Select(n => n.TextContent));
        Assert.Empty(cut.FindAll("[data-testid=more-today]"));
    }

    [Fact]
    public void Pinned_lists_show_on_today_in_their_colors_with_their_items()
    {
        var holiday = Sync(Tracker.CreateListAsync("Holiday"));
        Sync(Tracker.AddTaskAsync("Passport", holiday.Id));
        Sync(Tracker.SetListColorsAsync(holiday.Id, "#bae6fd", "#0c4a6e"));
        Sync(Tracker.CreateListAsync("Not pinned"));
        Sync(Tracker.SetListPinnedAsync(holiday.Id, true));

        var cut = Render<Home>();

        var card = Assert.Single(cut.FindAll("[data-testid=pinned-list]"));
        Assert.Equal("Holiday", card.QuerySelector(".today-todo-name")!.TextContent);
        Assert.Equal($"todo/{holiday.Id}", card.QuerySelector(".today-todo-name")!.GetAttribute("href"));
        Assert.Contains("--lc:#bae6fd", card.GetAttribute("style"));
        Assert.Equal("Passport", card.QuerySelector("[data-testid=pinned-task] .todo-title > span")!.TextContent);

        cut.Find("[data-testid=pinned-list] [data-testid=pinned-add]").Click();
        cut.Find("[data-testid=pinned-add-input]").Input("Sunscreen");
        cut.Find("[data-testid=pinned-list] form.todo-add").Submit();
        Assert.Equal(["Sunscreen", "Passport"], Tracker.TodoItems(holiday.Id).Select(t => t.Title));
        Assert.Contains("fresh", cut.FindAll("[data-testid=pinned-task]")[0].ClassName); // slides in on top (#327)
    }

    [Fact]
    public void Without_activities_today_invites_to_create_one()
    {
        var cut = Render<Home>();

        Assert.Contains("No activities yet", cut.Markup);
    }
}
