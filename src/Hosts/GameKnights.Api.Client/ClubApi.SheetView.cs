using GameKnights.Api.Client.Screens;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Client;

/// <summary>
/// Sheet view for Democracy nights (#113, specs contracts/api.md): the composed sheet, a person's own Democracy view,
/// feedback about the app and the reserve list. A name-only member is known by the club-link cookie, a signed-in
/// member by the bearer token; nothing here takes a person id other than the caller's.
/// </summary>
public partial interface IClubApi
{
    /// <summary>
    /// The night laid out as the sign-up sheet, in one call: every card, the caller's marked <c>IsMine</c>. A visitor with no
    /// name yet passes the club <paramref name="link"/>, as on the Night page; a signed-in or remembered person needs none.
    /// </summary>
    Task<ApiResult<SheetView>> GetSheetViewAsync(Guid nightId, string? link = null, CancellationToken ct = default);
    /// <summary>Set my own Democracy view (Sheet view or Night page); refused <c>view-invalid</c>, or <c>sign-in-or-name-required</c> with no known person.</summary>
    Task<ApiResult<bool>> SetMyDemocracyViewAsync(DemocracyView view, CancellationToken ct = default);
    /// <summary>Send feedback about the app (at most 1000 characters, <c>feedback-too-long</c>); the server adds who and when.</summary>
    Task<ApiResult<bool>> SendFeedbackAsync(FeedbackRequest request, CancellationToken ct = default);
    /// <summary>Join the end of a full night's reserve list (<c>not-full</c>, <c>already-registered</c>, <c>already-reserve</c>, <c>night-not-open</c>).</summary>
    Task<ApiResult<PersonView>> JoinReservesAsync(Guid nightId, CancellationToken ct = default);
    /// <summary>System administrators only (<c>system-admin-only</c>): the feedback given, newest first, optionally between two times.</summary>
    Task<ApiResult<IReadOnlyList<FeedbackDto>>> ListFeedbackAsync(DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken ct = default);
}

public sealed partial class HttpClubApi
{
    public Task<ApiResult<SheetView>> GetSheetViewAsync(Guid nightId, string? link = null, CancellationToken ct = default) =>
        SendAsync<SheetView>(HttpMethod.Get, $"api/nights/{nightId}/sheet{(string.IsNullOrWhiteSpace(link) ? "" : "?link=" + Uri.EscapeDataString(link))}", null, ct);

    public Task<ApiResult<bool>> SetMyDemocracyViewAsync(DemocracyView view, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Put, "api/me/democracy-view", new DemocracyViewRequest(view), ct);

    public Task<ApiResult<bool>> SendFeedbackAsync(FeedbackRequest request, CancellationToken ct = default) =>
        SendAsync<bool>(HttpMethod.Post, "api/feedback", request, ct);

    public Task<ApiResult<PersonView>> JoinReservesAsync(Guid nightId, CancellationToken ct = default) =>
        SendAsync<PersonView>(HttpMethod.Post, $"api/nights/{nightId}/reserves", null, ct);

    public Task<ApiResult<IReadOnlyList<FeedbackDto>>> ListFeedbackAsync(DateTimeOffset? from = null, DateTimeOffset? to = null, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<FeedbackDto>>(HttpMethod.Get, $"api/system/feedback{FeedbackQuery(from, to)}", null, ct);

    internal static string FeedbackQuery(DateTimeOffset? from, DateTimeOffset? to)
    {
        var parts = new List<string>();
        if (from is { } f)
        {
            parts.Add($"from={Uri.EscapeDataString(f.ToString("O", System.Globalization.CultureInfo.InvariantCulture))}");
        }

        if (to is { } t)
        {
            parts.Add($"to={Uri.EscapeDataString(t.ToString("O", System.Globalization.CultureInfo.InvariantCulture))}");
        }

        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }
}
