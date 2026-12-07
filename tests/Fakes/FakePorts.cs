using BoardGameClub.Games.Application;
using BoardGameClub.Games.Domain;
using BoardGameClub.Notifications.Application;
using BoardGameClub.People.Application;
using BoardGameClub.Seating.Application;
using BoardGameClub.Selection.Application;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.Tests.Fakes;

/// <summary>BGG stand-in: answers from the games you add; set Down to simulate an outage.</summary>
public sealed class FakeGameReference : IGameReference
{
    public Dictionary<int, GameReferenceData> Games { get; } = [];
    public bool Down { get; set; }

    public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct)
    {
        ThrowIfDown();
        return Task.FromResult<IReadOnlyList<ReferenceSearchHit>>(Games.Values
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(g => new ReferenceSearchHit(g.BggId, g.Name, null)).ToList());
    }

    public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
    {
        ThrowIfDown();
        return Task.FromResult(Games.GetValueOrDefault(bggId));
    }

    private void ThrowIfDown()
    {
        if (Down)
        {
            throw new HttpRequestException("BGG is down (fake).");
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

/// <summary>Unsigned table links "night|expiresTicks", checked against a clock.</summary>
public sealed class PlainTableLinks(TimeProvider clock) : ITableLinks
{
    public string Create(GameNightId night, DateTimeOffset expires) => $"{night.Value}|{expires.UtcTicks}";

    public GameNightId? Read(string token)
    {
        var parts = token.Split('|');
        return parts.Length == 2 && Guid.TryParse(parts[0], out var g) && long.TryParse(parts[1], out var ticks)
               && clock.GetUtcNow().UtcTicks < ticks
            ? new GameNightId(g)
            : null;
    }
}

public sealed class RecordingLiveVotes : ILiveVotes
{
    public List<(GameNightId Night, IReadOnlyList<RankedCount> Counts)> Published { get; } = [];

    public Task RankedCountsChangedAsync(GameNightId night, IReadOnlyList<RankedCount> counts, CancellationToken ct)
    {
        Published.Add((night, counts));
        return Task.CompletedTask;
    }
}
