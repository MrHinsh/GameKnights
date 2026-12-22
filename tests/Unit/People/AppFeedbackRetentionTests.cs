using GameKnights.People.Application;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.People;

/// <summary>Feedback retention (#113, data-model.md AppFeedback.GivenAt): deleted 365 days after it was given.</summary>
public sealed class AppFeedbackRetentionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task The_purge_removes_feedback_given_366_days_ago_and_keeps_364_days()
    {
        var repo = new AppFeedbackTests.Rows();
        var request = new AppFeedbackRequest("How can we make the app better?", "Switching back to Sheet view", "Old", false);
        repo.Add(AppFeedback.Give(PersonId.New(), request, Now.AddDays(-366)).Value!);
        repo.Add(AppFeedback.Give(PersonId.New(), request with { Answer = "Recent" }, Now.AddDays(-364)).Value!);

        var removed = await new PurgeAppFeedback(repo, new FakeTimeProvider(Now)).PurgeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, removed);
        Assert.Equal("Recent", Assert.Single(repo.All).Answer);
    }
}
