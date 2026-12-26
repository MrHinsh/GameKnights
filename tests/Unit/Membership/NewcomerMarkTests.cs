using GameKnights.Membership.Application;
using GameKnights.Membership.Contracts;
using GameKnights.Membership.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.Membership;

/// <summary>FR-022b: the newcomer mark is Membership's: organisers only, audited, and it follows a merged person.</summary>
public class NewcomerMarkTests
{
    private readonly InMemoryMemberships _repo = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero));
    private readonly PersonId _organiser = PersonId.New(), _ann = PersonId.New(), _ben = PersonId.New();

    public NewcomerMarkTests()
    {
        _repo.Add(ClubMembership.Join(_organiser, Role.Organiser, _clock.GetUtcNow()));
        _repo.Add(ClubMembership.Join(_ann, Role.Member, _clock.GetUtcNow()));
        _repo.Add(ClubMembership.Join(_ben, Role.Member, _clock.GetUtcNow()));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Marks_are_organisers_only_audited_and_read_back_as_new_or_not_new()
    {
        var mark = new MarkNewcomers(_repo, _clock);

        Assert.Equal("organisers-only", (await mark.SetAsync(_ann, true, _ben, Ct)).Refusal!.Code);
        Assert.Equal([_ann], (await mark.SetAsync(_ann, true, _organiser, Ct)).Value!);
        Assert.Empty((await mark.SetAsync(_ann, false, _organiser, Ct)).Value!);

        Assert.Equal(2, _repo.Events.Events.OfType<NewcomerMarkChanged>().Count());
        var marks = await new MembershipQueries(_repo).GetNewcomerMarksAsync(Ct);
        Assert.Equal(new Dictionary<PersonId, bool> { [_ann] = false }, marks);
    }

    [Fact]
    public async Task A_merged_name_only_members_mark_moves_to_the_account_and_back_on_undo()
    {
        await new MarkNewcomers(_repo, _clock).SetAsync(_ann, true, _organiser, Ct);
        var records = new ListMergeRecords();

        await new EndMergedMembership(_repo, records, _clock).HandleAsync(new GameKnights.People.Contracts.PeopleMerged(_ann, _ben, _organiser, Channel.SignedIn), Ct);
        Assert.True((await _repo.GetMembershipAsync(_ben, Ct))!.NewcomerMark);

        await new UndoMergedMembership(_repo, records, _clock).HandleAsync(new GameKnights.People.Contracts.NameClaimUndone(_ben, _ann, _organiser), Ct);
        Assert.Null((await _repo.GetMembershipAsync(_ben, Ct))!.NewcomerMark);
        Assert.True((await _repo.GetMembershipAsync(_ann, Ct))!.NewcomerMark);
    }

    private sealed class ListMergeRecords : IMergeRecords<ClubMembership>
    {
        private readonly List<MergeRecord> _all = [];
        public void Add(PersonId from, PersonId to, string payload, DateTimeOffset at) =>
            _all.Add(new MergeRecord { Id = Guid.NewGuid(), Kind = nameof(ClubMembership), From = from.Value, To = to.Value, Payload = payload, At = at });
        public Task<MergeRecord?> FindAsync(PersonId from, PersonId to, CancellationToken ct) =>
            Task.FromResult(_all.Where(r => r.From == from.Value && r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At).FirstOrDefault());
        public Task<IReadOnlyList<MergeRecord>> GetMergedIntoAsync(PersonId to, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MergeRecord>>([.. _all.Where(r => r.To == to.Value && r.UndoneAt == null).OrderByDescending(r => r.At)]);
    }
}
