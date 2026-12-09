using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.GameNights.Application;


public interface IGameNightRepository
{
    Task<GameNight?> GetAsync(GameNightId id, CancellationToken ct);
    Task<GameNight?> GetCurrentAsync(DateOnly today, CancellationToken ct);
    Task<IReadOnlyList<GameNight>> GetOpenAsync(CancellationToken ct);
    /// <summary>Every game night, past or coming, with a registration for the person.</summary>
    Task<IReadOnlyList<GameNight>> GetWithPersonAsync(PersonId person, CancellationToken ct);
    void Add(GameNight night);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class GameNightMap
{
    public static GameNightDto ToDto(this GameNight n) => new(
        n.Id, n.Date, n.StartTime, n.ClosingTime, n.Venue, n.Tables, n.Capacity,
        n.Status switch { GameNightStatus.Cancelled => GameNightStatusDto.Cancelled, GameNightStatus.Closed => GameNightStatusDto.Closed, _ => GameNightStatusDto.Open },
        n.OpenLinkClosed, n.Active.Count());

    public static RegistrationDto ToDto(this Registration r) => new(r.PersonId, r.RegisteredAt, r.Channel);
}

/// <summary>Who may change a registration, decided once for every GameNights use case.</summary>
internal static class Permissions
{
    public static async Task<(bool IsOrganiser, Refusal? Refusal)> CheckAsync(
        IPeopleQueries people, IMembershipQueries membership, PersonId target, PersonId? actor, Channel channel, CancellationToken ct)
    {
        if (actor is { } a && await membership.GetRoleAsync(a, ct) == RoleDto.Organiser)
        {
            return (true, null);
        }

        var person = await people.GetAsync(target, ct);
        if (person is null)
        {
            return (false, Refuse.NotFound("person-not-found", "We don't know that person."));
        }

        if (channel == Channel.OpenLink)
        {
            // Account holders' entries change only when they sign in, or by an organiser.
            return person.Kind == PersonKindDto.Account
                ? (false, Refuse.Forbidden("account-holder", $"{person.DisplayName} has an account, so they need to sign in to change this."))
                : (false, null);
        }

        return actor == target ? (false, null) : (false, Refuse.Forbidden("not-yours", "You can only change your own entries."));
    }
}

public sealed class ScheduleGameNightUseCase(IGameNightRepository nights, IMembershipQueries membership, TimeProvider clock) : IScheduleGameNight
{
    public async Task<Result<GameNightDto>> ScheduleAsync(ScheduleGameNight request, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can schedule game nights.");
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var capacity = request.Capacity ?? request.Tables * settings.AverageTableSize;
        var night = GameNight.Schedule(request.Date, request.StartTime, request.ClosingTime, request.Venue, request.Tables, capacity);
        nights.Add(night);
        nights.Outbox.Add(new GameNightOpened(night.Id, night.Date, night.StartTime, night.ClosingTime, night.Venue, night.Tables, night.Capacity)
        { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<GameNightDto>.Ok(night.ToDto());
    }
}

public sealed class RegisterUseCase(IGameNightRepository nights, IPeopleQueries people, IMembershipQueries membership, TimeProvider clock) : IRegister
{
    public async Task<Result<RegistrationDto>> RegisterAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        if (channel == Channel.OpenLink && night.OpenLinkClosed)
        {
            return Refuse.Forbidden("open-link-closed", "The organisers have closed this link. Please sign in to register.");
        }

        var (isOrganiser, refused) = await Permissions.CheckAsync(people, membership, person, actor, channel, ct);
        if (refused is not null)
        {
            return refused;
        }

        var result = night.Register(person, isOrganiser && actor != person ? Channel.Proxy : channel, clock.GetUtcNow(), isOrganiser);
        if (!result.IsSuccess)
        {
            return result.Refusal!;
        }

        nights.Outbox.Add(new RegistrationChanged(night.Id, person, true, actor, result.Value!.Channel) { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<RegistrationDto>.Ok(result.Value.ToDto());
    }

    public async Task<Result<bool>> WithdrawAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        if (channel == Channel.OpenLink && night.OpenLinkClosed)
        {
            return Refuse.Forbidden("open-link-closed", "The organisers have closed this link. Please sign in to make changes.");
        }

        var (isOrganiser, refused) = await Permissions.CheckAsync(people, membership, person, actor, channel, ct);
        if (refused is not null)
        {
            return refused;
        }

        var withdrawn = night.Withdraw(person, clock.GetUtcNow());
        if (withdrawn is not null)
        {
            return withdrawn;
        }

        nights.Outbox.Add(new RegistrationChanged(night.Id, person, false, actor, isOrganiser && actor != person ? Channel.Proxy : channel)
        { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }
}

public sealed class ManageOpenLink(IGameNightRepository nights, IMembershipQueries membership, IGameNightLinks links, TimeProvider clock) : IManageOpenLink
{
    public async Task<Result<string>> ReplaceAsync(GameNightId nightId, PersonId organiser, CancellationToken ct)
    {
        var night = await LoadForOrganiser(nightId, organiser, ct);
        if (!night.IsSuccess)
        {
            return night.Refusal!;
        }

        night.Value!.ReplaceOpenLink();
        nights.Outbox.Add(new OpenLinkChanged(nightId, false, organiser) { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<string>.Ok(links.Create(nightId, night.Value.OpenLinkVersion));
    }

    public async Task<Result<bool>> CloseAsync(GameNightId nightId, PersonId organiser, CancellationToken ct)
    {
        var night = await LoadForOrganiser(nightId, organiser, ct);
        if (!night.IsSuccess)
        {
            return night.Refusal!;
        }

        night.Value!.CloseOpenLink();
        nights.Outbox.Add(new OpenLinkChanged(nightId, true, organiser) { OccurredAt = clock.GetUtcNow() });
        await nights.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    private async Task<Result<GameNight>> LoadForOrganiser(GameNightId nightId, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change the open link.");
        }

        var night = await nights.GetAsync(nightId, ct);
        return night is null ? Refuse.NotFound("night-not-found", "That game night doesn't exist.") : Result<GameNight>.Ok(night);
    }
}

public sealed class GameNightQueries(IGameNightRepository nights, IGameNightLinks links, IMembershipQueries membership, TimeProvider clock) : IGameNightQueries
{
    public async Task<GameNightDto?> GetAsync(GameNightId id, CancellationToken ct) => (await nights.GetAsync(id, ct))?.ToDto();

    public async Task<GameNightDto?> GetCurrentAsync(CancellationToken ct)
    {
        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
        return (await nights.GetCurrentAsync(today, ct))?.ToDto();
    }

    public async Task<IReadOnlyList<GameNightDto>> GetUpcomingAsync(CancellationToken ct)
    {
        var today = await TodayAsync(ct);
        return (await nights.GetOpenAsync(ct)).Where(n => n.Date >= today).OrderBy(n => n.Date).ThenBy(n => n.StartTime).Select(n => n.ToDto()).ToList();
    }

    private async Task<DateOnly> TodayAsync(CancellationToken ct)
    {
        var settings = await membership.GetClubSettingsAsync(ct);
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
    }

    public async Task<IReadOnlyList<RegistrationDto>> GetRegistrationsAsync(GameNightId id, CancellationToken ct)
    {
        var night = await nights.GetAsync(id, ct);
        return night is null ? [] : night.Active.OrderBy(r => r.RegisteredAt).Select(r => r.ToDto()).ToList();
    }

    public async Task<Result<OpenLinkTarget>> ResolveOpenLinkAsync(string token, CancellationToken ct)
    {
        var read = links.Read(token);
        if (read is null)
        {
            return Refuse.NotFound("link-invalid", "This link isn't valid. Ask an organiser for the latest one.");
        }

        var night = await nights.GetAsync(read.Value.Night, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        if (read.Value.Version != night.OpenLinkVersion)
        {
            return Refuse.Gone("link-replaced", "This link has been replaced. Ask an organiser for the latest one.");
        }

        return Result<OpenLinkTarget>.Ok(new OpenLinkTarget(night.Id, night.OpenLinkClosed));
    }

    public async Task<string> GetOpenLinkTokenAsync(GameNightId id, CancellationToken ct)
    {
        var night = await nights.GetAsync(id, ct) ?? throw new InvalidOperationException($"Game night {id} not found.");
        return links.Create(id, night.OpenLinkVersion);
    }
}

/// <summary>When an organiser merges a name-only member, repoint their registrations, past ones included.</summary>
public sealed class RepointMergedRegistrations(IGameNightRepository nights) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        foreach (var night in await nights.GetWithPersonAsync(domainEvent.From, cancellationToken))
        {
            night.Repoint(domainEvent.From, domainEvent.To);
        }

        await nights.SaveAsync(cancellationToken);
    }
}
