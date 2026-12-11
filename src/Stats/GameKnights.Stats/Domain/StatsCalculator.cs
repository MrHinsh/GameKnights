using GameKnights.SharedKernel;
using GameKnights.Stats.Contracts;

namespace GameKnights.Stats.Domain;

/// <summary>
/// The club's and each member's stats (spec Q&amp;A "Stats?", board 34) from the held nights only: published tables,
/// seats, sign-ups, offers, ballots and BGG weight. A table's players are its host once and its seats. Nothing here
/// names who sat apart from whom: the only list of people beside a member is their own "Played with most".
/// </summary>
public static class StatsCalculator
{
    /// <summary>Vote points: 3 for a 1st choice, 2 for a 2nd, 1 for a 3rd (board 34, Most wanted).</summary>
    private static readonly int[] Points = [3, 2, 1];

    private const int NewGamesShown = 12;

    private static IReadOnlyList<HeldNight> In(ClubHistory h, int? year) =>
        [.. h.Nights.Where(n => year is null || n.Date.Year == year).OrderBy(n => n.Date)];

    private static IEnumerable<(TKey Key, int Count)> Counted<TKey>(IEnumerable<TKey> items) where TKey : notnull =>
        items.GroupBy(x => x).Select(g => (g.Key, g.Count()));

    private static List<NamedCount> Top(IEnumerable<(string Name, int Value)> rows, int n) =>
        [.. rows.Where(r => r.Value > 0).OrderByDescending(r => r.Value).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Take(n).Select(r => new NamedCount(r.Name, r.Value))];

    /// <summary>The people with anything in the period: signed up, seated, hosting, offering or voting.</summary>
    public static IReadOnlyList<PersonId> PeopleIn(ClubHistory h, int? year) =>
        [.. In(h, year).SelectMany(n => n.SignedUp
            .Concat(n.Tables.SelectMany(t => t.Players))
            .Concat(n.Offers.Select(o => o.Host))
            .Concat(n.Votes.Select(v => v.Person))).Distinct()];

    public static ClubStatsView Club(ClubHistory h, int? year)
    {
        var nights = In(h, year);
        var tables = nights.SelectMany(n => n.Tables.Select(t => (Night: n, Table: t))).ToList();
        var plays = tables.Count;

        var runNights = nights.SelectMany(n => n.Tables.Select(t => t.Game).Distinct()).GroupBy(g => g).ToDictionary(g => g.Key, g => g.Count());
        var offeredNights = nights.SelectMany(n => n.Offers.Select(o => o.Game).Distinct()).GroupBy(g => g).ToDictionary(g => g.Key, g => g.Count());
        var points = VotePoints(nights.SelectMany(n => n.Votes));

        var gems = offeredNights
            .Where(o => points.GetValueOrDefault(o.Key) > 0 && runNights.GetValueOrDefault(o.Key) * 2 < o.Value)
            .Select(o => new HiddenGem(h.GameName(o.Key), Math.Round((decimal)points[o.Key] / o.Value, 1, MidpointRounding.AwayFromZero), runNights.GetValueOrDefault(o.Key)))
            .OrderByDescending(g => g.PointsPerOffer).ThenBy(g => g.Run).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Take(5).ToList();

        var firstRun = FirstDates(h.Nights.SelectMany(n => n.Tables.Select(t => (n.Date, t.Game))));
        var newGames = firstRun.Where(f => year is null || f.Value.Year == year)
            .OrderByDescending(f => f.Value).ThenBy(f => h.GameName(f.Key), StringComparer.OrdinalIgnoreCase)
            .Select(f => h.GameName(f.Key)).ToList();

        var weights = Enumerable.Range(1, 12).Select(m =>
        {
            var w = tables.Where(t => t.Night.Date.Month == m)
                .Select(t => h.Games.TryGetValue(t.Table.Game, out var g) ? g.Weight : 0m)
                .Where(x => x > 0).ToList();
            return new MonthWeight(m, w.Count == 0 ? null : Math.Round(w.Average(), 2, MidpointRounding.AwayFromZero));
        }).ToList();

        return new ClubStatsView(
            StatsPeriod.Of(year), [], null, true,
            nights.Count,
            plays,
            tables.Select(t => t.Table.Game).Distinct().Count(),
            nights.Count == 0 ? 0 : Math.Round((decimal)plays / nights.Count, 1, MidpointRounding.AwayFromZero),
            Top(Counted(tables.Select(t => t.Table.Game)).Select(c => (h.GameName(c.Key), c.Count)), 10),
            Top(points.Select(p => (h.GameName(p.Key), p.Value)), 8),
            Top(Counted(nights.SelectMany(n => n.Offers).Select(o => o.Game)).Select(c => (h.GameName(c.Key), c.Count)), 5),
            Top(Counted(nights.SelectMany(n => n.Offers).Select(o => o.Game)).Where(c => !runNights.ContainsKey(c.Key)).Select(c => (h.GameName(c.Key), c.Count)), 5),
            gems,
            newGames.Count,
            [.. newGames.Take(NewGamesShown)],
            Picks(nights, null),
            [.. nights.Select(n => new NightAttendance(n.Date, n.SignedUp.Distinct().Count()))],
            weights,
            // Top hosts: the top five only, never a bottom list.
            Top(Counted(tables.Select(t => t.Table.Host)).Select(c => (h.PersonName(c.Key), c.Count)), 5),
            Streaks(h, nights));
    }

