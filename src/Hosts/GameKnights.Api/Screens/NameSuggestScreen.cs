using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Joining with one name field (FR-314-1, FR-101-4, board 17d; research R-1): the club names that start like what is
/// typed, from People (the names on the club link's list: name-only members; account holders sign in, and a name
/// merged into an account is no longer listed), each with whether they came to a night before, from GameNights.
/// Only the id, the name and that flag; never a date. Composes the two capabilities' contracts; holds no rules.
/// </summary>
public sealed class NameSuggestScreen(IClubLink clubLink, IPeopleQueries people, IGameNightQueries nights)
{
    public const string TooShortCode = "suggest-too-short";
    public const string RateLimitedCode = "suggest-rate-limited";

    public async Task<ApiResult<IReadOnlyList<NameSuggestion>>> SuggestAsync(string link, string? typed, CancellationToken ct)
    {
        if (!await clubLink.IsCurrentAsync(link, ct))
        {
            return ApiResult<IReadOnlyList<NameSuggestion>>.Fail(Refuse.NotFound("link-invalid", "This link isn't valid any more. Ask an organiser for the club's latest link."));
        }

        if (NameSuggestions.TooShort(typed))
        {
            return ApiResult<IReadOnlyList<NameSuggestion>>.Fail(Refuse.Invalid(TooShortCode, $"Type at least {NameSuggestions.MinLetters} letters of your name."));
        }

        var found = NameSuggestions.Match(await people.GetNameOnlyMembersAsync(ct), p => p.DisplayName.Trim(), typed).ToList();
        var cameBefore = await CameBeforeAsync(found.Select(p => p.Id).ToList(), ct);
        return ApiResult<IReadOnlyList<NameSuggestion>>.Success(
            found.Select(p => new NameSuggestion(p.Id.Value, p.DisplayName.Trim(), cameBefore.Contains(p.Id))).ToList());
    }

    /// <summary>Who among them is registered for any night before today (not cancelled).</summary>
    private async Task<HashSet<PersonId>> CameBeforeAsync(List<PersonId> ids, CancellationToken ct)
    {
        if (ids.Count == 0 || (await nights.GetPastAsync(ct)) is not { Count: > 0 } past)
        {
            return [];
        }

        var counts = await nights.CountNightsRegisteredAsync(ids, past.Max(n => n.Date), ct);
        return counts.Where(c => c.Value > 0).Select(c => c.Key).ToHashSet();
    }
}
