using System.Reflection;
using ActivityTracker.UI.Pages;
using Microsoft.AspNetCore.Components;

namespace ActivityTracker.Web.Tests;

/// <summary>
/// The Android app (BlazorWebView) only supplies [SupplyParameterFromQuery] to routable pages: a component inside a page
/// that reads the query throws when the URL changes there, although the web app (and so bUnit) accepts it.
/// </summary>
public class QueryParameterTests
{
    [Fact]
    public void Only_routable_pages_read_the_query()
    {
        var offenders = typeof(CalendarPage).Assembly.GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t) && !t.IsDefined(typeof(RouteAttribute)))
            .Where(t => t.GetProperties().Any(p => p.GetCustomAttribute<SupplyParameterFromQueryAttribute>() is not null))
            .Select(t => t.Name);

        Assert.Empty(offenders);
    }
}
