using System.Reflection;
using System.Text.Json;
using GameKnights.GameNights.Application;
using GameKnights.GameNights.Data;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Application;
using GameKnights.Membership.Data;
using GameKnights.Membership.Domain;
using GameKnights.People.Contracts;
using GameKnights.Seating.Application;
using GameKnights.Seating.Data;
using GameKnights.Seating.Domain;
using GameKnights.Selection.Application;
using GameKnights.Selection.Data;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GameKnights.Tests.Integration;

/// <summary>
/// FR-006a, T234 (undo option A, "At no time lose anything"): a merge then its undo puts every module's data
/// back exactly as it was, the entries that lost a clash to the account's own included.
/// </summary>
public sealed class MergeUndoTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _nights = Open(), _membership = Open(), _selection = Open(), _seating = Open();
    private readonly PersonId _from = PersonId.New(), _to = PersonId.New(), _other = PersonId.New();
    private readonly GameNightId _clash, _only;
    private readonly GameId _game = GameId.New(), _game2 = GameId.New();
    private readonly TimeProvider _clock = TimeProvider.System;

    public MergeUndoTests()
    {
        using (var db = Nights())
        {
            db.Database.EnsureCreated();
            var clash = GameNight.Schedule(new DateOnly(2026, 12, 21), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, 24);
            clash.Register(_from, Channel.OpenLink, Now, byOrganiser: false);
            clash.Register(_to, Channel.SignedIn, Now.AddMinutes(1), byOrganiser: false);
            var only = GameNight.Schedule(new DateOnly(2026, 12, 28), new TimeOnly(19, 0), new TimeOnly(23, 0), "Hall", 6, 24);
            only.Register(_from, Channel.OpenLink, Now, byOrganiser: false);
            db.AddRange(clash, only);
            db.SaveChanges();
            (_clash, _only) = (clash.Id, only.Id);
        }

        using (var db = Members())
        {
            db.Database.EnsureCreated();
            db.Add(ClubMembership.Join(_from, Role.Member, Now.AddDays(-30)));
            db.SaveChanges();
        }

        using (var db = Selection())
        {
            db.Database.EnsureCreated();
            db.Add(Ballot.Restore(Snapshot(_clash, _from, _game)));
            db.Add(Ballot.Restore(Snapshot(_clash, _to, _game2)));
            db.Add(Ballot.Restore(Snapshot(_only, _from, _game)));
            var create = typeof(Nomination).GetMethod("Create", BindingFlags.NonPublic | BindingFlags.Static)!;
            db.Add((Nomination)create.Invoke(null, [_only, _from, _game, 1, 2, 4, _from])!);
            // Remembered marks (FR-101-12): one moves; on _game2 the name's later mark beats the account's.
            db.Add(RememberedMark.Give(_from, _game, Mark.Ok, Now));
            db.Add(RememberedMark.Give(_from, _game2, Mark.No, Now.AddMinutes(5)));
            db.Add(RememberedMark.Give(_to, _game2, Mark.Ok, Now.AddMinutes(1)));
            db.SaveChanges();
        }

        using (var db = Seating())
        {
            db.Database.EnsureCreated();
            var plan = SeatingPlan.Start(_clash);
            plan.SetGames([new TableGame(_game, _from, 2, 4), new TableGame(_game2, _other, 2, 4)]);
            plan.Seat(_to, 2);
            plan.Publish([_from, _to, _other], Now);
            // A proposal that names the name-only person in the rule data it was built with (#55).
            plan.Keep("Borda", null, 1, Now, new GameKnights.Seating.Contracts.TableProposal([], null), new SeatingSnapshot(new ProposalRuleData(
                [new GameKnights.Seating.Contracts.KeepApartPairDto(Guid.NewGuid(), _from, _other)], [_from, _other])));
            plan.Keep("ByHand", null, 1, Now, new GameKnights.Seating.Contracts.TableProposal([], null));
            db.Add(plan);
            db.SaveChanges();
            var repo = new PlacementSettingsRepository(db);
            repo.SetAsync("rule:KeepApart:data", $"[[\"{_from.Value}\",\"{_other.Value}\"]]", default).GetAwaiter().GetResult();
            repo.SetAsync("newcomers", $"[\"{_from.Value}\"]", default).GetAwaiter().GetResult();
            repo.SaveAsync(default).GetAwaiter().GetResult();
        }
    }

    [Fact]
    public async Task A_merge_then_its_undo_puts_every_modules_data_back_clashing_entries_included()
    {
        var before = await StateAsync();

        await HandleAsync(new PeopleMerged(_from, _to, _to, Channel.SignedIn));
        var merged = await StateAsync();
        Assert.NotEqual(before, merged);
        using (var db = Selection())
        {
            Assert.DoesNotContain(await db.Ballots.ToListAsync(TestContext.Current.CancellationToken), b => b.PersonId == _from);
        }

        await HandleAsync(new NameClaimUndone(_to, _from, _other));

        Assert.Equal(before, await StateAsync());
    }

    [Fact]
    public async Task A_merge_moves_the_names_remembered_marks_to_the_account_keeping_the_later_of_a_clash()
    {
        await HandleAsync(new PeopleMerged(_from, _to, _to, Channel.SignedIn));

        using var db = Selection();
        var marks = await db.RememberedMarks.ToListAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(marks, m => m.PersonId == _from);
        Assert.Equal(2, marks.Count);
        Assert.Equal(Mark.Ok, marks.Single(m => m.GameId == _game).Mark);
        Assert.Equal(Mark.No, marks.Single(m => m.GameId == _game2).Mark);
        Assert.All(marks, m => Assert.Equal(_to, m.PersonId));
    }

    [Fact]
    public async Task A_merge_repoints_a_proposals_rule_data_and_keeps_it_as_it_was_for_undo()
    {
        await HandleAsync(new PeopleMerged(_from, _to, _to, Channel.SignedIn));

        using (var db = Seating())
        {
            var plan = await db.Set<SeatingPlan>().SingleAsync(TestContext.Current.CancellationToken);
            var data = plan.Proposals[0].Snapshot!.RuleData;
            Assert.False(data.Names(_from));
            Assert.Equal([_to, _other], data.Newcomers);
            Assert.Equal((_to, _other), (data.KeepApart[0].PersonA, data.KeepApart[0].PersonB));
            Assert.Null(plan.Proposals[1].Snapshot);
            var record = await new MergeRecords<RepointPlacementData>(db).FindAsync(_from, _to, TestContext.Current.CancellationToken);
            var kept = JsonSerializer.Deserialize<Dictionary<string, string>>(record!.Payload, MergeJson.Options)!;
            Assert.Contains($"plan:{_clash.Value}:proposals", kept.Keys);
            Assert.Contains(_from.Value.ToString(), kept[$"plan:{_clash.Value}:proposals"], StringComparison.OrdinalIgnoreCase);
        }

        await HandleAsync(new NameClaimUndone(_to, _from, _other));
        Assert.Equal(0, _planSaves); // each handler commits once, through the one Seating context
    }

    [Fact]
    public async Task Each_merge_record_is_undone_once()
    {
        await HandleAsync(new PeopleMerged(_from, _to, _to, Channel.SignedIn));
        await HandleAsync(new NameClaimUndone(_to, _from, _other));
        var undone = await StateAsync();

        await HandleAsync(new NameClaimUndone(_to, _from, _other));

        Assert.Equal(undone, await StateAsync());
    }

    private async Task HandleAsync(PeopleMerged e)
    {
        using (var db = Nights())
        {
            await new RepointMergedRegistrations(new GameNightRepository(db), new MergeRecords<GameNight>(db), _clock, new NoPhaseOpen()).HandleAsync(e, default);
        }

        using (var db = Members())
        {
            await new EndMergedMembership(new MembershipRepository(db), new MergeRecords<ClubMembership>(db), _clock).HandleAsync(e, default);
        }

        using (var db = Selection())
        using (var nights = Nights())
        {
            await new RepointMergedSelection(new SelectionRepository(db), new MergeRecords<Ballot>(db), _clock, new GameNightQueries(new GameNightRepository(nights), null!, _clock)).HandleAsync(e, default);
        }

        using (var db = Seating())
        {
            await new RepointMergedSeats(new SeatingRepository(db), new MergeRecords<SeatingPlan>(db), _clock).HandleAsync(e, default);
        }

        using (var db = Seating())
        {
            await new RepointPlacementData(new PlacementSettingsRepository(db), new MergeRecords<RepointPlacementData>(db), _clock, CountingSaves.Wrap<ISeatingRepository>(new SeatingRepository(db), () => _planSaves++)).HandleAsync(e, default);
        }
    }

    /// <summary>Saves made through the plans repository by the placement-data handlers: none, as each commits once (#55).</summary>
    private int _planSaves;

    private async Task HandleAsync(NameClaimUndone e)
    {
        using (var db = Nights())
        {
            await new UndoMergedRegistrations(new GameNightRepository(db), new MergeRecords<GameNight>(db), _clock, new NoPhaseOpen()).HandleAsync(e, default);
        }

        using (var db = Members())
        {
            await new UndoMergedMembership(new MembershipRepository(db), new MergeRecords<ClubMembership>(db), _clock).HandleAsync(e, default);
        }

        using (var db = Selection())
        {
            await new UndoMergedSelection(new SelectionRepository(db), new MergeRecords<Ballot>(db), _clock).HandleAsync(e, default);
        }

        using (var db = Seating())
        {
            await new UndoMergedSeats(new SeatingRepository(db), new MergeRecords<SeatingPlan>(db), _clock).HandleAsync(e, default);
        }

        using (var db = Seating())
        {
            await new UndoMergedPlacementData(new PlacementSettingsRepository(db), new MergeRecords<RepointPlacementData>(db), _clock, CountingSaves.Wrap<ISeatingRepository>(new SeatingRepository(db), () => _planSaves++)).HandleAsync(e, default);
        }
    }

    /// <summary>Every module's data for the two people, as one comparable text.</summary>
    private async Task<string> StateAsync()
    {
        var state = new List<object>();
        using (var db = Nights())
        {
            foreach (var n in (await db.GameNights.ToListAsync(TestContext.Current.CancellationToken)).OrderBy(n => n.Date))
            {
                state.Add(n.Registrations.OrderBy(r => r.PersonId.Value).Select(r => new { r.PersonId, r.RegisteredAt, r.Channel, r.Withdrawn }).ToList());
            }
        }

        using (var db = Members())
        {
            state.Add((await db.Memberships.ToListAsync(TestContext.Current.CancellationToken)).OrderBy(m => m.PersonId.Value).Select(m => new { m.PersonId, m.Role, m.JoinedAt, m.IsSystemAdmin }).ToList());
        }

        using (var db = Selection())
        {
            state.Add((await db.Ballots.ToListAsync(TestContext.Current.CancellationToken)).OrderBy(b => b.Id).Select(b => b.Snapshot()).ToList());
            state.Add((await db.Nominations.ToListAsync(TestContext.Current.CancellationToken)).Select(n => new { n.Id, n.HostPersonId, n.CopyOwnerPersonId, n.Number }).ToList());
            state.Add((await db.RememberedMarks.ToListAsync(TestContext.Current.CancellationToken)).OrderBy(m => m.Id).Select(m => m.Snapshot()).ToList());
        }

        using (var db = Seating())
        {
            var plan = await db.Set<SeatingPlan>().SingleAsync(TestContext.Current.CancellationToken);
            state.Add(plan.Draft.Select(t => new { t.TableNo, t.Host, t.Seats }).ToList());
            state.Add(plan.Published!.Select(t => new { t.TableNo, t.Host, t.Seats }).ToList());
            state.Add(plan.Proposals.Select(p => new { p.Id, p.Snapshot?.RuleData.KeepApart, p.Snapshot?.RuleData.Newcomers }).ToList());
            state.Add(await new PlacementSettingsRepository(db).GetAllAsync(default));
        }

        return JsonSerializer.Serialize(state);
    }

    private static BallotSnapshot Snapshot(GameNightId night, PersonId person, GameId first) =>
        new(Guid.NewGuid(), night.Value, person.Value, [first.Value], [], [], new Dictionary<Guid, TeachAnswer>(), Channel.OpenLink, false, Now);

    private static SqliteConnection Open()
    {
        var c = new SqliteConnection("DataSource=:memory:");
        c.Open();
        return c;
    }

    private GameNightsDbContext Nights() => new(new DbContextOptionsBuilder<GameNightsDbContext>().UseSqlite(_nights).Options);

    private MembershipDbContext Members() => new(new DbContextOptionsBuilder<MembershipDbContext>().UseSqlite(_membership).Options);

    private SelectionDbContext Selection() => new(new DbContextOptionsBuilder<SelectionDbContext>().UseSqlite(_selection).Options);

    private SeatingDbContext Seating() => new(new DbContextOptionsBuilder<SeatingDbContext>().UseSqlite(_seating).Options);

    public void Dispose()
    {
        _nights.Dispose();
        _membership.Dispose();
        _selection.Dispose();
        _seating.Dispose();
    }
}

/// <summary>No phase is open on any night: a merge gives nobody a place.</summary>
public sealed class NoPhaseOpen : GameKnights.GameNights.Contracts.INightPhaseState
{
    public Task<bool> IsAnyPhaseOpenAsync(GameNightId nightId, CancellationToken ct) => Task.FromResult(false);
}

/// <summary>Forwards every call to the real repository, counting each SaveAsync.</summary>
public class CountingSaves : DispatchProxy
{
    private object _inner = null!;
    private Action _saved = null!;

    public static T Wrap<T>(T inner, Action saved) where T : class
    {
        var proxy = Create<T, CountingSaves>();
        var counting = (CountingSaves)(object)proxy;
        counting._inner = inner;
        counting._saved = saved;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod!.Name == "SaveAsync")
        {
            _saved();
        }

        return targetMethod.Invoke(_inner, args);
    }
}