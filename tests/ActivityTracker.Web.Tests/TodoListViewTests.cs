using ActivityTracker.Core.Models;
using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>The Todo tab's lists (#129).</summary>
public class TodoListViewTests : WebTestBase
{
    private TodoList Holiday(params string[] items)
    {
        var list = Sync(Tracker.CreateListAsync("Holiday"));
        foreach (var item in items)
        {
            Sync(Tracker.AddTaskAsync(item, list.Id));
        }

        return list;
    }

    private static IEnumerable<string> Items(IRenderedComponent<TodoListPage> cut) =>
        cut.FindAll("[data-testid=list-item] .todo-title > span:first-child").Select(s => s.TextContent);

    [Fact]
    public void The_tab_shows_today_and_backlog_first_then_my_lists_with_a_preview()
    {
        Sync(Tracker.AddTaskAsync("Call the bank", TodoList.TodayId));
        Holiday("Passport", "Sunscreen", "Hat", "Towel", "Book");

        var cut = Render<TodoPage>();

        var cards = cut.FindAll("[data-testid=todo-card]");
        Assert.Equal(["today", "backlog", Tracker.TodoLists[2].Id.ToString()], cards.Select(c => c.GetAttribute("data-list")));
        Assert.Equal("todo/today", cards[0].GetAttribute("href"));
        Assert.Equal("0/5", cards[2].QuerySelector("[data-testid=todo-card-count]")!.TextContent);
        Assert.Equal(TodoPage.PreviewSize, cards[2].QuerySelectorAll(".todo-card-items li").Length);
        Assert.Contains("Call the bank", cards[0].TextContent);
    }

    [Fact]
    public void A_new_list_is_named_on_its_card_and_opened()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var cut = Render<TodoPage>();

        cut.Find("[data-testid=todo-new]").Click();
        cut.Find("[data-testid=todo-new-list]").Click(); // a plain list, not a routine (#291)
        cut.Find("[data-testid=todo-new-name]").Input("Groceries");
        cut.Find("[data-testid=todo-new-form]").Submit();

