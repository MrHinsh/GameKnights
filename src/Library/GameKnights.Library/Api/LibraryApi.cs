using GameKnights.Library.Application;
using GameKnights.Library.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.Library.Api;

/// <summary>
/// contracts/http-api.md "Members": game search (the club's own games, then BGG), the club's Collection (board 21),
/// and a member's own BGG want-to-play list and collection sync (board 22).
/// </summary>
public static class LibraryApi
{
    public static IEndpointRouteBuilder MapLibraryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Members").DisableAntiforgery();

        api.MapGet("/games/search", async (string q, string[]? gameTypes, string? sort, bool? clubGamesOnly, bool? otherBggGamesOnly, IFindAGame find, IClubCollection collection, ICollectionAccess access, ICurrentMember current, CancellationToken ct) =>
            Http.From(await SearchAsync(find, collection, access, current, q, gameTypes, sort, clubGamesOnly ?? false, otherBggGamesOnly ?? false, ct)));

        // complexity, owner and mechanism repeat for several values (a game matches any); one value works as before.
        // FR-101-6, FR-312-2: search (as name), pageSize (25 or 50), players and playTime (short, medium or long), all
        // optional; with none, the page of 24 as before. matching is how many games match. The mechanisms and the owners to
        // filter by come only when includeMechanisms and includeOwners ask.
        api.MapGet("/collection", async (string? name, string? search, string[]? complexity, Guid[]? owner, string[]? mechanism, string[]? gameTypes, int? page, int? pageSize, string? sort, int? players, string? playTime, string? link, bool? includeMechanisms, bool? includeOwners, IClubCollection collection, ICollectionAccess access, CancellationToken ct) =>
        {
            if (await access.CheckAsync(link, ct) is { } refused)
            {
                return Http.From(ApiResult<CollectionPageView>.Fail(refused));
            }

            if (pageSize is { } size && size is not (25 or 50))
            {
                return Http.From(ApiResult<CollectionPageView>.Fail(WrongPageSize));
            }

            return MinutesOf(playTime, out var minutes) is { } wrong
                ? Http.From(ApiResult<CollectionPageView>.Fail(wrong))
                : Http.From(ApiResult<CollectionPageView>.Success(CollectionPageView.From(await collection.GetPageAsync(
                    CollectionQuery.Filter(string.IsNullOrWhiteSpace(search) ? name : search, complexity, owner, mechanism, page, gameTypes, sort)
                        with { Players = players, MaxMinutes = minutes, Size = pageSize }, includeMechanisms == true, includeOwners == true, ct),
                    ClubCollection.Complexities, WeightBands.Of)));
        });

        // How many games the same filters would show, with none of them read.
        api.MapGet("/collection/count", async (string? name, string? search, string[]? complexity, Guid[]? owner, string[]? mechanism, string[]? gameTypes, int? players, string? playTime, string? link, IClubCollection collection, ICollectionAccess access, CancellationToken ct) =>
        {
            if (await access.CheckAsync(link, ct) is { } refused)
            {
                return Http.From(ApiResult<CollectionCountView>.Fail(refused));
            }

            return MinutesOf(playTime, out var minutes) is { } wrong
                ? Http.From(ApiResult<CollectionCountView>.Fail(wrong))
                : Http.From(ApiResult<CollectionCountView>.Success(new(await collection.CountMatchingAsync(
                    CollectionQuery.Filter(string.IsNullOrWhiteSpace(search) ? name : search, complexity, owner, mechanism, page: null, gameTypes)
                        with { Players = players, MaxMinutes = minutes }, ct))));
        });

        // Every game on members' BGG want-to-play lists, games nobody owns included, most wanted first and then by name.
        api.MapGet("/want-to-play", async (string? link, string? search, int? page, int? pageSize, IClubCollection collection, ICollectionAccess access, CancellationToken ct) =>
            Http.From(await GetClubWantToPlayAsync(collection, access, link, search, page, pageSize, ct)));

