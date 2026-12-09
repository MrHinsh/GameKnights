using GameKnights.Seating.Contracts;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;
using GameKnights.Selection.Contracts;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md "Organisers" (scores, seating, publish, overrides) and "Read-only tables link".</summary>
public static class SeatingEndpoints
{
    /// <summary>Seat a person at a table, or unseat them when <see cref="TableNo"/> is null.</summary>
    public sealed record SeatBody(Guid PersonId, int? TableNo);

    public sealed record TableBody(Guid HostId, int MinPlayers, int MaxPlayers);

    public sealed record RegistrationBody(bool Registered);

    /// <summary>The offers (nominations) that run, by id.</summary>
    public sealed record GamesThatRunBody(IReadOnlyList<Guid> OfferIds);

    /// <summary>The table building strategy to run (ByHand, Borda or Stv) and the organiser's number of games, or null for the strategy to propose one.</summary>
    public sealed record BuildBody(string Strategy, int? GamesToRun = null);

    public static IEndpointRouteBuilder MapSeatingEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/game-nights/{id:guid}").WithTags("Organisers").DisableAntiforgery();

        g.MapGet("/seating/voters", async (Guid id, SeatingScreen s, CancellationToken ct) =>
        {
            var r = await s.GetAsync(new GameNightId(id), ct);
            return Http.From(r.Ok ? ApiResult<BuildTablesView>.Success(r.Value!.Build) : ApiResult<BuildTablesView>.Fail(r.Code!, r.Message!));
        });

        g.MapPut("/seating/games-that-run", async (Guid id, GamesThatRunBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SetGamesThatRunAsync(new GameNightId(id), body.OfferIds, ct)));

        g.MapPost("/seating/build", async (Guid id, BuildBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.BuildAsync(new GameNightId(id), body.Strategy, body.GamesToRun, ct)));

        g.MapGet("/seating/draft", async (Guid id, SeatingScreen s, CancellationToken ct) => Http.From(await s.GetAsync(new GameNightId(id), ct)));

        g.MapPut("/seating/draft", async (Guid id, SeatBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(body.TableNo is { } table
                ? await s.SeatAsync(new GameNightId(id), new PersonId(body.PersonId), table, ct)
                : await s.UnseatAsync(new GameNightId(id), new PersonId(body.PersonId), ct)));

        g.MapPut("/seating/draft/tables/{tableNo:int}", async (Guid id, int tableNo, TableBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.OverrideTableAsync(new GameNightId(id), tableNo, new PersonId(body.HostId), body.MinPlayers, body.MaxPlayers, ct)));

        g.MapPost("/seating/publish", async (Guid id, SeatingScreen s, CancellationToken ct) => Http.From(await s.PublishAsync(new GameNightId(id), ct)));

        g.MapPut("/registrations/{personId:guid}", async (Guid id, Guid personId, RegistrationBody body, OrganiserOverrides o, CancellationToken ct) =>
            Http.From(await o.SetRegistrationAsync(new GameNightId(id), new PersonId(personId), body.Registered, ct)));

        g.MapPut("/ballots/{personId:guid}", async (Guid id, Guid personId, BallotInput body, OrganiserOverrides o, CancellationToken ct) =>
            Http.From(await o.SetBallotAsync(new GameNightId(id), new PersonId(personId), body, ct)));

        app.MapGet("/api/seating/current", async (SeatingScreen s, CancellationToken ct) => Http.From(await s.GetCurrentAsync(ct)))
            .WithTags("Organisers");

        return app;
    }
}
