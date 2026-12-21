using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace GameKnights.Tests.E2E;

/// <summary>
/// The night's hero gives no table estimate while too few are coming for tables of two (hand test of 445c13e:
/// 19 December said "14 tables of about 1" with nobody coming). On the fresh club, at both sizes.
/// </summary>
[Collection(FreshAppCollection.Name)]
public class NightHeroEstimateTests(FreshApp app)
{
    [Theory]
    [InlineData(1280, 900)]
    [InlineData(375, 812)]
    public async Task A_night_with_nobody_coming_shows_no_tables_of_about_one(int width, int height)
    {
        var ct = TestContext.Current.CancellationToken;
        GameNightId night;
        using (var scope = app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IChangeClubSettings>().ChangeAsync(new ClubSettingsChange(Tables: 14), app.Organiser, ct);
            var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(40 + width % 7));
            var made = await scope.ServiceProvider.GetRequiredService<IScheduleNights>()
                .CreateOneOffAsync(new OneOffNightRequest(date, new TimeOnly(19, 0), new TimeOnly(23, 0), $"Empty night {width}", null, null), app.Organiser, ct);
            Assert.True(made.IsSuccess, made.Refusal?.Message);
            night = made.Value!.Id;
        }

        try
        {
            var page = await (await app.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = height } })).NewPageAsync();
            await page.GotoAsync(app.BaseUrl + app.ClubLinkPath() + "/nights/" + night.Value + "?view=NightPage"); // #113: the club starts on Sheet view
            await Assertions.Expect(page.Locator("[data-live=true]")).ToBeAttachedAsync();
            await Assertions.Expect(page.Locator(".np-hero")).ToContainTextAsync("0 coming");
            await Assertions.Expect(page.GetByText(new System.Text.RegularExpressions.Regex(@"tables of about [01]\b"))).ToHaveCountAsync(0);
        }
        finally
        {
            using var scope = app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IScheduleNights>().CancelAsync(night, app.Organiser, ct);
        }
    }
}
