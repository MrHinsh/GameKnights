using GameKnights.Membership.Contracts;
using GameKnights.Notifications.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Host.Links;

/// <summary>Absolute links for emails: the site address comes from Site:BaseUrl; every attendee link is the club link.</summary>
public sealed class MessageLinks(IConfiguration config, IClubLink clubLink) : IMessageLinks
{
    private string Base => (config["Site:BaseUrl"] ?? "http://localhost:5080").TrimEnd('/');

    public string HostCall() => Base + "/host-call";

    public async Task<string> ClubLinkAsync(GameNightId night, CancellationToken ct) =>
        $"{Base}/n/{Uri.EscapeDataString(await clubLink.GetTokenAsync(ct))}/nights/{night.Value}";

    public async Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct) =>
        await ClubLinkAsync(night, ct) + "#tables";

    // Opens the Night page for this visit, whatever view the person keeps: its "Can't come?" withdraws from there (#113).
    public async Task<string> PlaceOnNightLinkAsync(GameNightId night, CancellationToken ct) =>
        await ClubLinkAsync(night, ct) + "?view=guided";

    public string Channels() => Base + "/me/notifications";
}
