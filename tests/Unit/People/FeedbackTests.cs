using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// Feedback (#113, data-model.md Feedback): the general form for any question. Feedback.Question, Feedback.AskedWhere,
/// Feedback.Answer (plain text, 0-1000, trimmed), Feedback.ContactOk, Feedback.GivenAt (the server's clock) and
/// Feedback.PersonId (the giver; a merge repoints it).
/// </summary>
public sealed class FeedbackTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly FeedbackRequest Switching = new("How can we make the app better?", "Switching back to Sheet view", "  Bigger buttons  ", true);

    [Fact]
    public void Feedback_is_kept_in_the_general_form_with_the_answer_trimmed_and_the_servers_person_and_time()
    {
        var person = PersonId.New();
        var made = Feedback.Give(person, Switching, Now);

        Assert.True(made.IsSuccess);
        var f = made.Value!;
        Assert.Equal(("How can we make the app better?", "Switching back to Sheet view", "Bigger buttons", true, person, Now),
            (f.Question, f.AskedWhere, f.Answer, f.ContactOk, f.PersonId, f.GivenAt));
    }

    [Fact]
    public void Empty_text_with_no_tick_is_not_stored_but_a_tick_alone_is()
    {
        Assert.Null(Feedback.Give(PersonId.New(), Switching with { Answer = "   ", ContactOk = false }, Now).Value);
        Assert.NotNull(Feedback.Give(PersonId.New(), Switching with { Answer = "", ContactOk = true }, Now).Value);
    }

    [Fact]
    public void An_answer_over_1000_characters_is_refused()
    {
        var made = Feedback.Give(PersonId.New(), Switching with { Answer = new string('x', 1001) }, Now);
        Assert.Equal("feedback-too-long", made.Refusal?.Code);
        Assert.True(Feedback.Give(PersonId.New(), Switching with { Answer = new string('x', 1000) }, Now).IsSuccess);
    }

    [Fact]
    public void A_question_and_where_it_was_asked_are_required()
    {
        Assert.Equal("feedback-invalid", Feedback.Give(PersonId.New(), Switching with { Question = " " }, Now).Refusal?.Code);
        Assert.Equal("feedback-invalid", Feedback.Give(PersonId.New(), Switching with { AskedWhere = "" }, Now).Refusal?.Code);
    }

    [Fact]
    public async Task Sending_stores_one_row_and_just_switching_stores_none()
    {
        var repo = new Rows();
        var send = new SendFeedback(repo, new FakeTimeProvider(Now));
        var person = PersonId.New();

        Assert.True((await send.SendAsync(person, Switching, TestContext.Current.CancellationToken)).Value);
        Assert.False((await send.SendAsync(person, Switching with { Answer = "", ContactOk = false }, TestContext.Current.CancellationToken)).Value);
        Assert.Single(repo.All);
    }

    [Fact]
    public async Task A_merge_repoints_the_feedback_to_the_account()
    {
        var repo = new Rows();
        var (nameOnly, account) = (PersonId.New(), PersonId.New());
        repo.Add(Feedback.Give(nameOnly, Switching, Now).Value!);

        await new RepointMergedFeedback(repo, new MergeRecordList<Feedback>(), new FakeTimeProvider(Now)).HandleAsync(new PeopleMerged(nameOnly, account, account, Channel.SignedIn), TestContext.Current.CancellationToken);

        Assert.Equal(account, Assert.Single(repo.All).PersonId);
    }

    [Fact]
    public async Task Undoing_a_claim_gives_the_moved_feedback_back_and_keeps_the_account_s_own()
    {
        var repo = new Rows();
        var records = new MergeRecordList<Feedback>();
        var clock = new FakeTimeProvider(Now);
        var (nameOnly, account) = (PersonId.New(), PersonId.New());
        var theirs = Feedback.Give(nameOnly, Switching, Now).Value!;
        var mine = Feedback.Give(account, Switching with { Answer = "The account's own" }, Now).Value!;
        repo.Add(theirs);
        repo.Add(mine);

        await new RepointMergedFeedback(repo, records, clock).HandleAsync(new PeopleMerged(nameOnly, account, account, Channel.SignedIn), TestContext.Current.CancellationToken);
        Assert.Equal(account, theirs.PersonId);

        await new UndoMergedFeedback(repo, records, clock).HandleAsync(new NameClaimUndone(account, nameOnly, PersonId.New()), TestContext.Current.CancellationToken);

        Assert.Equal(nameOnly, theirs.PersonId);
        Assert.Equal(account, mine.PersonId);
    }

    internal sealed class Rows : IFeedbackRepository
    {
        public List<Feedback> All { get; } = [];

        public void Add(Feedback feedback) => All.Add(feedback);

        public Task<IReadOnlyList<Feedback>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Feedback>>([.. All.Where(f => (from is null || f.GivenAt >= from) && (to is null || f.GivenAt < to)).OrderByDescending(f => f.GivenAt)]);

        public Task<IReadOnlyList<Feedback>> ForPersonAsync(PersonId person, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Feedback>>([.. All.Where(f => f.PersonId == person)]);

        public Task<int> DeleteGivenBeforeAsync(DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(All.RemoveAll(f => f.GivenAt < cutoff));

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
