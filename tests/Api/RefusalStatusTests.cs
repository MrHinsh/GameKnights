using System.Net;
using GameKnights.Seating.Contracts;

namespace GameKnights.Tests.Api;

/// <summary>
/// A refusal answers with its kind's status (409 conflict, 404 not found) even when its code is not in the API's
/// own list: contracts/http-api.md documents 409 <c>one-game-per-host</c>, 404 <c>table-not-found</c> and 409 for a
/// Keep-apart pair that exists or names one person twice. They all answered 400 before.
/// </summary>
public sealed class RefusalStatusTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    public async Task A_conflict_answers_409_and_a_missing_thing_404()
    {
        var games = (await app.Organiser.Get($"{N}/seating/voters").Ok<BuildTablesView>()).Games;
        var catan = games.Single(g => g.GameName.StartsWith("CATAN", StringComparison.OrdinalIgnoreCase)).OfferId;
        var splendor = games.Single(g => g.GameName.StartsWith("Splendor", StringComparison.OrdinalIgnoreCase)).OfferId;

        await app.Organiser.Put($"{N}/seating/games-that-run", new { offerIds = new[] { catan, splendor } })
            .Refused(HttpStatusCode.Conflict, "one-game-per-host");
        await app.Organiser.Post($"{N}/seating/tables/42/first-choices").Refused(HttpStatusCode.NotFound, "table-not-found");
        await app.Organiser.Post($"{N}/seating/proposals/{Guid.NewGuid()}/adopt").Refused(HttpStatusCode.NotFound, "proposal-not-found");

        var gus = app.NameOnly["Gus"].Value;
        await app.Organiser.Post("/api/seating/placement-rules/KeepApart/pairs", new KeepApartPairInput(gus, gus))
            .Refused(HttpStatusCode.Conflict, "same-person");
    }

    [Fact]
    public async Task A_refusal_without_a_listed_code_or_kind_is_still_400()
    {
        await app.Organiser.Post($"{N}/seating/build", new { strategy = "NoSuchMethod" }).Refused(HttpStatusCode.BadRequest, "strategy-unavailable");
    }
}
