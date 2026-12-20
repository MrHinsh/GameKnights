using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.GameNights.Api;

/// <summary>
/// contracts/http-api.md, Scheduling (organisers only): series, skipped dates, one-off nights, cancel
/// and move (FR-008 to FR-011). There is no registration window: signing up is part of voting.
/// </summary>
public static class GameNightsApi
{
    public sealed record DateBody(DateOnly Date);

    /// <summary>A date to skip and, optionally, why ("Christmas week").</summary>
    public sealed record SkipBody(DateOnly Date, string? Reason = null);

    public static IEndpointRouteBuilder MapGameNightsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Scheduling").DisableAntiforgery();

        // FR-101-6, FR-309-2: search (name or venue), filter (all, running or ended), page and pageSize (25 or 50), all
        // optional; with none, every series as before, otherwise one page with its total.
        api.MapGet("/series", async (string? search, string? filter, int? page, int? pageSize, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            search is null && filter is null && page is null && pageSize is null
                ? await As(me, o => s.ListSeriesAsync(o, ct))
                : await As(me, async o => PageOf(await s.ListSeriesAsync(o, ct), search, filter, page, pageSize)));

        api.MapPost("/series", (SeriesRequest body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.CreateSeriesAsync(body, o, ct)));

        api.MapPut("/series/{id:guid}", (Guid id, SeriesRequest body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.EditSeriesAsync(id, body, o, ct)));

        api.MapPost("/series/{id:guid}/end", (Guid id, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.EndSeriesAsync(id, o, ct)));

        api.MapPost("/series/{id:guid}/skipped", (Guid id, SkipBody body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.SkipAsync(id, body.Date, body.Reason, o, ct)));

        api.MapDelete("/series/{id:guid}/skipped/{date}", (Guid id, DateOnly date, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.UnskipAsync(id, date, o, ct)));

        api.MapPost("/game-nights", (OneOffNightRequest body, IScheduleNights s, ICurrentMember me, IOfferedNightStrategies? answers, CancellationToken ct) =>
            Night(me, answers, o => s.CreateOneOffAsync(body, o, ct), ct));

        api.MapPost("/game-nights/{id:guid}/cancel", (Guid id, IScheduleNights s, ICurrentMember me, IOfferedNightStrategies? answers, CancellationToken ct) =>
            Night(me, answers, o => s.CancelAsync(new GameNightId(id), o, ct), ct));

        api.MapPost("/game-nights/{id:guid}/move", (Guid id, DateBody body, IScheduleNights s, ICurrentMember me, IOfferedNightStrategies? answers, CancellationToken ct) =>
            Night(me, answers, o => s.MoveAsync(new GameNightId(id), body.Date, o, ct), ct));

        api.MapPut("/game-nights/{id:guid}/settings", (Guid id, NightChange body, IScheduleNights s, ICurrentMember me, IOfferedNightStrategies? answers, CancellationToken ct) =>
            Night(me, answers, o => s.ChangeAsync(new GameNightId(id), body, o, ct), ct));

        return app;
    }

    /// <summary>One page of series in the shared paging contract's shape (items, total, page, pageSize; FR-101-6).</summary>
    public sealed record SeriesPage(IReadOnlyList<GameNightSeriesDto> Items, int Total, int Page, int PageSize);

    private static Result<SeriesPage> PageOf(Result<IReadOnlyList<GameNightSeriesDto>> listed, string? search, string? filter, int? page, int? pageSize)
    {
        if (!listed.IsSuccess)
        {
            return listed.Refusal!;
        }

        filter = string.IsNullOrWhiteSpace(filter) ? "all" : filter.Trim().ToLowerInvariant();
        if (filter is not ("all" or "running" or "ended"))
        {
            return Refuse.Invalid("filter-invalid", "Filter is all, running or ended.");
        }

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var rows = listed.Value!
            .Where(x => filter == "all" || x.Ended == (filter == "ended"))
            .Where(x => search is null || x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || (x.Venue ?? "").Contains(search, StringComparison.CurrentCultureIgnoreCase))
            .ToList();
        // The shared paging rules (FR-101-6); a search or filter with no size asked for gives the first 25.
        var paged = Paging.Page(rows, page, pageSize ?? Paging.DefaultPageSize);
        return paged.IsSuccess
            ? Result<SeriesPage>.Ok(new SeriesPage(paged.Value!.Items, paged.Value.Total, paged.Value.Page, paged.Value.PageSize))
            : paged.Refusal!;
    }

    /// <summary>A night's answer, completed by the host with its mode and strategy where GameNights stores none (#117, FR-007).</summary>
    private static Task<IResult> Night(ICurrentMember current, IOfferedNightStrategies? answers, Func<PersonId, Task<Result<GameNightDto>>> run, CancellationToken ct) =>
        As(current, async o =>
        {
            var r = await run(o);
            return r.IsSuccess && answers is not null ? Result<GameNightDto>.Ok(await answers.AnswerAsync(r.Value!, ct)) : r;
        });

    private static async Task<IResult> As<T>(ICurrentMember current, Func<PersonId, Task<Result<T>>> run)
    {
        if (await current.GetPersonIdAsync() is not { } me)
        {
            return Http.From(ApiResult<T>.Fail("sign-in-required", "Sign in as an organiser first."));
        }

        var r = await run(me);
        return Http.From(r.IsSuccess ? ApiResult<T>.Success(r.Value!) : ApiResult<T>.Fail(r.Refusal!));
    }
}
