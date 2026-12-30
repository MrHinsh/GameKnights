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

    /// <summary>Every call holds until this finishes, as BGG's gate does; it is set anew by <see cref="Hold"/>.</summary>
    private Task _gate = Task.CompletedTask;

    /// <summary>Holds every call from now on, as a long BGG call at the gate does, until the source returned is completed.</summary>
    public TaskCompletionSource Hold()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gate = gate.Task;
        return gate;
    }

    /// <summary>Each search call, with the text asked for.</summary>
    public List<string> SearchCalls { get; } = [];

    /// <summary>Each call for one game, with its id.</summary>
    public List<int> GetCalls { get; } = [];

    public int Calls => SearchCalls.Count + GetCalls.Count + ManyCalls.Count;

    public async Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
    {
        SearchCalls.Add(query);
        await _gate.WaitAsync(ct);
        ThrowIfDown();
        return SearchHits ?? [.. Games.Values
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(g => new ReferenceSearchHit(g.BggId, g.Name, null))];
    }

    public async Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
    {
        GetCalls.Add(bggId);
        await _gate.WaitAsync(ct);
        ThrowIfDown();
        return Games.GetValueOrDefault(bggId);
    }

    /// <summary>Each batched details call, with the ids asked for.</summary>
    public List<IReadOnlyCollection<int>> ManyCalls { get; } = [];

    /// <summary>Search hits as BGG gives them, when set (for example an alternate name).</summary>
    public List<ReferenceSearchHit>? SearchHits { get; set; }

    /// <summary>BGG answers searches but not calls for details.</summary>
    public bool DetailsDown { get; set; }

    public async Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        ManyCalls.Add(bggIds);
        await _gate.WaitAsync(ct);
        ThrowIfDown();
        return DetailsDown
            ? throw new BggUnavailableException("BGG gave no details (fake).")
            : [.. bggIds.Select(Games.GetValueOrDefault).OfType<GameReferenceData>()];
    }

    private void ThrowIfDown()
    {
        if (Down)
        {
            throw new BggUnavailableException("BGG is down (fake).");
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
