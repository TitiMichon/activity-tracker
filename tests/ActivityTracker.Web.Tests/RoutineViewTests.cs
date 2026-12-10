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
    public void Days_of_the_month_are_typed_as_numbers()
    {
        Assert.Equal([1, 15, 31], ActivityTracker.UI.Components.RoutineView.ParseDays("15, 1 31, 40, x, 1"));
    }
}
