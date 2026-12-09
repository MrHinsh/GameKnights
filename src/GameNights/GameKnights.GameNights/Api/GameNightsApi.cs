using GameKnights.GameNights.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Api;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace GameKnights.GameNights.Api;

/// <summary>
/// contracts/http-api.md, Scheduling (organisers only): series, skipped dates, one-off nights, cancel
/// and move, and the registration window (FR-008 to FR-011).
/// </summary>
public static class GameNightsApi
{
    public sealed record DateBody(DateOnly Date);

    public sealed record UntilBody(DateTimeOffset? Until);

    public static IEndpointRouteBuilder MapGameNightsApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api").WithTags("Scheduling").DisableAntiforgery();

        api.MapGet("/series", (IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.ListSeriesAsync(o, ct)));

        api.MapPost("/series", (SeriesRequest body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.CreateSeriesAsync(body, o, ct)));

        api.MapPut("/series/{id:guid}", (Guid id, SeriesRequest body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.EditSeriesAsync(id, body, o, ct)));

        api.MapPost("/series/{id:guid}/end", (Guid id, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.EndSeriesAsync(id, o, ct)));

        api.MapPost("/series/{id:guid}/skipped", (Guid id, DateBody body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.SkipAsync(id, body.Date, o, ct)));

        api.MapDelete("/series/{id:guid}/skipped/{date}", (Guid id, DateOnly date, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.UnskipAsync(id, date, o, ct)));

        api.MapPost("/game-nights", (OneOffNightRequest body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.CreateOneOffAsync(body, o, ct)));

        api.MapPost("/game-nights/{id:guid}/cancel", (Guid id, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.CancelAsync(new GameNightId(id), o, ct)));

        api.MapPost("/game-nights/{id:guid}/move", (Guid id, DateBody body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.MoveAsync(new GameNightId(id), body.Date, o, ct)));

        api.MapPost("/game-nights/{id:guid}/registration/close", (Guid id, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.CloseRegistrationAsync(new GameNightId(id), o, ct)));

        api.MapPost("/game-nights/{id:guid}/registration/reopen", (Guid id, UntilBody body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            As(me, o => s.ReopenRegistrationAsync(new GameNightId(id), body.Until, o, ct)));

        api.MapPost("/game-nights/{id:guid}/registration/extend", (Guid id, UntilBody body, IScheduleNights s, ICurrentMember me, CancellationToken ct) =>
            body.Until is { } until
                ? As(me, o => s.ExtendRegistrationAsync(new GameNightId(id), until, o, ct))
                : Task.FromResult(Http.From(ApiResult<GameNightDto>.Fail("until-required", "Say when registration should close."))));

        return app;
    }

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