    public static MyStatsView Member(ClubHistory h, PersonId me, int? year, int clubFirstChoicePct)
    {
        var nights = In(h, year);
        var attended = nights.Select(n => n.SignedUp.Contains(me) || n.Tables.Any(t => t.Players.Contains(me))).ToList();
        var (longest, current) = Runs(attended);

        var mine = nights.SelectMany(n => n.Tables.Where(t => t.Players.Contains(me)).Select(t => (Night: n, Table: t))).ToList();
        var perGame = Counted(mine.Select(t => t.Table.Game)).OrderByDescending(c => c.Count).ToList();
        var hIndex = 0;
        while (hIndex < perGame.Count && perGame[hIndex].Count >= hIndex + 1)
        {
            hIndex++;
        }

        var offers = nights.SelectMany(n => n.Offers.Where(o => o.Host == me).Select(o => (Night: n, Offer: o))).ToList();
        var offeredRun = offers.Count(o => o.Night.Tables.Any(t => t.Host == me && t.Game == o.Offer.Game));
        var hosted = nights.SelectMany(n => n.Tables.Where(t => t.Host == me).Select(t => (Night: n, Table: t))).ToList();
        var taught = hosted.Count(t => t.Night.Offers.Any(o => o.Host == me && o.Game == t.Table.Game && o.WillingToTeach));

        var firstPlayed = FirstDates(h.Nights.SelectMany(n => n.Tables.Where(t => t.Players.Contains(me)).Select(t => (n.Date, t.Game))));
        var newToMe = firstPlayed.Where(f => year is null || f.Value.Year == year)
            .OrderByDescending(f => f.Value).ThenBy(f => h.GameName(f.Key), StringComparer.OrdinalIgnoreCase)
            .Select(f => h.GameName(f.Key)).ToList();
        var wish = Counted(nights.SelectMany(n => n.Votes.Where(v => v.Person == me)).SelectMany(v => v.Ranks.Distinct()))
            .Where(c => !firstPlayed.ContainsKey(c.Key));

        return new MyStatsView(
            StatsPeriod.Of(year), [], null, true,
            attended.Count(a => a),
            longest,
            current,
            mine.Count,
            perGame.Count,
            hIndex,
            perGame.Count(c => c.Count >= 5),
            perGame.Count(c => c.Count >= 10),
            Top(perGame.Select(c => (h.GameName(c.Key), c.Count)), 5),
            Picks(nights, me),
            clubFirstChoicePct,
            offers.Count,
            offeredRun,
            offers.Count == 0 ? 0 : (int)Math.Round(100m * offeredRun / offers.Count, MidpointRounding.AwayFromZero),
            hosted.Count,
            taught,
            // Shown only to this member (board 34): who they shared the most tables with.
            Top(Counted(mine.SelectMany(t => t.Table.Players).Where(p => p != me)).Select(c => (h.PersonName(c.Key), c.Count)), 5),
            newToMe.Count,
            [.. newToMe.Take(NewGamesShown)],
            Top(wish.Select(c => (h.GameName(c.Key), c.Count)), 5));
    }

