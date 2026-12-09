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
}
