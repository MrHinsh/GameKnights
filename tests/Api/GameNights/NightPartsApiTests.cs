using System.Text.Json;

namespace GameKnights.Tests.Api.GameNights;

/// <summary>A night gives its waiting list, its tables, the marks it takes and how it is presented only when asked, each on its own.</summary>
public sealed class NightPartsApiTests(ApiApp app) : IClassFixture<ApiApp>
{
    private static readonly string[] Parts =
        ["callerIsWaiting", "callerMayWait", "nightPresentation", "showNoMarks", "showOkMarks", "tables", "waitingList"];

    private static string[] Given(JsonElement night) => [.. Parts.Where(p => night.TryGetProperty(p, out _))];

    [Fact]
    [Covers("GET", "/api/n/{link}/nights/{nightId:guid}/")]
    [Covers("GET", "/api/me/nights/{id:guid}")]
    public async Task A_part_of_a_night_is_given_only_when_asked_for()
    {
        foreach (var night in new[] { $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}", $"/api/me/nights/{app.Night.Value}" })
        {
            var plain = await app.Member.Get(night).Ok();
            Assert.Empty(Given(plain));
            // The club's setting for the view switch, who is coming and the games are always given.
            Assert.True(plain.GetProperty("offerNightPresentationChoice").GetBoolean());
            Assert.NotEqual(0, plain.GetProperty("participants").GetArrayLength());
            Assert.NotEqual(0, plain.GetProperty("offeredGames").GetArrayLength());

            Assert.Equal(["callerIsWaiting", "callerMayWait", "waitingList"], Given(await app.Member.Get($"{night}?includeWaitingList=true").Ok()));
            Assert.Equal(["showNoMarks", "showOkMarks"], Given(await app.Member.Get($"{night}?includeShownMarks=true").Ok()));
            Assert.Equal(["nightPresentation"], Given(await app.Member.Get($"{night}?includeNightPresentation=true").Ok()));
            // None are published, so there are none to give.
            Assert.Empty(Given(await app.Member.Get($"{night}?includeTables=true").Ok()));
        }

        // Beside a filter of the offered games too.
        Assert.Equal(["showNoMarks", "showOkMarks"], Given(await app.Member.Get($"/api/me/nights/{app.Night.Value}?players=4&includeShownMarks=true").Ok()));
    }

    /// <summary>What Sheet view reads for itself, so a night opened in it leaves out.</summary>
    private static readonly string[] LeftToSheetView = ["registered", "offeredGames", "registeredPeople", "participants", "waitingList", "callerIsWaiting", "callerMayWait"];

    [Fact]
    public async Task A_night_opened_as_the_whole_night_gives_its_heading_alone_and_opened_guided_the_night_with_its_waiting_list()
    {
        var night = $"/api/n/{Uri.EscapeDataString(app.ClubLink)}/nights/{app.Night.Value}";
        var plain = await app.Member.Get(night).Ok();
        Assert.False(plain.TryGetProperty("opensAs", out _));

        var guided = await app.Member.Get($"{night}?openAs=guided").Ok();
        Assert.Equal("guided", guided.GetProperty("opensAs").GetString());
        Assert.All(LeftToSheetView, field => Assert.True(guided.TryGetProperty(field, out _), field));

        var whole = await app.Member.Get($"{night}?openAs=whole-night").Ok();
        Assert.Equal("whole-night", whole.GetProperty("opensAs").GetString());
        Assert.All(LeftToSheetView, field => Assert.False(whole.TryGetProperty(field, out _), field));
        foreach (var field in new[] { "clubName", "date", "startTime", "closingTime", "venue", "capacity", "phases", "mode", "cancelled", "tableCount" })
        {
            Assert.Equal(guided.GetProperty(field).GetRawText(), whole.GetProperty(field).GetRawText());
        }

        // As the caller chose, which is said without asking for it.
        foreach (var own in new[] { "whole-night", "guided" })
        {
            await app.Member.Put("/api/me/night-presentation", new { nightPresentation = own }).NoContent();
            Assert.Equal(own, (await app.Member.Get($"{night}?openAs=default").Ok()).GetProperty("opensAs").GetString());
        }
    }

    [Fact]
    public async Task The_tools_ask_for_what_they_show()
    {
        var ct = TestContext.Current.CancellationToken;
        var api = ToolApi.For(app.Member);

        var night = await GameKnights.GameNights.Mcp.NightTools.GetNight(api, app.Night.Value, ct: ct);
        Assert.NotNull(night.WaitingList);
        Assert.NotNull(night.CallerIsWaiting);
        Assert.NotNull(night.CallerMayWait);
        Assert.NotNull(night.ShowOkMarks);
        Assert.NotNull(night.ShowNoMarks);
        Assert.NotNull(night.NightPresentation);

        var whole = await GameKnights.Selection.Mcp.DemocracyNightTools.GetDemocracyNight(api, app.Night.Value, ct);
        Assert.NotNull(whole.Refusals);
        Assert.NotNull(whole.NightPresentation);

        // The marks the night takes, with and without a filter of the games.
        Assert.True((await GameKnights.Selection.Mcp.GameChoiceTools.ListOfferedGames(api, app.Night.Value, ct: ct)).OkMarks);
        Assert.True((await GameKnights.Selection.Mcp.GameChoiceTools.ListOfferedGames(api, app.Night.Value, players: 4, ct: ct)).OkMarks);
    }
}