        // Both give the list's games only when includeGames asks.
        api.MapGet("/me/want-to-play", async (bool? includeGames, IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct) =>
            Http.From(await GetMyWantToPlayAsync(collection, sync, current, account, includeGames == true, ct)));

        api.MapPost("/me/bgg-collection/sync", async (bool? includeGames, IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct) =>
            Http.From(await SyncMyCollectionAsync(collection, sync, current, account, includeGames == true, ct)));

        return app;
    }

    private static readonly Refusal WrongPageSize = Refuse.Invalid("page-size", "A page is 25 or 50 rows.");

    /// <summary>The most minutes a playing time allows (null for any), or why it is not one.</summary>
    private static Refusal? MinutesOf(string? playTime, out int? minutes)
    {
        minutes = CollectionQuery.PlayTimeMinutes(playTime);
        return !string.IsNullOrWhiteSpace(playTime) && minutes is null ? Refuse.Invalid("play-time-invalid", "Playing time is short, medium or long.") : null;
    }

    private static ApiResult<T> MembersOnly<T>(string message) => ApiResult<T>.Fail("members-only", message);

    private static async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchAsync(IFindAGame find, IClubCollection collection, ICollectionAccess access, ICurrentMember current, string query, string[]? gameTypes, string? sort, bool clubGamesOnly, bool otherBggGamesOnly, CancellationToken ct)
    {
        // Each hit says who owns the game and who wants to play it, so this is for the same people as the collection.
        if (await current.GetPersonIdAsync() is null || await access.CheckAsync(null, ct) is not null)
        {
            return MembersOnly<IReadOnlyList<GameSearchHitView>>("Sign in as a club member to nominate games.");
        }

        var hits = await find.SearchAsync(query, clubGamesOnly, otherBggGamesOnly, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(GameSearchHitView.Sorted(await ClubInterestView.AddToAsync(collection, GameSearchHitView.OfTypes(hits.Value!.Select(GameSearchHitView.From).ToList(), gameTypes), ct), sort))
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!);
    }

    private static async Task<ApiResult<ClubWantToPlayView>> GetClubWantToPlayAsync(
        IClubCollection collection, ICollectionAccess access, string? link, string? search, int? page, int? pageSize, CancellationToken ct)
    {
        if (await access.CheckAsync(link, ct) is { } refused)
        {
            return ApiResult<ClubWantToPlayView>.Fail(refused);
        }

        return pageSize is null or 25 or 50
            ? ApiResult<ClubWantToPlayView>.Success(ClubWantToPlayView.From(await collection.GetWantToPlayPageAsync(search, page ?? 1, pageSize ?? CollectionFilter.PageSize, ct)))
            : ApiResult<ClubWantToPlayView>.Fail(WrongPageSize);
    }

    private static async Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, bool includeGames, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return MembersOnly<MyWantToPlayView>("Sign in to see your want-to-play list.");
        }

        return ApiResult<MyWantToPlayView>.Success(MyWantToPlayView.From(await sync.GetStatusAsync(me, ct), includeGames ? await collection.WantToPlayOfAsync(me, ct) : null)
            .ShownTo((await account.GetAsync(me, ct))?.BggUsername));
    }

    private static async Task<ApiResult<MyWantToPlayView>> SyncMyCollectionAsync(IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, bool includeGames, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return MembersOnly<MyWantToPlayView>("Sign in to read your BGG collection again.");
        }

        var queued = await sync.RequestAsync(me, ct);
        return queued.IsSuccess
            ? ApiResult<MyWantToPlayView>.Success(MyWantToPlayView.From(queued.Value, includeGames ? await collection.WantToPlayOfAsync(me, ct) : null)
                .ShownTo((await account.GetAsync(me, ct))?.BggUsername))
            : ApiResult<MyWantToPlayView>.Fail(queued.Refusal!);
    }
}
