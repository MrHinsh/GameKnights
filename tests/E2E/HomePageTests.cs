using System.Net;
using System.Text.RegularExpressions;
using GameKnights.GameNights.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.DependencyInjection;

namespace GameKnights.Tests.E2E;

/// <summary>
/// What Home says to a member, an organiser and a system admin while voting is open, while the host call is, once the
/// tables are out and with no night coming up. Read from the page's first answer, so nothing waits for a browser. Its own
/// club, as it moves the night on. What a visitor sees is <see cref="WelcomeTests"/>'.
/// </summary>
public sealed class HomePageTests(OwnClubApp app) : IClassFixture<OwnClubApp>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Home_says_what_is_true_for_each_kind_of_person_as_the_night_moves_on()
    {
        PersonId alex = default, blair = default, casey = default, dana = default;
        GameNightId night = default;
        await UseAsync(async sp =>
        {
            var accounts = await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct);
            PersonId Of(string name) => accounts.Single(p => p.DisplayName == name).Id;
            (alex, blair, casey, dana) = (Of("Alex Organiser"), Of("Blair Organiser"), Of("Casey Host"), Of("Dana Player"));
            night = (await sp.GetRequiredService<IGameNightQueries>().GetCurrentAsync(Ct))!.Id;

            var game = (await sp.GetRequiredService<ISelectionQueries>().GetOfferedGamesAsync(night, Ct))[0].GameId;
            var past = Ok(await sp.GetRequiredService<IRecordPastNights>().RecordAsync(
                new PastNight(new DateOnly(2024, 3, 4), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 2, [alex, casey, dana]), alex, Ct));
            Ok(await sp.GetRequiredService<IRecordPastTables>().RecordAsync(past.Id, [new PastTable(game, casey, 2, 4, [casey, dana])], alex, Ct));
            Ok(await sp.GetRequiredService<IMyAccount>().SaveAsync(dana, "Dana Player", "dana_plays", Ct));
            Ok(await sp.GetRequiredService<IRankOfferedGames>().CastAsync(night, blair, [], [], [], blair, Channel.SignedIn, Ct, anyGame: true));
        });

        const string organise = "Organise: 7 of 8 have picked";
        const string members = "Members: 10 members · 6 new";
        string[] unset = ["Past nights: Last: Mon 4 March, 1 table", "My account: BGG username not set"];
        string[] danas = ["Past nights: Last: Mon 4 March, 1 table", "My account: BGG username: dana_plays"];
        string[] admin = ["Email: Email is off", "Backups: Weekly on Tuesday · kept 30 days", "System admins: 1 system admin"];

        string[] voting = ["8 coming · sign-up & voting open until DDDD HH:mm", "Nights: 2 open now"];
        const string table = "Your table: Out when voting closes";
        string[] organiserVoting = [organise, "Night control: Voting closes DDD HH:mm", "Build tables: Voting still open: drafts only", members];
        await SaysAsync(alex, [.. voting, "Your picks: 2 of 3 picked · change until DDD HH:mm", table, .. unset, .. organiserVoting, .. admin]);
        // Someone on any game has chosen, and the line doesn't count their picks.
        await SaysAsync(blair, [.. voting, "Your picks: Change until picking closes", table, .. unset, .. organiserVoting]);
        await SaysAsync(casey, [.. voting, "Your picks: 2 of 3 picked · change until DDD HH:mm", table, .. unset]);
        await SaysAsync(dana, [.. voting, "Your picks: 3 of 3 picked · change until DDD HH:mm", table, .. danas]);

        await UseAsync(async sp =>
        {
            var phases = sp.GetRequiredService<IControlPhases>();
            Ok(await phases.ExtendAsync(night, "Voting", null, alex, Ct));
        });
        string[] byHand = ["8 coming · sign-up & voting open until an organiser closes it", "Nights: 2 open now"];
        await SaysAsync(alex, [.. byHand, "Your picks: 2 of 3 picked", table, .. unset, organise, "Build tables: Voting still open: drafts only", members, .. admin]);
        await SaysAsync(dana, [.. byHand, "Your picks: 3 of 3 picked", table, .. danas]);

        await UseAsync(async sp =>
        {
            var phases = sp.GetRequiredService<IControlPhases>();
            Ok(await phases.CloseAsync(night, "Voting", alex, Ct));
            Ok(await phases.ReopenAsync(night, "HostCall", null, alex, Ct));
        });
        string[] hostCall = ["8 coming · hosts can offer games until an organiser closes it", "Nights: 2 open now"];
        await SaysAsync(blair, [.. hostCall, "Host games: You're hosting: 2 games", table, .. unset, organise, members]);
        await SaysAsync(casey, [.. hostCall, "Host games: You're hosting: 2 games", table, .. unset]);
        await SaysAsync(dana, [.. hostCall, table, .. danas]);

        await UseAsync(async sp =>
        {
            Ok(await sp.GetRequiredService<IControlPhases>().CloseAsync(night, "HostCall", alex, Ct));
            var arrange = sp.GetRequiredService<IArrangeSeating>();
            Ok(await arrange.BuildAsync(night, "Borda", null, alex, Ct));
            Ok(await arrange.PublishAsync(night, alex, Ct));
        });
        string[] tablesOut = ["8 coming · tables are out", "Nights: 1 open now"];
        await SaysAsync(alex, [.. tablesOut, await TableAsync(night, alex), .. unset, organise, "Build tables: Tables published", members, .. admin]);
        await SaysAsync(dana, [.. tablesOut, await TableAsync(night, dana), .. danas]);

        await UseAsync(async sp =>
        {
            foreach (var coming in await sp.GetRequiredService<IGameNightQueries>().GetUpcomingAsync(Ct))
            {
                Ok(await sp.GetRequiredService<IScheduleNights>().CancelAsync(coming.Id, alex, Ct));
            }
        });
        await SaysAsync(alex, ["No game night is scheduled yet.", .. unset, "Members: 10 members", .. admin]);
        await SaysAsync(dana, ["No game night is scheduled yet.", .. danas]);
    }

    [Fact]
    public async Task Home_asks_once_for_the_frame_and_once_for_its_content_and_first_whether_a_remembered_link_is_current()
    {
        PersonId alex = default, dana = default;
        await UseAsync(async sp =>
        {
            var accounts = await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct);
            (alex, dana) = (accounts.Single(p => p.DisplayName == "Alex Organiser").Id, accounts.Single(p => p.DisplayName == "Dana Player").Id);
        });
        Assert.Equal(2, await CallsAsync(alex, null));
        Assert.Equal(2, await CallsAsync(dana, null));
        Assert.Equal(2, await CallsAsync(null, null));

        var link = "";
        await UseAsync(async sp =>
        {
            var clubLink = sp.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>();
            link = await clubLink.GetTokenAsync(Ct);
        });
        Assert.Equal(3, await CallsAsync(null, link));
    }

    /// <summary>How many calls to the app's own API the server's first drawing of Home makes, as the page reports; for a browser that came through the link before it was reset, when given one.</summary>
    private async Task<int> CallsAsync(PersonId? who, string? link)
    {
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(app.BaseUrl) };
        if (who is { } person)
        {
            using var signedIn = await http.PostAsync(new Uri($"/dev/sign-in/{person.Value}", UriKind.Relative), null, Ct);
        }

        if (link is not null)
        {
            using var through = await http.GetAsync(new Uri($"/n/{Uri.EscapeDataString(link)}", UriKind.Relative), Ct);
            await UseAsync(async sp =>
            {
                var alex = (await sp.GetRequiredService<IPeopleQueries>().GetAccountsAsync(Ct)).Single(p => p.DisplayName == "Alex Organiser").Id;
                Ok(await sp.GetRequiredService<GameKnights.Membership.Contracts.IClubLink>().ResetAsync(alex, Ct));
            });
        }

        using var home = await http.GetAsync(new Uri("/", UriKind.Relative), Ct);
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        return int.Parse(Regex.Match(string.Join(",", home.Headers.GetValues("Server-Timing")), @"desc=""(\d+) calls""").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private async Task SaysAsync(PersonId who, string[] expected) => Assert.Equal(expected, Said(await HomeAsync(who)));

    private async Task<string> TableAsync(GameNightId night, PersonId who)
    {
        var line = "";
        await UseAsync(async sp =>
        {
            var table = (await sp.GetRequiredService<ISeatingQueries>().GetTableOfAsync(night, who, Ct))!;
            var game = (await sp.GetRequiredService<GameKnights.Library.Contracts.IGameQueries>().GetAsync(table.GameId, Ct))!;
            line = $"Your table: Table {table.TableNo}: {game.Name}";
        });
        return line;
    }

    private async Task UseAsync(Func<IServiceProvider, Task> act)
    {
        using var scope = app.Services.CreateScope();
        await act(scope.ServiceProvider);
    }

    private static T Ok<T>(Result<T> r) => r.IsSuccess ? r.Value! : throw new InvalidOperationException(r.Refusal!.Message);

    /// <summary>The line under the next night, and each tile's own line of what is true now, after the tile's name.</summary>
    private static IEnumerable<string> Said(string html)
    {
        foreach (Match facts in Regex.Matches(html, """<p class="hm-facts">(.*?)</p>""", RegexOptions.Singleline))
        {
            yield return Words(facts.Groups[1].Value);
        }

        foreach (Match tile in Regex.Matches(html, """<strong>([^<]*)</strong><span>[^<]*</span>\s*<span class="hm-status(?:-strong)?">(.*?)</span>""", RegexOptions.Singleline))
        {
            yield return $"{Words(tile.Groups[1].Value)}: {Words(tile.Groups[2].Value)}";
        }
    }

    /// <summary>The words alone, with a time that depends on today as its shape: "Sunday 20:00" is DDDD HH:mm, "Sun 20:00" DDD HH:mm.</summary>
    private static string Words(string html)
    {
        var words = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim();
        words = Regex.Replace(words, @"\b[A-Z][a-z]+day \d\d:\d\d", "DDDD HH:mm");
        return Regex.Replace(words, @"\b(Mon|Tue|Wed|Thu|Fri|Sat|Sun) \d\d:\d\d", "DDD HH:mm");
    }

    /// <summary>Home as the server first draws it for this person.</summary>
    private async Task<string> HomeAsync(PersonId who)
    {
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { BaseAddress = new Uri(app.BaseUrl) };
        using var signedIn = await http.PostAsync(new Uri($"/dev/sign-in/{who.Value}", UriKind.Relative), null, Ct);
        var html = await http.GetStringAsync(new Uri("/", UriKind.Relative), Ct);
        return Regex.Replace(html, "<!--.*?-->", "", RegexOptions.Singleline);
    }
}
