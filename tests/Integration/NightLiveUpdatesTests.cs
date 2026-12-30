using System.Text.Json;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.LiveUpdates.SignalR;
using Microsoft.AspNetCore.SignalR;

namespace GameKnights.Tests.Integration;

/// <summary>#45: anyone can listen to <c>/hubs/votes</c>, so it carries the ranked counts alone; who chose what goes to the app's own pages.</summary>
public class NightLiveUpdatesTests
{
    private static readonly GameNightId Night = GameNightId.New();
    private static readonly RankedCount[] Counts = [new(Guid.NewGuid(), 2)];
    private static readonly BallotSaved Ballot = new(Guid.NewGuid(), [Guid.NewGuid()], [], [], false, null, DateTimeOffset.UnixEpoch, Counts, 1);

    private readonly RecordingHub _hub = new();
    private readonly SignalRLiveUpdates _updates;

    public NightLiveUpdatesTests() => _updates = new(_hub);

    [Fact]
    public async Task A_saved_ballot_and_an_out_of_date_night_reach_pages_and_never_the_hub()
    {
        var heard = new List<object>();
        using var ballots = _updates.Watch<BallotSaved>(SelectionLiveTopics.BallotSavedFor(Night.Value), heard.Add);
        using var nights = _updates.Watch<NightOutOfDate>(SelectionLiveTopics.NightOutOfDateFor(Night.Value), n => heard.Add(n));
        var live = new NightLiveUpdates(_updates);

        await live.BallotSavedAsync(Night, Ballot, TestContext.Current.CancellationToken);
        await live.NightOutOfDateAsync(Night, TestContext.Current.CancellationToken);

        Assert.Equal([Ballot, new NightOutOfDate(Night.Value)], heard);
        Assert.Empty(_hub.Sent);
    }

    [Fact]
    public async Task The_hub_sends_the_night_and_each_games_count()
    {
        await new NightLiveUpdates(_updates).RankedCountsChangedAsync(Night, Counts, TestContext.Current.CancellationToken);

        var (group, method, args) = Assert.Single(_hub.Sent);
        Assert.Equal(LiveUpdatesHub.Group(Night.Value), group);
        Assert.Equal("RankedCounts", method);
        Assert.Equal(
            $$"""["{{Night.Value}}",[{"gameId":"{{Counts[0].GameId}}","count":2}]]""",
            JsonSerializer.Serialize(args, JsonSerializerOptions.Web));
    }

    private sealed class RecordingHub : IHubContext<LiveUpdatesHub>, IHubClients
    {
        public List<(string Group, string Method, object?[] Args)> Sent { get; } = [];

        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();
        public IClientProxy Group(string groupName) => new Proxy(groupName, Sent);
        public IClientProxy All => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
        public IClientProxy User(string userId) => throw new NotSupportedException();
        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

        private sealed class Proxy(string group, List<(string, string, object?[])> sent) : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                sent.Add((group, method, args));
                return Task.CompletedTask;
            }
        }
    }
}
