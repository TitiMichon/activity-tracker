using System.Globalization;
using ActivityTracker.UI;

namespace ActivityTracker.Web.Tests;

public class AppCultureTests
{
    [Fact]
    public async Task A_phone_in_french_still_gets_english_dates()
    {
        var (culture, ui, defaultCulture, defaultUi) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture,
            CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");

            AppCulture.UseEnglish();

            Assert.Equal("Mon 16 Nov", new DateOnly(2026, 11, 16).ToString("ddd d MMM"));
            Assert.Equal("Mon 16 Nov", await Task.Run(() => new DateOnly(2026, 11, 16).ToString("ddd d MMM"))); // other threads too
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui);
            (CultureInfo.DefaultThreadCurrentCulture, CultureInfo.DefaultThreadCurrentUICulture) = (defaultCulture, defaultUi);
        }
    }
}