        var list = Assert.Single(Tracker.TodoLists, l => l.Name == "Groceries");
        Assert.EndsWith($"todo/{list.Id}", nav.Uri);
    }

    [Fact]
    public void Items_are_added_with_the_plus_and_the_arrows_go_round_the_lists()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var list = Holiday();
        var cut = RenderList(list.Id);

        cut.Find("[data-testid=todo-add-input]").Input("Passport");
        cut.Find("form.todo-add").Submit();

        Assert.Equal(["Passport"], Items(cut));
        Assert.Equal(list.Id, Tracker.Tasks.Single().ListId);

        var fake = (Bunit.TestDoubles.BunitNavigationManager)nav;
        var before = fake.History.Count;
        cut.Find("[data-testid=todo-view-next]").Click();
        Assert.EndsWith("todo/today", nav.Uri); // after the last list comes the first
        cut.Find("[data-testid=todo-view-prev]").Click();
        Assert.EndsWith("todo/backlog", nav.Uri);
        Assert.All(fake.History.Take(fake.History.Count - before), h => Assert.True(h.Options.ReplaceHistoryEntry)); // Back leaves the lists (#140)
    }

    [Fact]
    public void An_unknown_list_says_so()
    {
        var cut = Render<TodoListPage>(p => p.Add(x => x.Key, Guid.NewGuid().ToString()));

        Assert.NotNull(cut.Find("[data-testid=todo-view-missing]"));
    }

    [Fact]
    public async Task A_swipe_in_today_sends_the_item_to_the_backlog_with_undo()
    {
        var task = Sync(Tracker.AddTaskAsync("Repair the car", TodoList.TodayId));
        var toast = Render<ToastHost>();
        var cut = RenderList(TodoList.TodayId);
        Assert.Equal(task.Id.ToString(), cut.Find("[data-testid=list-item]").GetAttribute("data-swipe-id"));

        await cut.InvokeAsync(() => cut.Instance.SwipeItem(task.Id.ToString()));

        Assert.Equal(TodoList.BacklogId, Tracker.GetTask(task.Id)!.ListId);
        cut.WaitForAssertion(() => Assert.Empty(Items(cut)));
        toast.WaitForAssertion(() => Assert.Contains("“Repair the car” moved to Backlog", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Equal(TodoList.TodayId, Tracker.GetTask(task.Id)!.ListId);
    }

    [Fact]
    public void Items_of_my_lists_are_not_swiped_but_get_the_long_press_menu()
    {
        var list = Holiday("Passport");
        var cut = RenderList(list.Id);
        var row = cut.Find("[data-testid=list-item]");
        Assert.Null(row.GetAttribute("data-swipe-id"));

        row.ContextMenu();

        Assert.Equal("Passport", cut.Find("#todo-menu-title").TextContent);
        cut.Find("[data-testid=todo-menu-view-today]").Click();
        cut.Find("[data-testid=todo-menu-date-tomorrow]").Click();

        var task = Tracker.Tasks.Single();
        Assert.Equal((TodoList.TodayId, Today.AddDays(1)), (task.ViewIn!.Value, task.DueDate!.Value));
        Assert.Equal("true", cut.Find("[data-testid=todo-menu-view-today]").GetAttribute("aria-pressed"));
    }

    [Fact]
    public void Today_and_backlog_have_no_long_press_menu()
    {
        Sync(Tracker.AddTaskAsync("Repair the car", TodoList.TodayId));
        var cut = RenderList(TodoList.TodayId);

        cut.Find("[data-testid=list-item]").ContextMenu();

        Assert.Empty(cut.FindAll("[data-testid=todo-menu]"));
    }

    [Fact]
    public void An_item_shown_in_today_takes_the_colors_of_its_list()
    {
        var list = Holiday("Passport");
        Sync(Tracker.SetListColorsAsync(list.Id, "#bfdbfe", "#1e3a8a"));
        Sync(Tracker.SetTasksViewAsync([Tracker.Tasks.Single().Id], TodoList.TodayId));

        var row = RenderToday().Find("[data-testid=day-task]");

        Assert.Contains("from-list", row.ClassName);
        Assert.Contains("--lt:#1e3a8a", row.GetAttribute("style"));
        Assert.Contains("--lc:#bfdbfe", row.GetAttribute("style"));
    }

    [Fact]
    public void The_add_field_is_on_top_and_a_new_item_slides_in_under_it()
    {
        var list = Holiday("Milk", "Eggs");
        var cut = RenderList(list.Id);

        cut.Find("[data-testid=todo-add-input]").Input("Bread");
        cut.Find("form.todo-add").Submit();

        Assert.Equal("FORM", cut.Find("[data-testid=todo-view] .todo-add + .todo-list").PreviousElementSibling!.TagName);
        var rows = cut.FindAll("[data-testid=list-item]");
        Assert.Equal(["Bread", "Eggs", "Milk"], rows.Select(r => r.QuerySelector(".todo-title > span")!.TextContent));
        Assert.Contains("fresh", rows[0].ClassName);
        Assert.DoesNotContain("fresh", rows[1].ClassName);
    }

    [Fact]
    public void Several_items_are_selected_then_checked_at_once()
    {
        var list = Holiday("Passport", "Sunscreen", "Hat");
        var cut = RenderList(list.Id);

        cut.FindAll("[data-testid=list-item]")[0].ContextMenu();
        cut.Find("[data-testid=todo-menu-select]").Click();
        Assert.Empty(cut.FindAll("[data-testid=todo-menu]"));
        cut.FindAll("[data-testid=list-item] .todo-title")[2].Click();
        Assert.Equal("2", cut.Find("[data-testid=todo-selected-count]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=task-edit]")); // a tap selects instead of opening the editor

        cut.Find("[data-testid=todo-select-check]").Click();

        Assert.Equal(["Sunscreen", "Passport", "Hat"], Tracker.TodoItems(list.Id).Select(t => t.Title)); // checked ones go down (#327)
        Assert.Equal([false, true, true], Tracker.TodoItems(list.Id).Select(t => t.IsDone));
        Assert.Equal("Uncheck", cut.Find("[data-testid=todo-select-check]").TextContent);

        cut.Find("[data-testid=todo-select-options]").Click();
        Assert.Equal("2 items", cut.Find("#todo-menu-title").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=todo-menu-select]"));
        cut.Find("[data-testid=todo-menu-view-backlog]").Click();
        Assert.Equal([null, TodoList.BacklogId, TodoList.BacklogId], Tracker.TodoItems(list.Id).Select(t => t.ViewIn));

        cut.Find("[data-testid=todo-menu-close]").Click();
        cut.Find("[data-testid=todo-select-done]").Click();
        Assert.Empty(cut.FindAll("[data-testid=todo-select-bar]"));
    }

    [Fact]
    public void Settings_rename_color_and_check_all_with_undo()
    {
        var list = Holiday("Passport", "Sunscreen");
        var toast = Render<ToastHost>();
        var cut = RenderList(list.Id);
        cut.Find("[data-testid=todo-settings-open]").Click();

        cut.Find("[data-testid=todo-settings-name]").Change("Summer");
        cut.Find("[data-testid=todo-check-all]").Click();

        Assert.Equal("Summer", Tracker.GetList(list.Id)!.Name);
        Assert.All(Tracker.TodoItems(list.Id), t => Assert.True(t.IsDone));
        toast.WaitForAssertion(() => Assert.Contains("2 items checked", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.All(Tracker.TodoItems(list.Id), t => Assert.False(t.IsDone));

        Sync(Tracker.SetListColorsAsync(list.Id, "#1e3a8a", null));
        cut.WaitForAssertion(() => Assert.Contains("--lt:#ffffff", cut.Find("[data-testid=todo-view]").GetAttribute("style"))); // light text on dark
        cut.Find("[data-testid=todo-color-reset]").Click();
        Assert.Null(Tracker.GetList(list.Id)!.Color);
    }

    [Fact]
    public void Dragging_a_list_color_saves_once_when_the_wheel_closes()
    {
        var list = Holiday();
        var saves = Store.SaveCount;
        var cut = RenderList(list.Id);
        cut.Find("[data-testid=todo-settings-open]").Click();
        cut.Find("[data-testid=todo-color]").Click();
        var disc = cut.Find("[data-testid=color-wheel-disc]");

        disc.PointerDown(new PointerEventArgs { OffsetX = ColorWheel.Size, OffsetY = ColorWheel.Size / 2, PointerType = "touch" });
        for (var y = 0; y < 10; y++)
        {
            cut.Find("[data-testid=color-wheel-disc]").PointerMove(new PointerEventArgs { OffsetX = ColorWheel.Size / 2, OffsetY = y, PointerType = "touch", Buttons = 1 });
        }

        Assert.Equal(saves, Store.SaveCount);
        Assert.Null(Tracker.GetList(list.Id)!.Color);

        cut.Find("[data-testid=color-wheel-close]").Click();

        Assert.Equal(saves + 1, Store.SaveCount);
        Assert.NotNull(Tracker.GetList(list.Id)!.Color);
        Assert.Equal($"--c:{Tracker.GetList(list.Id)!.Color}", cut.Find("[data-testid=todo-color]").GetAttribute("style"));
    }

    [Fact]
    public void A_locked_list_can_be_checked_but_not_changed()
    {
        var list = Holiday("Passport");
        var cut = RenderList(list.Id);
        cut.Find("[data-testid=todo-settings-open]").Click();

        cut.Find("[data-testid=todo-lock]").Change(true);

        Assert.True(Tracker.GetList(list.Id)!.Locked);
        Assert.Empty(cut.FindAll("[data-testid=todo-settings-name]"));
        Assert.Empty(cut.FindAll("[data-testid=todo-delete]"));
        Assert.Empty(cut.FindAll("[data-testid=todo-color]"));
        cut.Find("[data-testid=todo-settings-close]").Click();
        Assert.Empty(cut.FindAll("[data-testid=todo-add-input]"));

        cut.Find("[aria-label='Done: Passport']").Change(true);
        Assert.True(Tracker.Tasks.Single().IsDone);
        cut.Find("[data-testid=list-item] .todo-title").Click();
        Assert.Empty(cut.FindAll("[data-testid=task-edit]"));
        cut.Find("[data-testid=list-item]").ContextMenu();
        Assert.Empty(cut.FindAll("[data-testid=todo-menu-view-today]"));
    }

    [Fact]
    public void Deleting_a_list_goes_back_to_the_tab_with_undo()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var list = Holiday("Passport");
        var toast = Render<ToastHost>();
        var cut = RenderList(list.Id);
        cut.Find("[data-testid=todo-settings-open]").Click();

        cut.Find("[data-testid=todo-delete]").Click();

        Assert.Null(Tracker.GetList(list.Id));
        Assert.EndsWith("/todo", nav.Uri);
        toast.WaitForAssertion(() => Assert.Contains("“Holiday” deleted", toast.Markup));
        toast.Find(".toast .btn.link").Click();
        Assert.Equal(["Passport"], Tracker.TodoItems(list.Id).Select(t => t.Title));
    }

    [Fact]
    public void Duplicate_opens_the_copy_and_export_hands_over_a_csv()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var list = Holiday("Passport");
        var cut = RenderList(list.Id);
        cut.Find("[data-testid=todo-settings-open]").Click();

        cut.Find("[data-testid=todo-export]").Click();
        var download = Assert.Single(JSInterop.Invocations, i => i.Identifier == "tracker.download");
        Assert.Equal("Holiday.csv", download.Arguments[0]);
        Assert.Contains("no,Passport", (string)download.Arguments[1]!);

        cut.Find("[data-testid=todo-duplicate]").Click();
        var copy = Tracker.TodoLists.Single(l => l.Name == "Holiday (copy)");
        Assert.EndsWith($"todo/{copy.Id}", nav.Uri);
    }

    [Fact]
    public void Today_settings_choose_what_happens_at_midnight()
    {
        var cut = RenderList(TodoList.TodayId);
        cut.Find("[data-testid=todo-settings-open]").Click();
        Assert.Empty(cut.FindAll("[data-testid=todo-delete]"));
        Assert.Empty(cut.FindAll("[data-testid=todo-settings-name]"));

        cut.Find("[data-testid=todo-midnight-ToBacklog]").Click();

        Assert.Equal(TodayAtMidnight.ToBacklog, Tracker.TodoSettings.AtMidnight);
        Assert.Equal("true", cut.Find("[data-testid=todo-midnight-ToBacklog]").GetAttribute("aria-pressed"));
    }
}
