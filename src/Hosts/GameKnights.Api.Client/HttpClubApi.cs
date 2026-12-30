using GameKnights.Api.Client.Screens;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using System.Net.Http.Json;
using System.Text.Json;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel.LiveUpdates;

namespace GameKnights.Api.Client;

/// <summary>
/// The typed client over the API's HTTP operations (described at /openapi/v1.json). Failures come back
/// as the API's problem details: the "code" extension and the title become <see cref="ApiResult{T}"/>'s
/// Code and Message. What changes on a night while a page is open arrives through the live-updates port, not HTTP.
/// </summary>
public sealed partial class HttpClubApi(HttpClient http, IApiIdentity identity, ILiveUpdates live) : IClubApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Seg(string value) => Uri.EscapeDataString(value);

    public Task<ApiResult<AttendeeNightsView>> GetAttendeeNightsAsync(string link, Guid? you = null, CancellationToken ct = default) =>
        SendAsync<AttendeeNightsView>(HttpMethod.Get, $"api/n/{Seg(link)}/nights" + (you is { } id ? $"?you={id}" : ""), null, ct);

    public Task<ApiResult<MyNameView>> GetMyNameAsync(string link, Guid? you = null, CancellationToken ct = default) =>
        SendAsync<MyNameView>(HttpMethod.Get, $"api/n/{Seg(link)}/my-name" + Query(("you", you?.ToString())), null, ct);

    public Task<ApiResult<NightTablesView>> GetNightTablesAsync(string link, Guid nightId, Guid? you = null, CancellationToken ct = default) =>
        SendAsync<NightTablesView>(HttpMethod.Get, $"api/n/{Seg(link)}/nights/{nightId}/tables" + Query(("you", you?.ToString())), null, ct);

    public Task<ApiResult<IReadOnlyList<NameSuggestion>>> SuggestNamesAsync(string link, string typed, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<NameSuggestion>>(HttpMethod.Get, $"api/n/{Seg(link)}/people/suggest?q={Uri.EscapeDataString(typed)}", null, ct);

    public Task<ApiResult<PersonView>> JoinByNameAsync(string link, string name, CancellationToken ct = default) =>
        SendAsync<PersonView>(HttpMethod.Post, $"api/n/{Seg(link)}/people", new { name }, ct);

    public Task<ApiResult<OpenLinkView>> GetNightAsync(string link, Guid nightId, NightParts? parts = null, string? openAs = null, CancellationToken ct = default) =>
        SendAsync<OpenLinkView>(HttpMethod.Get, $"api/n/{Seg(link)}/nights/{nightId}{Query([.. Of(parts), ("openAs", openAs)])}", null, ct);

    private static (string Key, string? Value)[] Of(NightParts? parts) =>
    [
        ("includeWaitingList", Asked(parts?.IncludeWaitingList)), ("includeTables", Asked(parts?.IncludeTables)),
        ("includeShownMarks", Asked(parts?.IncludeShownMarks)), ("includeNightPresentation", Asked(parts?.IncludeNightPresentation)),
    ];

    public Task<ApiResult<PersonView>> RegisterNewNameAsync(string link, Guid nightId, string name, CancellationToken ct = default) =>
        SendAsync<PersonView>(HttpMethod.Post, $"api/n/{Seg(link)}/nights/{nightId}/registrations", new { name }, ct);

    public Task<ApiResult<PersonView>> RegisterExistingAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default) =>
        SendAsync<PersonView>(HttpMethod.Post, $"api/n/{Seg(link)}/nights/{nightId}/registrations", new { personId }, ct);

    public Task<ApiResult<bool>> WithdrawAsync(string link, Guid nightId, Guid personId, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Delete, $"api/n/{Seg(link)}/nights/{nightId}/registrations/{personId}", null, ct);

    public Task<ApiResult<BallotView>> SaveBallotAsync(string link, Guid nightId, Guid personId, BallotInput ballot, CancellationToken ct = default) =>
        SendAsync<BallotView>(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/ballots/{personId}", ballot, ct);

    /// <summary>One request on a host's nominations, by its path, with the points when asked for.</summary>
    private Task<ApiResult<HostCallView>> HostCallAsync(HttpMethod method, string path, object? body, bool includePoints, CancellationToken ct) =>
        SendAsync<HostCallView>(method, includePoints ? $"{path}{(path.Contains('?') ? '&' : '?')}includePoints=true" : path, body, ct);

    public Task<ApiResult<HostCallView>> GetHostCallAsync(string link, Guid nightId, Guid personId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Get, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}", null, includePoints, ct);

    public Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string link, string query, IReadOnlyCollection<string>? gameTypes = null, string? sort = null, bool clubGamesOnly = false, bool otherBggGamesOnly = false, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<GameSearchHitView>>(HttpMethod.Get, $"api/n/{Seg(link)}/games/search?{SearchQuery(query, gameTypes, sort, clubGamesOnly, otherBggGamesOnly)}", null, ct);

    /// <summary>The game type filter (T248) as repeated query values.</summary>
    internal static string TypesQuery(IReadOnlyCollection<string>? gameTypes) =>
        string.Concat((gameTypes ?? []).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => $"&gameTypes={Uri.EscapeDataString(t)}"));

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Delete, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}", null, includePoints, ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(string link, Guid nightId, Guid personId, Guid nominationId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/preferred", null, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(string link, Guid nightId, Guid personId, Guid nominationId, int minPlayers, int maxPlayers, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/players", new { minPlayers, maxPlayers }, includePoints, ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, int? bggId, string name, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/expansions", new { bggId, name }, includePoints, ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(string link, Guid nightId, Guid personId, Guid nominationId, string name, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Delete, $"api/n/{Seg(link)}/nights/{nightId}/host-call/{personId}/nominations/{nominationId}/expansions?name={Uri.EscapeDataString(name)}", null, includePoints, ct);

    public IDisposable WatchNight(Guid gameNightId, Action onOutOfDate, Action<BallotSaved>? onBallotSaved = null) => new Watches(
        live.Watch<NightOutOfDate>(SelectionLiveTopics.NightOutOfDateFor(gameNightId), _ => onOutOfDate()),
        onBallotSaved is null ? null : live.Watch(SelectionLiveTopics.BallotSavedFor(gameNightId), onBallotSaved));

    private sealed class Watches(IDisposable night, IDisposable? ballots) : IDisposable
    {
        public void Dispose()
        {
            night.Dispose();
            ballots?.Dispose();
        }
    }

    public Task<ApiResult<SeatingView>> GetSeatingAsync(CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Get, "api/seating/current", null, ct);

    public Task<ApiResult<BuildTablesView>> GetVotersAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<BuildTablesView>(HttpMethod.Get, $"api/game-nights/{gameNightId}/seating/voters", null, ct);

    public Task<ApiResult<SeatingView>> SetGamesThatRunAsync(Guid gameNightId, IReadOnlyList<Guid> offerIds, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/games-that-run", new { offerIds }, ct);

    public Task<ApiResult<SeatingView>> BuildTablesAsync(Guid gameNightId, string strategy, int? gamesToRun = null, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/build", new { strategy, gamesToRun }, ct);

    public Task<ApiResult<SeatingView>> SeatAsync(Guid gameNightId, Guid personId, int tableNo, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/draft", new { personId, tableNo }, ct);

    public Task<ApiResult<SeatingView>> UnseatAsync(Guid gameNightId, Guid personId, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/draft", new { personId, tableNo = (int?)null }, ct);

    public Task<ApiResult<SeatingView>> SetTableAsync(Guid gameNightId, int tableNo, Guid? hostId, int minPlayers, int maxPlayers, CancellationToken ct = default) =>
        SendAsync<SeatingView>(HttpMethod.Put, $"api/game-nights/{gameNightId}/seating/draft/tables/{tableNo}", new { hostId, minPlayers, maxPlayers }, ct);

    public Task<ApiResult<PublishView>> PublishTablesAsync(Guid gameNightId, CancellationToken ct = default) =>
        SendAsync<PublishView>(HttpMethod.Post, $"api/game-nights/{gameNightId}/seating/publish", null, ct);

    public Task<ApiResult<HostCallView>> GetHostCallAsync(bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Get, "api/host-call", null, includePoints, ct);

    public Task<ApiResult<IReadOnlyList<GameSearchHitView>>> SearchGamesAsync(string query, IReadOnlyCollection<string>? gameTypes = null, string? sort = null, bool clubGamesOnly = false, bool otherBggGamesOnly = false, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<GameSearchHitView>>(HttpMethod.Get, $"api/games/search?{SearchQuery(query, gameTypes, sort, clubGamesOnly, otherBggGamesOnly)}", null, ct);

    private static string SearchQuery(string query, IReadOnlyCollection<string>? gameTypes, string? sort, bool clubGamesOnly, bool otherBggGamesOnly) =>
        $"q={Uri.EscapeDataString(query)}{TypesQuery(gameTypes)}{SortQuery(sort)}{(clubGamesOnly ? "&clubGamesOnly=true" : "")}{(otherBggGamesOnly ? "&otherBggGamesOnly=true" : "")}";

    /// <summary>The finders' order (GameSorts) as a query parameter; empty when none is chosen.</summary>
    private static string SortQuery(string? sort) => string.IsNullOrWhiteSpace(sort) ? "" : $"&sort={Uri.EscapeDataString(sort)}";

    public Task<ApiResult<HostCallView>> WithdrawNominationAsync(Guid gameNightId, Guid nominationId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Delete, $"api/game-nights/{gameNightId}/nominations/{nominationId}", null, includePoints, ct);

    public Task<ApiResult<HostCallView>> MarkPreferredAsync(Guid gameNightId, Guid nominationId, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/game-nights/{gameNightId}/nominations/{nominationId}/preferred", null, includePoints, ct);

    public Task<ApiResult<HostCallView>> SetPlayersAsync(Guid gameNightId, Guid nominationId, int minPlayers, int maxPlayers, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Put, $"api/game-nights/{gameNightId}/nominations/{nominationId}/players", new { minPlayers, maxPlayers }, includePoints, ct);

    public Task<ApiResult<HostCallView>> AddExpansionAsync(Guid gameNightId, Guid nominationId, int? bggId, string name, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Post, $"api/game-nights/{gameNightId}/nominations/{nominationId}/expansions", new { bggId, name }, includePoints, ct);

    public Task<ApiResult<HostCallView>> RemoveExpansionAsync(Guid gameNightId, Guid nominationId, string name, bool includePoints = false, CancellationToken ct = default) =>
        HostCallAsync(HttpMethod.Delete, $"api/game-nights/{gameNightId}/nominations/{nominationId}/expansions?name={Uri.EscapeDataString(name)}", null, includePoints, ct);

    public Task<ApiResult<MembersView>> GetMembersAsync(CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Get, "api/members", null, ct);

    public Task<ApiResult<MembersView>> AddNameOnlyMemberAsync(string name, CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Post, "api/people/name-only", new { name }, ct);

    public Task<ApiResult<MembersView>> MergeAsync(Guid nameOnlyId, Guid accountId, CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Post, $"api/people/{nameOnlyId}/merge", new { accountId }, ct);

    public Task<ApiResult<MembersView>> MakeOrganiserAsync(Guid personId, CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Post, $"api/members/{personId}/make-organiser", null, ct);

    public Task<ApiResult<MembersView>> StepDownAsync(Guid personId, CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Post, $"api/members/{personId}/step-down", null, ct);

    public Task<ApiResult<ClubLinkView>> GetClubLinkAsync(CancellationToken ct = default) =>
        SendAsync<ClubLinkView>(HttpMethod.Get, "api/club-link", null, ct);

    public Task<ApiResult<ClubLinkView>> GetMyClubLinkAsync(CancellationToken ct = default) =>
        SendAsync<ClubLinkView>(HttpMethod.Get, "api/me/club-link", null, ct);

    public Task<ApiResult<MembersView>> ResetClubLinkAsync(CancellationToken ct = default) =>
        SendAsync<MembersView>(HttpMethod.Post, "api/club-link/reset", null, ct);

    public Task<ApiResult<DashboardView>> GetDashboardAsync(bool includeTablesPublished = false, CancellationToken ct = default) =>
        SendAsync<DashboardView>(HttpMethod.Get, "api/dashboard" + Query(("includeTablesPublished", Asked(includeTablesPublished))), null, ct);

    public async Task<ClubLookView> GetClubLookAsync(CancellationToken ct = default)
    {
        var result = await SendAsync<ClubLookView>(HttpMethod.Get, "api/club/look", null, ct);
        return result.Value ?? throw new HttpRequestException($"The API did not return the club's look: {result.Message}");
    }

    public Task<ApiResult<ClubLookView>> SetThemeAsync(string theme, CancellationToken ct = default) =>
        SendAsync<ClubLookView>(HttpMethod.Put, "api/club/theme", new { theme }, ct);

    public Task<ApiResult<ThemeSettingsView>> GetThemeSettingsAsync(CancellationToken ct = default) =>
        SendAsync<ThemeSettingsView>(HttpMethod.Get, "api/club/themes", null, ct);

    public Task<ApiResult<IReadOnlyList<ChannelSettingView>>> GetMyChannelsAsync(CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ChannelSettingView>>(HttpMethod.Get, "api/me/notifications", null, ct);

    public Task<ApiResult<IReadOnlyList<ChannelSettingView>>> SetMyChannelAsync(string kind, bool on, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<ChannelSettingView>>(HttpMethod.Put, "api/me/notifications", new { kind, on }, ct);

    private Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct) =>
        AnsweredAsync(() => RequestAsync<T>(method, path, body, ct), ct);

    /// <summary>
    /// What the API answered. A connection that was lost (http-503) or a request that took too long (http-504) is a failure like
    /// any other, never an exception that ends a live page. Only the caller cancelling is still a cancellation.
    /// </summary>
    private static async Task<ApiResult<T>> AnsweredAsync<T>(Func<Task<ApiResult<T>>> request, CancellationToken ct)
    {
        try
        {
            return await request();
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail("http-503", "The request failed.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return ApiResult<T>.Fail("http-504", "The request failed.");
        }
    }

    /// <summary>One request and its answer; throws when the connection is lost or it takes too long.</summary>
    private async Task<ApiResult<T>> RequestAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        }

        await identity.ApplyAsync(request, ct);
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NoContent && typeof(T) == typeof(bool))
        {
            // A write-only operation (204, no body): done.
            return ApiResult<T>.Success((T)(object)true);
        }

        if (response.IsSuccessStatusCode)
        {
            var value = await response.Content.ReadFromJsonAsync<T>(Json, ct);
            return value is null ? ApiResult<T>.Fail("empty-response", "The API returned nothing.") : ApiResult<T>.Success(value);
        }

        var problem = await ReadProblemAsync(response, ct);
        return ApiResult<T>.Fail(problem.Code ?? $"http-{(int)response.StatusCode}", problem.Title ?? response.ReasonPhrase ?? "The request failed.");
    }

    private static async Task<(string? Code, string? Title)> ReadProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            return (
                root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String ? code.GetString() : null,
                root.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}
