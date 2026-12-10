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

    public string Channels() => Base + "/me/notifications";
}
