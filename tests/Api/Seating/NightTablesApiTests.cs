using System.Net;
using GameKnights.Api.Client.Screens;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.Api.Seating;

/// <summary>The Tables page's own read (FR-026): a night's published tables and the viewer's own, found by who they are.</summary>
public sealed class NightTablesApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string Night => $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}";

    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/tables")]
    public async Task The_published_tables_come_with_the_viewers_own_and_nobody_elses()
    {
        var ct = TestContext.Current.CancellationToken;
        var details = await app.Anonymous.Get($"{Night}/").Ok<OpenLinkView>();
        await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/build", new { strategy = "Borda" }).Ok();

        // A draft is no table yet, whoever asks.
        var draft = await app.Host.Get($"{Night}/tables?you={app.Casey.Value}").Ok<NightTablesView>();
        Assert.Equal(new NightTablesView(details.Date, details.StartTime, details.Venue, null, null), draft);
        Assert.Null((await app.Host.Get($"{Night}/?openAs=guided").Ok<OpenLinkView>()).PublishedTableCount);

        await app.Organiser.Post($"/api/game-nights/{app.Night.Value}/seating/publish").Ok();
        IReadOnlyList<TableDto> published;
        using (var scope = app.Services.CreateScope())
        {
            published = (await scope.ServiceProvider.GetRequiredService<ISeatingQueries>().GetPublishedAsync(app.Night, ct))!;
        }

        // The night says how many once it is opened, and only then.
        foreach (var openAs in new[] { "guided", "whole-night" })
        {
            Assert.Equal(published.Count, (await app.Host.Get($"{Night}/?openAs={openAs}").Ok<OpenLinkView>()).PublishedTableCount);
        }

        Assert.Null((await app.Host.Get($"{Night}/").Ok<OpenLinkView>()).PublishedTableCount);

        TableDto? At(PersonId p) => published.FirstOrDefault(t => t.Host == p || t.Seats.Contains(p));
        var host = published[0].Host;
        var seated = app.NameOnly.Values.First(p => At(p) is not null);
        foreach (var (who, person) in new[] { (app.As(host), host), (await app.AttendeeAsAsync(seated), seated) })
        {
            var shown = await who.Get($"{Night}/tables?you={person.Value}").Ok<NightTablesView>();
            Assert.Equal(published.Count, shown.Tables!.Count);
            Assert.Equal(At(person)!.TableNo, shown.Table?.TableNo);
            Assert.Equal(shown.Tables.Single(t => t.TableNo == shown.Table!.TableNo).GameName, shown.Table!.GameName);
        }

        // "Where am I sitting" gives the same table to someone signed in.
        var mine = await app.As(host).Get($"/api/me/nights/{app.Night.Value}/table").Ok<MyTableView>();
        Assert.Equal((true, true, At(host)!.TableNo), (mine.TablesPublished, mine.Hosting, mine.Table!.TableNo));
        Assert.Equal(At(host)!.Seats.Count, mine.Table.Names.Count);

        // Someone else's id, or none, gives the same tables and no table of their own.
        foreach (var (who, you) in new[] { (app.Anonymous, $"?you={seated.Value}"), (app.As(host), $"?you={seated.Value}"), (app.Anonymous, "") })
        {
            var shown = await who.Get($"{Night}/tables{you}").Ok<NightTablesView>();
            Assert.Equal(published.Count, shown.Tables!.Count);
            Assert.Null(shown.Table);
        }
    }

    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/tables")]
    public async Task A_link_or_night_the_club_link_does_not_show_is_refused_as_the_night_is()
    {
        await app.Member.Get($"/api/n/not-the-link/nights/{app.Night.Value}/tables").Refused(HttpStatusCode.NotFound, "link-invalid");
        await app.Member.Get($"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{Guid.NewGuid()}/tables").Refused(HttpStatusCode.NotFound, "night-not-found");
    }
}
