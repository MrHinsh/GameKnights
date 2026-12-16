using System.Text.Json;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Data;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Tests.Unit.Selection;

/// <summary>#54: each host call event is audited with the channel it was raised with, and old outbox payloads still deliver.</summary>
public class NominationAuditEventTests
{
    private static readonly GameNightId Night = new(Guid.NewGuid());
    private static readonly GameId Game = new(Guid.NewGuid());
    private static readonly PersonId Host = new(Guid.NewGuid());
    private static readonly PersonId Actor = new(Guid.NewGuid());

    public static TheoryData<Channel> Channels => [Channel.SignedIn, Channel.OpenLink, Channel.Proxy, Channel.System, Channel.Import];

    [Theory]
    [MemberData(nameof(Channels))]
    public void Every_host_call_event_is_audited_with_the_channel_it_carries(Channel channel)
    {
        IAuditableEvent[] events =
        [
            new Nominated(Night, Game, Host, Actor, channel),
            new NominationPreferred(Night, Game, Host, Actor, channel),
            new NominationWithdrawn(Night, Game, Host, Actor, channel),
            new NominationChanged(Night, Game, Host, Actor, channel, "players 2-4"),
        ];

        Assert.All(events, e =>
        {
            Assert.Equal(channel, e.Channel);
            Assert.Equal(Actor, e.Actor);
            Assert.Equal($"{Night}/{Game}", e.Subject);
        });
        Assert.Equal(["Nominated", "NominationPreferred", "NominationWithdrawn", "NominationChanged"], events.Select(e => e.Action));
    }

    [Fact]
    public void A_proxy_nomination_is_always_audited_as_proxy() =>
        Assert.Equal(Channel.Proxy, new NominatedForMember(Night, Game, Host, Actor).Channel);

    [Fact]
    public void A_withdrawal_saved_in_the_outbox_before_the_fix_delivers_with_the_label_it_had()
    {
        // Before #54 the channel was a computed property, always SignedIn, and was written into the payload.
        string J<T>(T v) => JsonSerializer.Serialize(v, OutboxDbContextBase.JsonOptions);
        var old = $$"""{"gameNightId":{{J(Night)}},"gameId":{{J(Game)}},"host":{{J(Host)}},"actor":{{J(Actor)}},"channel":0,"action":"NominationWithdrawn","subject":"x","before":null,"after":null,"eventId":"{{Guid.NewGuid()}}","occurredAt":"2026-12-01T10:00:00+00:00"}""";

        var read = JsonSerializer.Deserialize<NominationWithdrawn>(old, OutboxDbContextBase.JsonOptions)!;

        Assert.Equal(Channel.SignedIn, read.Channel);
        Assert.Equal(Host, read.Host);
        Assert.Equal(Actor, read.Actor);
    }

    [Fact]
    public void A_new_withdrawal_round_trips_through_the_outbox_with_its_channel()
    {
        var json = JsonSerializer.Serialize(new NominationWithdrawn(Night, Game, Host, Actor, Channel.OpenLink), OutboxDbContextBase.JsonOptions);

        Assert.Equal(Channel.OpenLink, JsonSerializer.Deserialize<NominationWithdrawn>(json, OutboxDbContextBase.JsonOptions)!.Channel);
    }
}
