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

    /// <summary>A table's players and its host; with <see cref="HostId"/> left out, the host stays.</summary>
    public sealed record TableBody(Guid? HostId, int MinPlayers, int MaxPlayers);

    public sealed record RegistrationBody(bool Registered);

    /// <summary>The offers (nominations) that run, by id.</summary>
    public sealed record GamesThatRunBody(IReadOnlyList<Guid> OfferIds);

    /// <summary>The table building strategy to run (ByHand, Borda or Stv) and the organiser's number of games, or null for the strategy to propose one.</summary>
    public sealed record BuildBody(string Strategy, int? GamesToRun = null);

    /// <summary>The number of games to run; null clears it.</summary>
    public sealed record GamesToRunBody(int? Count);

    /// <summary>Points for 1st, 2nd and 3rd, and for OK; an empty body returns the night to the club's points.</summary>
    public sealed record PointsBody(IReadOnlyList<decimal>? PerRank, decimal? Ok)
    {
        public PointsPerRank? ToPoints() => PerRank is { Count: 3 } r && Ok is { } ok ? new PointsPerRank(r[0], r[1], r[2], ok) : null;
    }

    /// <summary>An offer (nomination) by id.</summary>
    public sealed record OfferBody(Guid OfferId);

    public static IEndpointRouteBuilder MapSeatingEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/game-nights/{id:guid}").WithTags("Organisers").DisableAntiforgery();

        g.MapGet("/seating/voters", async (Guid id, SeatingScreen s, CancellationToken ct) =>
        {
            var r = await s.GetAsync(new GameNightId(id), ct);
            return Http.From(r.Ok ? ApiResult<BuildTablesView>.Success(r.Value!.Build) : r.As<BuildTablesView>());
        });

        g.MapGet("/seating/analyses", async (Guid id, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.AnalysesAsync(new GameNightId(id), ct)));

        g.MapPut("/seating/games-that-run", async (Guid id, GamesThatRunBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SetGamesThatRunAsync(new GameNightId(id), body.OfferIds, ct)));

        g.MapPost("/seating/build", async (Guid id, BuildBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.BuildAsync(new GameNightId(id), body.Strategy, body.GamesToRun, ct)));

        g.MapPost("/seating/proposals", async (Guid id, BuildBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.ProposeAsync(new GameNightId(id), body.Strategy, body.GamesToRun, ct)));

        g.MapPost("/seating/proposals/{pid:guid}/adopt", async (Guid id, Guid pid, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.AdoptAsync(new GameNightId(id), pid, ct)));

        g.MapPut("/seating/games-to-run", async (Guid id, GamesToRunBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SetGamesToRunAsync(new GameNightId(id), body.Count, ct)));

        g.MapPut("/seating/points", async (Guid id, PointsBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SetPointsAsync(new GameNightId(id), body.ToPoints(), ct)));

        g.MapPost("/seating/tables", async (Guid id, OfferBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.AddTableAsync(new GameNightId(id), body.OfferId, ct)));

        g.MapDelete("/seating/tables/{tableNo:int}", async (Guid id, int tableNo, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.RemoveTableAsync(new GameNightId(id), tableNo, ct)));

        g.MapPut("/seating/tables/{tableNo:int}/game", async (Guid id, int tableNo, OfferBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SwapGameAsync(new GameNightId(id), tableNo, body.OfferId, ct)));

        g.MapPost("/seating/tables/{tableNo:int}/first-choices", async (Guid id, int tableNo, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.SeatFirstChoicesAsync(new GameNightId(id), tableNo, ct)));

        // Build tables' History (T280, M138): every build of the night's draft, newest first, and restoring one.
        g.MapGet("/seating/builds", async (Guid id, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.BuildsAsync(new GameNightId(id), ct)));

        g.MapPost("/seating/builds/{bid:guid}/restore", async (Guid id, Guid bid, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.RestoreBuildAsync(new GameNightId(id), bid, ct)));

        g.MapGet("/seating/draft", async (Guid id, SeatingScreen s, CancellationToken ct) => Http.From(await s.GetAsync(new GameNightId(id), ct)));

        g.MapPut("/seating/draft", async (Guid id, SeatBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(body.TableNo is { } table
                ? await s.SeatAsync(new GameNightId(id), new PersonId(body.PersonId), table, ct)
                : await s.UnseatAsync(new GameNightId(id), new PersonId(body.PersonId), ct)));

        g.MapPut("/seating/draft/tables/{tableNo:int}", async (Guid id, int tableNo, TableBody body, SeatingScreen s, CancellationToken ct) =>
            Http.From(await s.OverrideTableAsync(new GameNightId(id), tableNo, body.HostId is { } host ? new PersonId(host) : null, body.MinPlayers, body.MaxPlayers, ct)));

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