    private static Dictionary<GameId, int> VotePoints(IEnumerable<Vote> votes)
    {
        var points = new Dictionary<GameId, int>();
        foreach (var v in votes)
        {
            for (var i = 0; i < Math.Min(Points.Length, v.Ranks.Count); i++)
            {
                points[v.Ranks[i]] = points.GetValueOrDefault(v.Ranks[i]) + Points[i];
            }
        }

        return points;
    }

    private static Dictionary<GameId, DateOnly> FirstDates(IEnumerable<(DateOnly Date, GameId Game)> plays)
    {
        var first = new Dictionary<GameId, DateOnly>();
        foreach (var (date, game) in plays)
        {
            if (!first.TryGetValue(game, out var d) || date < d)
            {
                first[game] = date;
            }
        }

        return first;
    }

    /// <summary>
    /// "Got their pick": everyone (or one person) who voted and was seated, by which of their first three choices
    /// their table's game was, or none of them.
    /// </summary>
    private static PickShares Picks(IReadOnlyList<HeldNight> nights, PersonId? only)
    {
        int seated = 0, first = 0, second = 0, third = 0, none = 0;
        foreach (var n in nights)
        {
            foreach (var v in n.Votes.Where(v => v.Ranks.Count > 0 && (only is null || v.Person == only)))
            {
                if (n.Tables.FirstOrDefault(t => t.Players.Contains(v.Person)) is not { } table)
                {
                    continue;
                }

                seated++;
                var at = v.Ranks.Take(3).ToList().IndexOf(table.Game);
                _ = at switch
                {
                    0 => first++,
                    1 => second++,
                    2 => third++,
                    _ => none++,
                };
            }
        }

        return new PickShares(seated, first, second, third, none);
    }

    /// <summary>The longest run of trues, and the run ending at the last.</summary>
    private static (int Longest, int Current) Runs(IReadOnlyList<bool> marks)
    {
        int longest = 0, run = 0;
        foreach (var m in marks)
        {
            run = m ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }

        return (longest, run);
    }

    /// <summary>Games run the most club nights in a row (two or more), longest first, then the most recent.</summary>
    private static List<PlayStreak> Streaks(ClubHistory h, IReadOnlyList<HeldNight> nights)
    {
        var best = new Dictionary<GameId, (int Length, DateOnly From, DateOnly To)>();
        var running = new Dictionary<GameId, (int Length, DateOnly From)>();
        foreach (var n in nights)
        {
            var ran = n.Tables.Select(t => t.Game).ToHashSet();
            foreach (var gone in running.Keys.Where(g => !ran.Contains(g)).ToList())
            {
                running.Remove(gone);
            }

            foreach (var g in ran)
            {
                var r = running.TryGetValue(g, out var was) ? (was.Length + 1, was.From) : (1, n.Date);
                running[g] = r;
                if (!best.TryGetValue(g, out var b) || r.Item1 >= b.Length)
                {
                    best[g] = (r.Item1, r.Item2, n.Date);
                }
            }
        }

        return [.. best.Where(b => b.Value.Length >= 2)
            .OrderByDescending(b => b.Value.Length).ThenByDescending(b => b.Value.To).ThenBy(b => h.GameName(b.Key), StringComparer.OrdinalIgnoreCase)
            .Take(3)
            .Select(b => new PlayStreak(h.GameName(b.Key), b.Value.Length, b.Value.From, b.Value.To))];
    }
}
