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
            NeverRun(h, nights, runNights, points),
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

    /// <summary>
    /// Nominated but never run in the period: the games offered that never got a table, ranked by their total vote
    /// points (3, 2, 1) across the period, then by times nominated, then by name. The value is the points.
    /// </summary>
    private static List<NamedCount> NeverRun(ClubHistory h, IReadOnlyList<HeldNight> nights, Dictionary<GameId, int> runNights, Dictionary<GameId, int> points) =>
        [.. Counted(nights.SelectMany(n => n.Offers).Select(o => o.Game))
            .Where(c => !runNights.ContainsKey(c.Key) && points.GetValueOrDefault(c.Key) > 0)
            .Select(c => (Name: h.GameName(c.Key), Points: points[c.Key], Nominated: c.Count))
            .OrderByDescending(r => r.Points).ThenByDescending(r => r.Nominated).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Take(5).Select(r => new NamedCount(r.Name, r.Points))];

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

        var firstPlayed = FirstDates(h.Nights.SelectMany(n => n.Tables.Where(t => t.Players.Contains(me)).Select(t => (n.Date, t.Game))));
        var newToMe = firstPlayed.Where(f => year is null || f.Value.Year == year)
            .OrderByDescending(f => f.Value).ThenBy(f => h.GameName(f.Key), StringComparer.OrdinalIgnoreCase)
            .Select(f => h.GameName(f.Key)).ToList();
        var wish = Counted(nights.SelectMany(n => n.Votes.Where(v => v.Person == me)).SelectMany(v => v.Games.Distinct()))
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
            // Shown only to this member (board 34): who they shared the most tables with.
            Top(Counted(mine.SelectMany(t => t.Table.Players).Where(p => p != me)).Select(c => (h.PersonName(c.Key), c.Count)), 5),
            newToMe.Count,
            [.. newToMe.Take(NewGamesShown)],
            Top(wish.Select(c => (h.GameName(c.Key), c.Count)), 5),
            YourWeight(h, mine, ClubWeight(h, year)));
    }

    /// <summary>The average BGG weight of every table run in the period; games with no weight are left out.</summary>
    public static decimal? ClubWeight(ClubHistory h, int? year)
    {
        var w = In(h, year).SelectMany(n => n.Tables).Select(t => h.WeightOf(t.Game)).Where(x => x > 0).ToList();
        return w.Count == 0 ? null : Math.Round(w.Average(), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>The member's side of "Your weight": the percentile among members is set once everyone's is known.</summary>
    private static WeightComparison YourWeight(ClubHistory h, IReadOnlyList<(HeldNight Night, PlayedTable Table)> mine, decimal? club)
    {
        var weighed = mine.Select(t => (t.Night.Date, t.Table.Game, Weight: h.WeightOf(t.Table.Game))).Where(t => t.Weight > 0).ToList();
        if (weighed.Count == 0)
        {
            return WeightComparison.Empty with { Club = club };
        }

        var months = weighed.GroupBy(t => (t.Date.Year, t.Date.Month)).OrderBy(g => g.Key)
            .Select(g => new MonthlyWeight(g.Key.Year, g.Key.Month, Math.Round(g.Average(t => t.Weight), 2, MidpointRounding.AwayFromZero)))
            .ToList();
        var games = weighed.Select(t => new GameWeight(h.GameName(t.Game), t.Weight)).DistinctBy(g => g.Name).ToList();
        return new WeightComparison(
            weighed.Count,
            Math.Round(weighed.Average(t => t.Weight), 2, MidpointRounding.AwayFromZero),
            club,
            0,
            months,
            games.OrderByDescending(g => g.Weight).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).First(),
            games.OrderBy(g => g.Weight).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).First());
    }

    /// <summary>
    /// "You play heavier than N% of members": of the other members with a weight in the period, the share whose average is
    /// lower than this member's, as a whole percentage.
    /// </summary>
    public static Dictionary<PersonId, MyStatsView> WithWeightPercentiles(IReadOnlyDictionary<PersonId, MyStatsView> members)
    {
        var averages = members.Where(m => m.Value.Weight?.You is not null).Select(m => m.Value.Weight!.You!.Value).ToList();
        return members.ToDictionary(m => m.Key, m =>
        {
            if (m.Value.Weight is not { You: { } you } w || averages.Count < 2)
            {
                return m.Value;
            }

            var lower = averages.Count(a => a < you);
            return m.Value with { Weight = w with { HeavierThanPct = (int)Math.Round(100m * lower / (averages.Count - 1), MidpointRounding.AwayFromZero) } };
        });
    }

    /// <summary>How many rows each My collection list shows (board 34).</summary>
    private const int CollectionRows = 5;

    /// <summary>
    /// The member's My collection tab (board 34; T253) from what they own on BGG: games they own by tables run in the
    /// period (a table of the game, whoever's copy), by demand (vote points while offered in the period plus the other
    /// members who want to play it), and never run at the club at all, by how many want to play them.
    /// </summary>
    public static MyCollectionStatsView Collection(ClubHistory h, ClubCollections c, PersonId me, int? year)
    {
        if (!c.Owned.TryGetValue(me, out var owned))
        {
            return MyCollectionStatsView.Empty(StatsPeriod.Of(year)) with { Ready = true, NoBggUsername = true };
        }

        var byBgg = h.Games.Where(g => g.Value.BggId is not null).ToLookup(g => g.Value.BggId!.Value, g => g.Key);
        var nights = In(h, year);
        var points = VotePoints(nights.SelectMany(n => n.Votes));
        var everRun = h.Nights.SelectMany(n => n.Tables.Select(t => t.Game)).ToHashSet();
        var games = owned.DistinctBy(o => o.BggId).Select(o =>
        {
            var ids = byBgg[o.BggId].ToHashSet();
            var name = ids.Count > 0 ? h.GameName(ids.First()) : o.Name;
            var wanted = (c.WantedBy.TryGetValue(o.BggId, out var w) ? w : []).Where(p => p != me).Distinct().ToList();
            var tables = nights.SelectMany(n => n.Tables.Where(t => ids.Contains(t.Game)).Select(t => (n.Date, t.Host))).ToList();
            return (Name: name, Ids: ids, Wanted: wanted, Tables: tables, Points: ids.Sum(id => points.GetValueOrDefault(id)), EverRun: ids.Any(everRun.Contains));
        }).ToList();

        var played = games.Where(g => g.Tables.Count > 0)
            .Select(g => new OwnedGamePlayed(g.Name, g.Tables.Count, g.Tables.Max(t => t.Date), g.Tables.Any(t => t.Host == me)))
            .OrderByDescending(g => g.Tables).ThenByDescending(g => g.LastRun).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Take(CollectionRows).ToList();
        var demand = games.Where(g => g.Points + g.Wanted.Count > 0)
            .Select(g => new OwnedGameInDemand(g.Name, g.Points, g.Wanted.Count, [.. g.Wanted.Select(c.PersonName).Order(StringComparer.OrdinalIgnoreCase)]))
            .OrderByDescending(g => g.Demand).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Take(CollectionRows).ToList();
        var never = games.Where(g => !g.EverRun)
            .Select(g => new OwnedGameNeverPlayed(g.Name, g.Wanted.Count))
            .OrderByDescending(g => g.WantToPlay).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
            .Take(CollectionRows).ToList();

        return new MyCollectionStatsView(StatsPeriod.Of(year), [], null, true, false, games.Count, BringNext(demand, never), played, demand, never);
    }

    /// <summary>The Bring next tip: the owned game most in demand, and the one never run here that most members want.</summary>
    public static string? BringNext(IReadOnlyList<OwnedGameInDemand> demand, IReadOnlyList<OwnedGameNeverPlayed> never)
    {
        var parts = new List<string>();
        var first = demand.Count > 0 ? demand[0] : null;
        if (first is { WantToPlay: > 0 })
        {
            parts.Add($"{People(first.WantToPlay)} {(first.WantToPlay == 1 ? "wants" : "want")} to play {first.Name} and you own it.");
        }
        else if (first is not null)
        {
            parts.Add($"{first.Name} drew {first.VotePoints} vote {(first.VotePoints == 1 ? "point" : "points")} while offered, and you own it.");
        }

        if (never.FirstOrDefault(n => n.Name != first?.Name) is { } shelf)
        {
            parts.Add(shelf.WantToPlay > 0
                ? $"{shelf.Name} has never had a table here and {People(shelf.WantToPlay)} {(shelf.WantToPlay == 1 ? "wants" : "want")} to play it."
                : $"{shelf.Name} is on your shelf and has never had a table here.");
        }

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    private static string People(int n) => n == 1 ? "1 person" : $"{n} people";

    private static Dictionary<GameId, int> VotePoints(IEnumerable<Vote> votes)
    {
        var points = new Dictionary<GameId, int>();
        foreach (var v in votes)
        {
            // By the place each choice holds: a lone 3rd earns a 3rd's point (#113, FR-018).
            for (var i = 0; i < Math.Min(Points.Length, v.Ranks.Count); i++)
            {
                if (v.Ranks[i].Value != Guid.Empty)
                {
                    points[v.Ranks[i]] = points.GetValueOrDefault(v.Ranks[i]) + Points[i];
                }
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
    /// their table's game was, or none of them: the place it holds, with a gap before it or not. Someone who said any game
    /// had no pick to get, so they are left out.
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
