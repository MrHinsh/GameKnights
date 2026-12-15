using GameKnights.SharedKernel;

namespace GameKnights.Seating.Contracts;

/// <summary>What Build tables warns about as people move (T254). Problems are counted in the badge; suggestions are not.</summary>
public enum BoardItemKind
{
    /// <summary>Problem: two people kept apart sit at one table. Their names are for organisers only.</summary>
    KeepApart,
    /// <summary>Problem: more people at a table than its game seats.</summary>
    OverSeatLimit,
    /// <summary>Problem: people not seated. It only warns; it never blocks publishing.</summary>
    NotSeated,
    /// <summary>Suggestion: a newcomer at a heavy game.</summary>
    NewcomerAtHeavyGame,
    /// <summary>Suggestion: a newcomer at a table whose host doesn't teach.</summary>
    NewcomerWithNoTeacher,
    /// <summary>Suggestion: someone who needs a teach at a table whose host doesn't teach.</summary>
    NeedsATeachWithNoTeacher,
    /// <summary>Suggestion: a table's game has no weight, so a policy that uses weight does not apply to it (FR-012d).</summary>
    NoWeight,
}

/// <summary>One problem or suggestion: its kind, its table (none for Not seated) and the people it is about.</summary>
public sealed record BoardItem(BoardItemKind Kind, int? TableNo, IReadOnlyList<PersonId> People)
{
    public bool IsProblem => Kind is BoardItemKind.KeepApart or BoardItemKind.OverSeatLimit or BoardItemKind.NotSeated;
}

/// <summary>A draft table as the check reads it: <see cref="HostTeaches"/> is whether its host said Willing to teach.</summary>
public sealed record BoardTable(int TableNo, GameId GameId, PersonId Host, int MaxPlayers, IReadOnlyList<PersonId> Seats, bool HostTeaches);

/// <summary>
/// The live problems and suggestions on Build tables (T254; spec Q&amp;A "Are suggestions counted as problems?").
/// Worked out again from the board after every change; nothing here blocks anything.
/// </summary>
public static class BoardCheck
{
    public const string KeepApartRule = "KeepApart";
    public const string HeavyGameRule = "NewcomersOffHeavyGames";

    public static IReadOnlyList<BoardItem> Check(
        IReadOnlyList<BoardTable> tables,
        IReadOnlyList<PersonId> unseated,
        IReadOnlyList<SeatRulesDto> seatRules,
        IReadOnlyCollection<PersonId> newcomers,
        IReadOnlyList<VoterBallot> ballots,
        IReadOnlyCollection<GameId>? noWeight = null)
    {
        var items = new List<BoardItem>();
        var isNew = newcomers.ToHashSet();
        var teach = ballots.GroupBy(b => b.Voter).ToDictionary(g => g.Key, g => g.First().Teach);
        bool Broke(int tableNo, PersonId p, string rule) =>
            seatRules.Any(r => r.TableNo == tableNo && r.PersonId == p && r.Results.Any(x => x.Rule == rule && x.Verdict == PlacementVerdict.Block));

        foreach (var t in tables)
        {
            var players = t.Seats.Where(p => p != t.Host).ToList();
            var apart = t.Seats.Where(p => Broke(t.TableNo, p, KeepApartRule)).ToList();
            if (apart.Count > 0)
            {
                items.Add(new BoardItem(BoardItemKind.KeepApart, t.TableNo, apart));
            }

            if (noWeight?.Contains(t.GameId) == true)
            {
                items.Add(new BoardItem(BoardItemKind.NoWeight, t.TableNo, []));
            }

            if (t.Seats.Count > t.MaxPlayers)
            {
                items.Add(new BoardItem(BoardItemKind.OverSeatLimit, t.TableNo, players));
            }

            foreach (var p in players)
            {
                if (isNew.Contains(p) && Broke(t.TableNo, p, HeavyGameRule))
                {
                    items.Add(new BoardItem(BoardItemKind.NewcomerAtHeavyGame, t.TableNo, [p]));
                }
                else if (!t.HostTeaches && isNew.Contains(p))
                {
                    items.Add(new BoardItem(BoardItemKind.NewcomerWithNoTeacher, t.TableNo, [p]));
                }
                else if (!t.HostTeaches && teach.TryGetValue(p, out var answers) && answers is not null && answers.TryGetValue(t.GameId, out var needs) && needs)
                {
                    items.Add(new BoardItem(BoardItemKind.NeedsATeachWithNoTeacher, t.TableNo, [p]));
                }
            }
        }

        if (unseated.Count > 0)
        {
            items.Add(new BoardItem(BoardItemKind.NotSeated, null, unseated));
        }

        return [.. items.Where(i => i.IsProblem), .. items.Where(i => !i.IsProblem)];
    }
}
