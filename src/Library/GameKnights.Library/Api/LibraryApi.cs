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
/// contracts/http-api.md "Members": game search (cached games, then BGG), the club's Collection (board 21),
/// and a member's own BGG want-to-play list and collection sync (board 22).
/// </summary>
public static class LibraryApi
{
    public static IEndpointRouteBuilder MapLibraryApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Members").DisableAntiforgery();

        api.MapGet("/games/search", async (string q, string[]? gameTypes, string? sort, IFindAGame find, IClubCollection collection, ICurrentMember current, CancellationToken ct) =>
            Http.From(await SearchAsync(find, collection, current, q, gameTypes, sort, ct)));

        // complexity, owner and mechanism repeat for several values (a game matches any); one value works as before.
        api.MapGet("/collection", async (string? name, string[]? complexity, Guid[]? owner, string[]? mechanism, string[]? gameTypes, int? page, string? sort, IClubCollection collection, ICurrentMember current, CancellationToken ct) =>
            Http.From(await GetCollectionAsync(collection, current, CollectionQuery.Filter(name, complexity, owner, mechanism, page, gameTypes, sort), ct)));

        api.MapGet("/me/want-to-play", async (IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct) =>
            Http.From(await GetMyWantToPlayAsync(collection, sync, current, account, ct)));

        api.MapPost("/me/bgg-collection/sync", async (IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct) =>
            Http.From(await SyncMyCollectionAsync(collection, sync, current, account, ct)));

        return app;
    }

    private static ApiResult<T> MembersOnly<T>(string message) => ApiResult<T>.Fail("members-only", message);

    private static async Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchAsync(IFindAGame find, IClubCollection collection, ICurrentMember current, string query, string[]? gameTypes, string? sort, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is null)
        {
            return MembersOnly<IReadOnlyList<GameSearchHitView>>("Sign in as a club member to nominate games.");
        }

        var hits = await find.SearchAsync(query, ct);
        return hits.IsSuccess
            ? ApiResult<IReadOnlyList<GameSearchHitView>>.Success(GameSearchHitView.Sorted(await ClubInterestView.AddToAsync(collection, GameSearchHitView.OfTypes(hits.Value!.Select(GameSearchHitView.From).ToList(), gameTypes), ct), sort))
            : ApiResult<IReadOnlyList<GameSearchHitView>>.Fail(hits.Refusal!);
    }

    private static async Task<ApiResult<CollectionPageView>> GetCollectionAsync(IClubCollection collection, ICurrentMember current, CollectionFilter filter, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is null)
        {
            return MembersOnly<CollectionPageView>("Sign in as a club member to see the club's collection.");
        }

        return ApiResult<CollectionPageView>.Success(CollectionPageView.From(await collection.GetPageAsync(filter, ct), ClubCollection.Bands, ClubCollection.Band));
    }

    private static async Task<ApiResult<MyWantToPlayView>> GetMyWantToPlayAsync(IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return MembersOnly<MyWantToPlayView>("Sign in to see your want-to-play list.");
        }

        return ApiResult<MyWantToPlayView>.Success(MyWantToPlayView.From(await sync.GetStatusAsync(me, ct), await collection.WantToPlayOfAsync(me, ct))
            .ShownTo((await account.GetAsync(me, ct))?.BggUsername));
    }

    private static async Task<ApiResult<MyWantToPlayView>> SyncMyCollectionAsync(IClubCollection collection, ISyncMemberCollections sync, ICurrentMember current, IMyAccount account, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return MembersOnly<MyWantToPlayView>("Sign in to read your BGG collection again.");
        }

        var queued = await sync.RequestAsync(me, ct);
        return queued.IsSuccess
            ? ApiResult<MyWantToPlayView>.Success(MyWantToPlayView.From(queued.Value, await collection.WantToPlayOfAsync(me, ct))
                .ShownTo((await account.GetAsync(me, ct))?.BggUsername))
            : ApiResult<MyWantToPlayView>.Fail(queued.Refusal!);
    }
}
