using GameKnights.Api.Auth;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Screens;

/// <summary>
/// Past nights (board 20, M111, T235): members and organisers see every past night with its published tables,
/// searchable by game or by a person's first name. Visitors and the club link do not. Composes GameNights' past
/// nights with Seating's published tables; holds no rules.
/// </summary>
public sealed class PastNightsScreen(CurrentMember current, IMembershipQueries membership, IGameNightQueries nights, SeatingScreen seating)
{
    public const int PageSize = 10;

    public async Task<ApiResult<PastNightsView>> GetAsync(string? game, string? person, int page, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } me || await membership.GetRoleAsync(me, ct) is null)
        {
            return ApiResult<PastNightsView>.Fail("members-only", "Past nights are for the club's members. Sign in first.");
        }

        page = Math.Max(1, page);
        game = string.IsNullOrWhiteSpace(game) ? null : game.Trim();
        person = string.IsNullOrWhiteSpace(person) ? null : person.Trim();

        var all = new List<PastNightView>();
        foreach (var n in await nights.GetPastAsync(ct))
        {
            var tables = n.Status == GameNightStatusDto.Cancelled ? [] : await seating.PublishedTablesAsync(n.Id, ct) ?? [];
            var view = new PastNightView(n.Id.Value, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Status.ToString(), tables);
            if (Matches(view, game, person))
            {
                all.Add(view);
            }
        }

        var shown = all.Skip((page - 1) * PageSize).Take(PageSize).ToList();
        return ApiResult<PastNightsView>.Success(new PastNightsView(shown, all.Count, page, PageSize, all.Count > page * PageSize));
    }

    private static bool Matches(PastNightView night, string? game, string? person) =>
        (game is null && person is null)
        || night.Tables.Any(t =>
            (game is null || t.GameName.Contains(game, StringComparison.OrdinalIgnoreCase))
            && (person is null || t.HostFirstName.Contains(person, StringComparison.OrdinalIgnoreCase)
                || t.FirstNames.Any(f => f.Contains(person, StringComparison.OrdinalIgnoreCase))));
}
