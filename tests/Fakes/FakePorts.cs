using GameKnights.Library.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.People.Application;
using GameKnights.Seating.Contracts;
using GameKnights.Selection.Application;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Tests.Fakes;

/// <summary>BGG stand-in: answers from the games you add; set Down to simulate an outage.</summary>
public sealed class FakeGameReference : IGameReference
{
    public Dictionary<int, GameReferenceData> Games { get; } = [];
    public bool Down { get; set; }
    /// <summary>How reading BGG goes wrong, when it does so other than by not answering.</summary>
    public Func<Exception>? Breaks { get; set; }

    public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
    {
        ThrowIfDown();
        if (SearchHits is not null)
        {
            return Task.FromResult<IReadOnlyList<ReferenceSearchHit>>(SearchHits);
        }

        return Task.FromResult<IReadOnlyList<ReferenceSearchHit>>(Games.Values
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(g => new ReferenceSearchHit(g.BggId, g.Name, null)).ToList());
    }

    public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
    {
        ThrowIfDown();
        return Task.FromResult(Games.GetValueOrDefault(bggId));
    }

    /// <summary>Each batched details call, with the ids asked for.</summary>
    public List<IReadOnlyCollection<int>> ManyCalls { get; } = [];

    /// <summary>Search hits as BGG gives them, when set (for example an alternate name).</summary>
    public List<ReferenceSearchHit>? SearchHits { get; set; }

    public Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        ThrowIfDown();
        ManyCalls.Add(bggIds);
        return Task.FromResult<IReadOnlyList<GameReferenceData>>(bggIds.Select(Games.GetValueOrDefault).OfType<GameReferenceData>().ToList());
    }

    private void ThrowIfDown()
    {
        if (Down)
        {
            throw new HttpRequestException("BGG is down (fake).");
        }

        if (Breaks is { } broken)
        {
            throw broken();
        }
    }
}

/// <summary>Identifies anyone whose claims carry "sub", "email" and "name".</summary>
public sealed class FakeIdentifyMembers : IIdentifyMembers
{
    public ExternalIdentity? Identify(IReadOnlyDictionary<string, string> claims) =>
        claims.TryGetValue("sub", out var sub) && claims.TryGetValue("email", out var email)
            ? new ExternalIdentity("fake", sub, email, claims.GetValueOrDefault("name") ?? email)
            : null;
}

public sealed class RecordingNotificationChannel : INotificationChannel
{
    public List<OutgoingNotification> Sent { get; } = [];

    public Task SendAsync(OutgoingNotification notification, CancellationToken ct)
    {
        Sent.Add(notification);
        return Task.CompletedTask;
    }
}

public sealed class RecordingNightLiveUpdates : INightLiveUpdates
{
    public List<(GameNightId Night, IReadOnlyList<RankedCount> Counts)> Counts { get; } = [];
    public List<(GameNightId Night, BallotSaved Ballot)> Ballots { get; } = [];
    public List<GameNightId> OutOfDate { get; } = [];

    public Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct)
    {
        Counts.Add((night, counts));
        return Task.CompletedTask;
    }

    public Task BallotSavedAsync(GameNightId night, BallotSaved ballot, CancellationToken ct)
    {
        Ballots.Add((night, ballot));
        return Task.CompletedTask;
    }

    public Task NightOutOfDateAsync(GameNightId night, CancellationToken ct)
    {
        OutOfDate.Add(night);
        return Task.CompletedTask;
    }
}
