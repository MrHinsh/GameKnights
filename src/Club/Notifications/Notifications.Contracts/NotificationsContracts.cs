using BoardGameClub.SharedKernel;

namespace BoardGameClub.Notifications.Contracts;

/// <summary>One message kind and whether the member gets it by email.</summary>
public sealed record ChannelSettingDto(string Kind, string Label, bool On);

/// <summary>Driving port: a member's email on/off per message kind (FR-028).</summary>
public interface IChannelPreferences
{
    Task<IReadOnlyList<ChannelSettingDto>> GetAsync(PersonId person, CancellationToken ct);

    Task<Result<IReadOnlyList<ChannelSettingDto>>> SetAsync(PersonId person, string kind, bool on, CancellationToken ct);
}
