using ActivityTracker.UI.Components;
using ActivityTracker.UI.Pages;
using Bunit;

namespace ActivityTracker.Web.Tests;

/// <summary>Titi's pixel digits for the calendar days (#234).</summary>
public class PixelNumberTests : WebTestBase
{
    [Fact]
    public void Two_digits_are_7_pixels_wide_1_apart()
    {
        Assert.Equal(15, PixelNumber.Width("31"));
        Assert.Equal(7, PixelNumber.Width("8"));
    }

    [Fact]
    public void A_digit_is_drawn_pixel_by_pixel_and_the_second_one_further_right()
    {
        var one = PixelNumber.Path("1");
        var eleven = PixelNumber.Path("11");

        Assert.StartsWith("M3 0h1v1h-1z", one); // the top of Titi's 1
        Assert.Equal(2 * one.Split('M').Length - 1, eleven.Split('M').Length);
        Assert.Contains("M11 0h1v1h-1z", eleven);
    }

    [Fact]
    public void The_number_stays_in_the_text()
    {
        var cut = Render<PixelNumber>(p => p.Add(x => x.Value, 24));

        Assert.Equal("24", cut.Find(".sr-only").TextContent);
        Assert.Equal("0 0 15 9", cut.Find("svg").GetAttribute("viewBox"));
    }

    [Fact]
    public void The_calendar_days_are_in_pixel_digits()
    {
        var cut = Render<CalendarPage>();

        var day = cut.FindAll(".month-day").First(d => d.GetAttribute("data-date") == Tracker.Today.ToString("yyyy-MM-dd"));
        Assert.Equal(Tracker.Today.Day.ToString(), day.QuerySelector(".month-num [data-testid=pixel-number]")!.GetAttribute("data-value"));
    }
}
