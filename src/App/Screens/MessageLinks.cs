using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Infrastructure.DataProtection;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.Notifications.Application;
using BoardGameClub.SharedKernel;

namespace BoardGameClub.App.Screens;

/// <summary>Absolute links for emails: the site address comes from Site:BaseUrl.</summary>
public sealed class MessageLinks(IConfiguration config, IGameNightQueries nights, IMembershipQueries membership, TableLinkTokens tableLinks) : IMessageLinks
{
    private string Base => (config["Site:BaseUrl"] ?? "http://localhost:5080").TrimEnd('/');

    public string HostCall() => Base + "/host-call";

    public async Task<string> OpenLinkAsync(GameNightId night, CancellationToken ct) =>
        Base + "/n/" + await nights.GetOpenLinkTokenAsync(night, ct);

    public async Task<string> TablesLinkAsync(GameNightId night, CancellationToken ct)
    {
        var n = (await nights.GetAsync(night, ct))!;
        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var ends = n.Date.ToDateTime(n.ClosingTime);
        return Base + "/t/" + tableLinks.Create(night, new DateTimeOffset(ends, zone.GetUtcOffset(ends)).AddDays(7));
    }

    public string Channels() => Base + "/me/channels";
}
