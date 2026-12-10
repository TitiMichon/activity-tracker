using ActivityTracker.Core.Models;
using ActivityTracker.UI.Pages;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace ActivityTracker.Web.Tests;

/// <summary>Routines in the Todo tab (#291).</summary>
public class RoutineViewTests : WebTestBase
{
    private IRenderedComponent<TodoListPage> Open(TodoList list) =>
        Render<TodoListPage>(p => p.Add(c => c.Key, list.Id.ToString()));

    [Fact]
    public void The_plus_makes_a_routine_and_opens_it()
    {
        var nav = Services.GetRequiredService<NavigationManager>();
        var cut = Render<TodoPage>();

        cut.Find("[data-testid=todo-new]").Click();
        cut.Find("[data-testid=todo-new-routine]").Click();
        cut.Find("[data-testid=todo-new-name]").Input("Plants");
        cut.Find("[data-testid=todo-new-form]").Submit();

        var list = Assert.Single(Tracker.TodoLists, l => l.Name == "Plants");
        Assert.True(list.IsRoutine);
        Assert.EndsWith($"todo/{list.Id}", nav.Uri);
    }

    [Fact]
    public void The_pop_up_shows_both_kinds_then_takes_a_name_an_icon_and_a_color()
    {
        var cut = Render<TodoPage>();

        cut.Find("[data-testid=todo-new]").Click();
        Assert.Contains("Item 1", cut.Find("[data-testid=todo-new-list]").TextContent);
        Assert.Contains("every 14 days", cut.Find("[data-testid=todo-new-routine]").TextContent);
        cut.Find("[data-testid=todo-new-list]").Click();
        cut.Find("[data-testid=todo-new-name]").Input("Groceries");
        cut.Find("[data-testid=todo-new-dialog] .icon-input").Change("🛒");
        cut.Find("[data-testid=todo-new-dialog] .swatch").Click();
        cut.Find("[data-testid=todo-new-form]").Submit();

        var list = Assert.Single(Tracker.TodoLists, l => l.Name == "Groceries");
        Assert.False(list.IsRoutine);
        Assert.Equal("🛒", list.Icon);
        Assert.Equal(ActivityTracker.UI.Components.ColorPicker.Palette[0], list.Color);
        Assert.Null(list.ColorSlot); // picked by hand: it stays under every preset
    }

    [Fact]
    public void Routines_have_no_example_texts_and_no_icon_by_default()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants"));
        var cut = Open(plants);

        Assert.Null(cut.Find("[data-testid=routine-add-item-input]").GetAttribute("placeholder"));
        cut.Find("[data-testid=routine-add-item-input]").Input("Begonia");
        cut.Find("[data-testid=routine-add-item-form]").Submit();

