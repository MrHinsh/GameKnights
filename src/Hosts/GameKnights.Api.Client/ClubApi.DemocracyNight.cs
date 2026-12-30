using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// A Democracy night (#113, docs/specs/selection/behaviour.md): the whole night in one read, how nights are presented to a person,
/// feedback about the app and the waiting list. A name-only member is known by the club-link cookie, a signed-in
/// member by the bearer token; nothing here takes a person id other than the caller's.
/// </summary>
public partial interface IClubApi
{
    /// <summary>
    /// The whole night in one read: everyone's choices, the caller's marked <c>IsCaller</c>. A visitor with no
    /// name yet passes the club <paramref name="link"/>, as on the Night page; a signed-in or remembered person needs none.
    /// The refusals, and how the night is presented, come only when asked for.
    /// </summary>
    Task<ApiResult<DemocracyNight>> GetDemocracyNightAsync(Guid nightId, string? link = null, bool? includeRefusals = null, bool? includeNightPresentation = null, CancellationToken ct = default);
    /// <summary>How Democracy nights are presented to me: as I chose, else as the club does; refused <c>sign-in-or-name-required</c> with no known person.</summary>
    Task<ApiResult<NightPresentationRequest>> GetMyNightPresentationAsync(CancellationToken ct = default);
    /// <summary>Set how Democracy nights are presented to me; refused <c>presentation-unknown</c>, or <c>sign-in-or-name-required</c> with no known person.</summary>
    Task<ApiResult<bool>> SetMyNightPresentationAsync(NightPresentation nightPresentation, CancellationToken ct = default);
    /// <summary>Give feedback about the app (at most 1000 characters, <c>answer-too-long</c>); the server adds who and when.</summary>
    Task<ApiResult<bool>> GiveAppFeedbackAsync(AppFeedbackRequest request, CancellationToken ct = default);
    /// <summary>Join the end of a full night's waiting list (<c>night-has-room</c>, <c>already-registered</c>, <c>already-waiting</c>, <c>night-not-open</c>). A page opened by the club <paramref name="link"/> passes it: someone signed in who is not a member needs it.</summary>
    Task<ApiResult<bool>> WaitForPlaceAsync(Guid nightId, string? link = null, CancellationToken ct = default);
    /// <summary>System administrators only (<c>not-system-admin</c>): the feedback given, newest first, optionally from one date to another, both included, in the club's local time (<c>dates-invalid</c> when the end is before the start).</summary>
    Task<ApiResult<IReadOnlyList<AppFeedbackDto>>> ListAppFeedbackAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<DemocracyNight>> GetDemocracyNightAsync(Guid nightId, string? link = null, bool? includeRefusals = null, bool? includeNightPresentation = null, CancellationToken ct = default) =>
        SendAsync<DemocracyNight>(HttpMethod.Get, $"api/nights/{nightId}/democracy" + Query(
            ("link", link), ("includeRefusals", Asked(includeRefusals)), ("includeNightPresentation", Asked(includeNightPresentation))), null, ct);

    public Task<ApiResult<NightPresentationRequest>> GetMyNightPresentationAsync(CancellationToken ct = default) =>
        SendAsync<NightPresentationRequest>(HttpMethod.Get, "api/me/night-presentation", null, ct);

    public Task<ApiResult<bool>> SetMyNightPresentationAsync(NightPresentation nightPresentation, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Put, "api/me/night-presentation", new NightPresentationRequest(nightPresentation), ct);

    public Task<ApiResult<bool>> GiveAppFeedbackAsync(AppFeedbackRequest request, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Post, "api/app-feedback", request, ct);

    public Task<ApiResult<bool>> WaitForPlaceAsync(Guid nightId, string? link = null, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Put, $"api/nights/{nightId}/wait" + Query(("link", link)), null, ct);

    public Task<ApiResult<IReadOnlyList<AppFeedbackDto>>> ListAppFeedbackAsync(DateOnly? from = null, DateOnly? to = null, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<AppFeedbackDto>>(HttpMethod.Get, $"api/app-feedback{AppFeedbackQuery(from, to)}", null, ct);

    internal static string AppFeedbackQuery(DateOnly? from, DateOnly? to)
    {
        var parts = new List<string>();
        if (from is { } f)
        {
            parts.Add($"from={f.ToString("O", System.Globalization.CultureInfo.InvariantCulture)}");
        }

        if (to is { } t)
        {
            parts.Add($"to={t.ToString("O", System.Globalization.CultureInfo.InvariantCulture)}");
        }

        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }
}
