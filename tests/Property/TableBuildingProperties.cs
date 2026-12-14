using GameKnights.Seating.Contracts;
using GameKnights.Seating.TableBuilding.Borda;
using GameKnights.Seating.TableBuilding.Stv;
using GameKnights.SharedKernel;
using FsCheck.Xunit;

namespace GameKnights.Tests.Property;

/// <summary>
/// FR-020, T137: table building is repeatable. The same night (offers, ballots, participants) and the same
/// seed give the same tables under Borda and STV, and nobody is seated twice.
/// </summary>
public class TableBuildingProperties
{
    private static readonly GameId[] Games = Enumerable.Range(1, 6).Select(n => new GameId(Guid.Parse($"00000000-0000-0000-0000-{n:D12}"))).ToArray();

    /// <summary>Random but repeatable offers, ballots and participants from a seed.</summary>
    private static TableBuildingInput Night(int seed)
    {
        var random = new Random(seed);
        var hosts = Games.Select((_, i) => new PersonId(Guid.Parse($"00000000-0000-0000-0001-{i:D12}"))).ToArray();
        var offers = Games.Select((g, i) => new HostOfferDto(Guid.Parse($"00000000-0000-0000-0002-{i:D12}"), g, hosts[i], 2, random.Next(2, 6), false)).ToList();
        var people = Enumerable.Range(0, random.Next(4, 20)).Select(i => new PersonId(Guid.Parse($"00000000-0000-0000-0003-{i:D12}"))).ToList();
        var ballots = people.Select(p =>
        {
            var shuffled = Games.OrderBy(_ => random.Next()).ToArray();
            var ranked = random.Next(0, 4);
            return new VoterBallot(p, shuffled.Take(ranked).ToArray(), shuffled.Skip(ranked).Take(random.Next(0, 3)).ToArray());
        }).ToList();
        return new TableBuildingInput(offers, ballots, [.. hosts, .. people], [], null, new PointsPerRank(), Seed: seed);
    }

    private static string Text(TableProposal p) =>
        string.Join(";", p.Tables.OrderBy(t => t.TableNo).Select(t => $"{t.TableNo}:{t.GameId}:{t.Host}:{string.Join(",", t.Seats)}"));

    [Property]
    public bool Borda_gives_the_same_tables_for_the_same_night_and_seed(int seed) =>
        Text(new Borda().Propose(Night(seed))) == Text(new Borda().Propose(Night(seed)));

    [Property]
    public bool Stv_gives_the_same_tables_for_the_same_night_and_seed(int seed) =>
        Text(new Stv().Propose(Night(seed))) == Text(new Stv().Propose(Night(seed)));

    [Property]
    public bool Nobody_is_seated_twice(int seed)
    {
        foreach (var proposal in new[] { new Borda().Propose(Night(seed)), new Stv().Propose(Night(seed)) })
        {
            var seated = proposal.Tables.SelectMany(t => t.Seats).ToList();
            if (seated.Count != seated.Distinct().Count())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The same night with its ballots and participants in another order.</summary>
    private static TableBuildingInput Shuffled(TableBuildingInput night, int seed)
    {
        var random = new Random(~seed);
        return night with
        {
            Ballots = night.Ballots.OrderBy(_ => random.Next()).ToList(),
            Participants = night.Participants.OrderBy(_ => random.Next()).ToList(),
        };
    }

    [Property]
    public bool Stv_with_OK_marks_gives_the_same_tables_whatever_the_ballot_order(int seed) =>
        Text(new Stv().Propose(Night(seed))) == Text(new Stv().Propose(Shuffled(Night(seed), seed)));

    [Property]
    public bool Stv_never_seats_more_than_a_table_takes(int seed) =>
        new Stv().Propose(Night(seed)).Tables.All(t => t.Seats.Count <= t.MaxPlayers);

    [Property]
    public bool Stv_seats_a_voter_only_at_a_game_they_ranked_or_ticked_OK(int seed)
    {
        var night = Night(seed);
        var ballots = night.Ballots.ToDictionary(b => b.Voter);
        return new Stv().Propose(night).Tables.All(t => t.Seats.All(p => p == t.Host || ballots[p].Supports(t.GameId)));
    }
}