        Assert.Null(cut.Find("[data-testid=routine-care-input]").GetAttribute("placeholder"));
        Assert.Empty(cut.FindAll(".routine-item-icon"));
        Assert.Equal("", Assert.Single(Tracker.GetList(plants.Id)!.Routine!).Icon);
    }

    [Fact]
    public void An_element_and_its_care_are_added_and_the_care_comes_into_today()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants", "🪴"));
        var cut = Open(plants);

        cut.Find("[data-testid=routine-add-item-input]").Input("Begonia");
        cut.Find("[data-testid=routine-add-item-form]").Submit();
        cut.Find("[data-testid=routine-care-input]").Input("Water"); // the new element asks for its first care
        cut.Find("[data-testid=routine-care-every]").Change("14");
        cut.Find("[data-testid=routine-care-edit]").Submit();

        var care = cut.Find("[data-testid=routine-care]");
        Assert.Contains("every 14 days · never done", care.TextContent);
        Assert.Equal("today", cut.Find("[data-testid=routine-care-next]").TextContent.Trim());
        var todo = Assert.Single(Tracker.TodoItems(TodoList.TodayId));
        Assert.Equal("Water · Begonia", todo.Title);
        Assert.Contains("1", Render<TodoPage>().Find($"[data-list='{plants.Id}'] [data-testid=todo-card-count]").TextContent);

        cut.Find("[data-testid=routine-care-done]").Click();

        Assert.True(Tracker.GetTask(todo.Id)!.IsDone);
        Assert.Contains("done today", cut.Find("[data-testid=routine-care]").TextContent);
        Assert.Equal("in 14 d", cut.Find("[data-testid=routine-care-next]").TextContent.Trim());
    }

    [Fact]
    public void A_care_late_has_a_yellow_hourglass_in_today()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants", "🪴"));
        var begonia = Sync(Tracker.AddRoutineItemAsync(plants.Id, "Begonia", "🌺"));
        Sync(Tracker.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Name = "Water", Every = 14, StartDate = Today }));
        Time.Advance(TimeSpan.FromDays(2));

        var today = RenderToday();

        var row = today.FindAll("li.todo").Single(r => r.TextContent.Contains("Water · Begonia"));
        Assert.Contains("late", row.ClassList);
        Assert.Contains("🌺", row.TextContent);
        Assert.Equal("2d", row.QuerySelector("[data-testid=task-late]")!.TextContent);
        Assert.Contains("2 d late", Open(plants).Find("[data-testid=routine-care-next]").TextContent);
    }

    [Fact]
    public void An_element_gets_a_plain_to_do_that_goes_into_today()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants"));
        var monstera = Sync(Tracker.AddRoutineItemAsync(plants.Id, "Monstera", "🌿"));
        var cut = Open(plants);

        cut.Find("[data-testid=routine-add-todo]").Click();
        cut.Find("[data-testid=routine-todo-input]").Input("Insecticide");
        cut.Find("[data-testid=routine-todo-form]").Submit();

        Assert.Contains("Insecticide", cut.Find("[data-testid=routine-todo]").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=task-element]")); // on its routine, no need to say which element
        var row = RenderToday().FindAll("li.todo").Single(r => r.TextContent.Contains("Insecticide"));
        Assert.Contains("🌿", row.TextContent);
        Assert.Equal("· Monstera", row.QuerySelector("[data-testid=task-element]")!.TextContent);

        cut.Find("[data-testid=routine-todo] .todo-check").Change(true);
        Assert.True(Assert.Single(Tracker.RoutineTodos(monstera.Id)).IsDone); // checked today: still shown

        Sync(Tracker.AddRoutineTodoAsync(plants.Id, monstera.Id, "Repot it"));
        Sync(Tracker.DeleteRoutineItemAsync(plants.Id, monstera.Id));
        Assert.DoesNotContain(Tracker.TodoItems(TodoList.TodayId), t => t.Title == "Repot it"); // its element is gone
    }

    [Fact]
    public void The_routine_card_shows_its_elements_with_the_days_before_their_next_task()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants"));
        var begonia = Sync(Tracker.AddRoutineItemAsync(plants.Id, "Begonia"));
        Sync(Tracker.AddRoutineItemAsync(plants.Id, "Monstera"));
        Sync(Tracker.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Name = "Water", Every = 7, StartDate = Today.AddDays(9) }));
        Sync(Tracker.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Name = "Fertilize", Every = 30, StartDate = Today.AddDays(7) }));

        var elements = Render<TodoPage>().FindAll($"[data-list='{plants.Id}'] [data-testid=routine-card-element]");

        Assert.Equal(2, elements.Count);
        Assert.StartsWith("Begonia", elements[0].TextContent.Trim());
        Assert.Equal("7d", elements[0].QuerySelector("[data-testid=routine-card-when]")!.TextContent.Trim()); // the soonest
        Assert.Null(elements[1].QuerySelector("[data-testid=routine-card-when]")); // no task yet
    }

    [Fact]
    public void A_routine_shows_in_the_calendar_once_its_setting_is_on()
    {
        var plants = Sync(Tracker.CreateRoutineAsync("Plants", "🪴"));
        var begonia = Sync(Tracker.AddRoutineItemAsync(plants.Id, "Begonia"));
        Sync(Tracker.SaveCareAsync(plants.Id, begonia.Id, new RoutineCare { Name = "Water", Every = 7, StartDate = Today.AddDays(2) }));
        AngleSharp.Dom.IElement Day(IRenderedComponent<CalendarPage> month) =>
            month.FindAll(".month-day").First(d => d.GetAttribute("data-date") == Today.AddDays(2).ToString("yyyy-MM-dd"));
        Assert.Null(Day(Render<CalendarPage>()).QuerySelector("[data-testid=calendar-routine]"));

        var settings = Open(plants);
        settings.Find("[data-testid=todo-settings-open]").Click();
        settings.Find("[data-testid=todo-calendar]").Change(true);

        var routine = Day(Render<CalendarPage>()).QuerySelector("[data-testid=calendar-routine]")!;
        Assert.Equal("🪴", routine.TextContent);
        Assert.Equal("Water · Begonia", routine.GetAttribute("title"));
    }

    [Fact]
    public void Days_of_the_month_are_typed_as_numbers()
    {
        Assert.Equal([1, 15, 31], ActivityTracker.UI.Components.RoutineView.ParseDays("15, 1 31, 40, x, 1"));
    }
}
