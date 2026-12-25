using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// Feedback (#113): the general form for any question. AppFeedback.Question, AppFeedback.Moment,
/// AppFeedback.Answer (plain text, 0-1000, trimmed), AppFeedback.MayContact, AppFeedback.GivenAt (the server's clock) and
/// AppFeedback.PersonId (the giver; a merge repoints it).
/// </summary>
public sealed class AppFeedbackTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 20, 0, 0, TimeSpan.Zero);
    private static readonly AppFeedbackRequest Switching = new("How can we make the app better?", "whole-night-chosen-while-reading-night", "  Bigger buttons  ", true);

    [Fact]
    public void Feedback_is_kept_in_the_general_form_with_the_answer_trimmed_and_the_servers_person_and_time()
    {
        var person = PersonId.New();
        var made = AppFeedback.Give(person, Switching, Now);

        Assert.True(made.IsSuccess);
        var f = made.Value!;
        Assert.Equal(("How can we make the app better?", "whole-night-chosen-while-reading-night", "Bigger buttons", true, person, Now),
            (f.Question, f.Moment, f.Answer, f.MayContact, f.PersonId, f.GivenAt));
    }

    [Fact]
    public void Empty_text_with_no_tick_is_not_stored_but_a_tick_alone_is()
    {
        Assert.Null(AppFeedback.Give(PersonId.New(), Switching with { Answer = "   ", MayContact = false }, Now).Value);
        Assert.NotNull(AppFeedback.Give(PersonId.New(), Switching with { Answer = "", MayContact = true }, Now).Value);
    }

    [Fact]
    public void An_answer_over_1000_characters_is_refused()
    {
        var made = AppFeedback.Give(PersonId.New(), Switching with { Answer = new string('x', 1001) }, Now);
        Assert.Equal("answer-too-long", made.Refusal?.Code);
        Assert.True(AppFeedback.Give(PersonId.New(), Switching with { Answer = new string('x', 1000) }, Now).IsSuccess);
    }

    [Fact]
    public void A_question_and_the_moment_it_was_asked_are_required()
    {
        Assert.Equal("feedback-invalid", AppFeedback.Give(PersonId.New(), Switching with { Question = " " }, Now).Refusal?.Code);
        Assert.Equal("feedback-invalid", AppFeedback.Give(PersonId.New(), Switching with { Moment = "" }, Now).Refusal?.Code);
    }

    [Fact]
    public void A_question_or_moment_over_200_characters_is_refused()
    {
        var (longest, over) = (new string('x', 200), new string('x', 201));
        Assert.True(AppFeedback.Give(PersonId.New(), Switching with { Question = longest, Moment = longest }, Now).IsSuccess);
        Assert.Equal("feedback-invalid", AppFeedback.Give(PersonId.New(), Switching with { Question = over }, Now).Refusal?.Code);
        Assert.Equal("feedback-invalid", AppFeedback.Give(PersonId.New(), Switching with { Moment = over }, Now).Refusal?.Code);
    }

    [Fact]
    public async Task Sending_stores_one_row_and_just_switching_stores_none()
    {
        var repo = new Rows();
        var give = new GiveAppFeedback(repo, new FakeTimeProvider(Now));
        var person = PersonId.New();

        Assert.True((await give.GiveAsync(person, Switching, TestContext.Current.CancellationToken)).Value);
        Assert.False((await give.GiveAsync(person, Switching with { Answer = "", MayContact = false }, TestContext.Current.CancellationToken)).Value);
        Assert.Single(repo.All);
    }

    [Fact]
    public async Task A_merge_repoints_the_feedback_to_the_account()
    {
        var repo = new Rows();
        var (nameOnly, account) = (PersonId.New(), PersonId.New());
        repo.Add(AppFeedback.Give(nameOnly, Switching, Now).Value!);

        await new RepointMergedAppFeedback(repo, new MergeRecordList<AppFeedback>(), new FakeTimeProvider(Now)).HandleAsync(new PeopleMerged(nameOnly, account, account, Channel.SignedIn), TestContext.Current.CancellationToken);

        Assert.Equal(account, Assert.Single(repo.All).PersonId);
    }

    [Fact]
    public async Task Undoing_a_claim_gives_the_moved_feedback_back_and_keeps_the_account_s_own()
    {
        var repo = new Rows();
        var records = new MergeRecordList<AppFeedback>();
        var clock = new FakeTimeProvider(Now);
        var (nameOnly, account) = (PersonId.New(), PersonId.New());
        var theirs = AppFeedback.Give(nameOnly, Switching, Now).Value!;
        var mine = AppFeedback.Give(account, Switching with { Answer = "The account's own" }, Now).Value!;
        repo.Add(theirs);
        repo.Add(mine);

        await new RepointMergedAppFeedback(repo, records, clock).HandleAsync(new PeopleMerged(nameOnly, account, account, Channel.SignedIn), TestContext.Current.CancellationToken);
        Assert.Equal(account, theirs.PersonId);

        await new UndoMergedAppFeedback(repo, records, clock).HandleAsync(new NameClaimUndone(account, nameOnly, PersonId.New()), TestContext.Current.CancellationToken);

        Assert.Equal(nameOnly, theirs.PersonId);
        Assert.Equal(account, mine.PersonId);
    }

    internal sealed class Rows : IAppFeedbackRepository
    {
        public List<AppFeedback> All { get; } = [];

        public void Add(AppFeedback feedback) => All.Add(feedback);

        public Task<IReadOnlyList<AppFeedback>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AppFeedback>>([.. All.Where(f => (from is null || f.GivenAt >= from) && (to is null || f.GivenAt < to)).OrderByDescending(f => f.GivenAt)]);

        public Task<IReadOnlyList<AppFeedback>> ForPersonAsync(PersonId person, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AppFeedback>>([.. All.Where(f => f.PersonId == person)]);

        public Task<int> DeleteGivenBeforeAsync(DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(All.RemoveAll(f => f.GivenAt < cutoff));

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
