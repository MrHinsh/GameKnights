using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Api.Screens;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Endpoints;

/// <summary>contracts/http-api.md "Members": nominations (game search is the Library API's).</summary>
public static class NominationEndpoints
{
    /// <summary>
    /// A nomination by BGG id (loaded from BGG and saved if needed), a club game by id, or a game not on BGG (FR-012d). Number
    /// (FR-019): which of the host's games it is; one in use replaces the game there, left out it is the lowest free one.
    /// </summary>
    public sealed record NominateBody(int? BggId, bool Preferred, int? MinPlayers, int? MaxPlayers, Guid? GameId = null, OwnGameInput? NotOnBgg = null, int? Number = null)
    {
        public GameChoiceInput Choice => new(BggId, GameId, NotOnBgg);
    }

    /// <summary>The players a nomination runs for (FR-037).</summary>
    public sealed record PlayersBody(int MinPlayers, int MaxPlayers);

    /// <summary>An expansion from BGG's list (BggId) or free text (BggId null).</summary>
    public sealed record ExpansionBody(int? BggId, string Name);

    /// <summary>How the game is learned (FR-012b): WatchVideo, WillingToTeach or MustWatchVideo.</summary>
    public sealed record TeachingBody(string Teaching);

    /// <summary>The host's table-teach switch (FR-046a, T221): true or false; null goes back to the club's policy.</summary>
    public sealed record TableTeachBody(bool? On);

    /// <summary>The host's tutorial link (FR-012a); empty or null clears it.</summary>
    public sealed record TutorialBody(string? TutorialLink);

    public static IEndpointRouteBuilder MapNominationEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Members").DisableAntiforgery();

        // Every answer here is the host's nominations. includePoints adds each game's points so far, how many need a teach
        // for it and the club's table-teach default.
        api.MapGet("/game-nights/{id:guid}/host-call", async (Guid id, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(new GameNightId(id), includePoints == true, ct)));

        api.MapPost("/game-nights/{id:guid}/nominations", async (Guid id, NominateBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.NominateAsync(new GameNightId(id), body.Choice, body.Preferred, body.MinPlayers, body.MaxPlayers, body.Number, includePoints == true, ct)));

        // An organiser acting for a chosen member (proxy, audited), at any time (M21; NM-17).
        api.MapPost("/game-nights/{id:guid}/nominations/for/{personId:guid}", async (Guid id, Guid personId, NominateBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.NominateForMemberAsync(new GameNightId(id), new PersonId(personId), body.Choice, body.Preferred, body.MinPlayers, body.MaxPlayers, body.Number, includePoints == true, ct)));

        api.MapDelete("/game-nights/{id:guid}/nominations/for/{personId:guid}/{nid:guid}", async (Guid id, Guid personId, Guid nid, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawForMemberAsync(new GameNightId(id), new PersonId(personId), nid, includePoints == true, ct)));

        // Its host changes a game they added that is not on BGG (FR-012d).
        api.MapPut("/game-nights/{id:guid}/games/{gameId:guid}", async (Guid id, Guid gameId, OwnGameInput body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.EditGameAsync(new GameNightId(id), gameId, body, includePoints == true, ct)));

        api.MapDelete("/game-nights/{id:guid}/nominations/{nid:guid}", async (Guid id, Guid nid, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.WithdrawAsync(new GameNightId(id), nid, includePoints == true, ct)));

        api.MapPost("/game-nights/{id:guid}/nominations/{nid:guid}/preferred", async (Guid id, Guid nid, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.MarkPreferredAsync(new GameNightId(id), nid, includePoints == true, ct)));

        api.MapGet("/host-call", async (bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.GetAsync(includePoints == true, ct)));

        api.MapPut("/game-nights/{id:guid}/nominations/{nid:guid}/players", async (Guid id, Guid nid, PlayersBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.SetPlayersAsync(new GameNightId(id), nid, body.MinPlayers, body.MaxPlayers, includePoints == true, ct)));

        api.MapPost("/game-nights/{id:guid}/nominations/{nid:guid}/expansions", async (Guid id, Guid nid, ExpansionBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.AddExpansionAsync(new GameNightId(id), nid, body.BggId, body.Name, includePoints == true, ct)));

        api.MapDelete("/game-nights/{id:guid}/nominations/{nid:guid}/expansions", async (Guid id, Guid nid, string name, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.RemoveExpansionAsync(new GameNightId(id), nid, name, includePoints == true, ct)));

        api.MapPut("/game-nights/{id:guid}/nominations/{nid:guid}/teaching", async (Guid id, Guid nid, TeachingBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.SetTeachingAsync(new GameNightId(id), nid, body.Teaching, includePoints == true, ct)));

        api.MapPut("/game-nights/{id:guid}/nominations/{nid:guid}/table-teach", async (Guid id, Guid nid, TableTeachBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.SetTableTeachAsync(new GameNightId(id), nid, body.On, includePoints == true, ct)));

        api.MapPut("/game-nights/{id:guid}/nominations/{nid:guid}/tutorial", async (Guid id, Guid nid, TutorialBody body, bool? includePoints, HostCallScreen s, CancellationToken ct) =>
            Http.From(await s.SetTutorialLinkAsync(new GameNightId(id), nid, body.TutorialLink, includePoints == true, ct)));

        // The same through the club link, for a host with no account (decided 2026-12-09).
        var link = api.MapGroup("/n/{link}/nights/{nightId:guid}/host-call/{personId:guid}/nominations/{nid:guid}");
        link.MapPut("/teaching", async (string link, Guid nightId, Guid personId, Guid nid, TeachingBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SetTeachingAsync(link, nightId, personId, nid, body.Teaching, includePoints == true, ct)));
        link.MapPut("/table-teach", async (string link, Guid nightId, Guid personId, Guid nid, TableTeachBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SetTableTeachAsync(link, nightId, personId, nid, body.On, includePoints == true, ct)));
        link.MapPut("/tutorial", async (string link, Guid nightId, Guid personId, Guid nid, TutorialBody body, bool? includePoints, OpenLinkScreen s, CancellationToken ct) =>
            Http.From(await s.SetTutorialLinkAsync(link, nightId, personId, nid, body.TutorialLink, includePoints == true, ct)));

        return app;
    }
}
