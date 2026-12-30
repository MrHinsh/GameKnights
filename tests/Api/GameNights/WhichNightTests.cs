using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>#45: which night is the club's current one, and which is a person's next, as the night's id and date alone.</summary>
public sealed class WhichNightTests(ApiApp app) : IClassFixture<ApiApp>
{
    [Fact]
    [Covers("GET", "/api/game-nights/current")]
    [Covers("GET", "/api/me/nights/next")]
    [Covers("GET", "/api/dashboard")]
    [Covers("GET", "/api/game-nights/{id:guid}/reminder/whatsapp")]
    public async Task Each_says_which_night_it_is_and_with_none_coming_up_says_so()
    {
        var upcoming = (await app.Member.Get("/api/me/nights").Ok<AttendeeNightsView>()).Nights;
        var (first, second) = (upcoming[0], upcoming.Single(n => n.GameNightId == app.NextNight.Value));

        // The current night is the same for everyone in the club, coming to it or not.
        foreach (var member in (HttpClient[])[app.Organiser, app.Host, app.Member])
        {
            Assert.Equal(new CurrentNightView(first.GameNightId, first.Date), await member.Get("/api/game-nights/current").Ok<CurrentNightView>());
        }

        // A person's next night is the next one they are coming to; Dana comes off the first and goes to the second.
        Assert.Equal(new MyNextNightView(first.GameNightId, first.Date), await app.Member.Get("/api/me/nights/next").Ok<MyNextNightView>());
        await app.Member.Delete($"/api/me/nights/{first.GameNightId}/registration").Ok();
        await app.Member.Put($"/api/me/nights/{second.GameNightId}/registration").Ok();
        Assert.Equal(new MyNextNightView(second.GameNightId, second.Date), await app.Member.Get("/api/me/nights/next").Ok<MyNextNightView>());

        // Someone coming to none gets the current night.
        await app.Member.Delete($"/api/me/nights/{second.GameNightId}/registration").Ok();
        Assert.Equal(first.GameNightId, (await app.Member.Get("/api/me/nights/next").Ok<MyNextNightView>()).GameNightId);

        // Both are for the club's members.
        var (newcomer, _) = await app.NewAccountAsync("which-night@example.test", "Newcomer Night");
        foreach (var read in (string[])["/api/me/nights/next", "/api/game-nights/current"])
        {
            await newcomer.Get(read).Refused(HttpStatusCode.Forbidden, "members-only");
            using var refused = await newcomer.GetAsync(new Uri(read, UriKind.Relative), TestContext.Current.CancellationToken);
            Assert.Contains("Sign out, open the club link an organiser shared, then press Sign in there to join.", await refused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }

        await app.Anonymous.Get("/api/game-nights/current").Refused(HttpStatusCode.Forbidden, "members-only");
        await app.Anonymous.Get("/api/me/nights/next").Refused(HttpStatusCode.Forbidden, "members-only");

        // No night coming up.
        using (var scope = app.Services.CreateScope())
        {
            foreach (var night in upcoming)
            {
                Assert.True((await scope.ServiceProvider.GetRequiredService<IScheduleNights>()
                    .CancelAsync(new GameNightId(night.GameNightId), app.Alex, TestContext.Current.CancellationToken)).IsSuccess);
            }
        }

        foreach (var read in (string[])["/api/game-nights/current", "/api/me/nights/next", "/api/dashboard", $"/api/game-nights/{first.GameNightId}/reminder/whatsapp"])
        {
            await app.Organiser.Get(read).Refused(HttpStatusCode.NotFound, "night-not-found");
        }
    }
}
