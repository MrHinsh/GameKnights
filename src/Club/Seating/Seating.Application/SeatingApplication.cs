using BoardGameClub.GameNights.Contracts;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.Seating.Contracts;
using BoardGameClub.Seating.Domain;
using BoardGameClub.Selection.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;

namespace BoardGameClub.Seating.Application;

public interface ISeatingRepository
{
    Task<SeatingPlan?> GetAsync(GameNightId night, CancellationToken ct);
    /// <summary>Every game night's plan (one per night; a club has a few hundred at most).</summary>
    Task<IReadOnlyList<SeatingPlan>> GetAllAsync(CancellationToken ct);
    void Add(SeatingPlan plan);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class SeatingMap
{
    public static TableDto ToDto(this Table t) => new(t.TableNo, t.GameId, t.Host, t.MinPlayers, t.MaxPlayers, t.Seats.ToList());

    public static TableGame ToTableGame(this RunningGameDto g) => new(g.GameId, g.Host, g.MinPlayers, g.MaxPlayers);
}

/// <summary>
/// Seat people by hand and publish. Reads the games that run from Selection and the participants
/// from GameNights; writes only the Seating plan.
/// </summary>
public sealed class ArrangeSeating(
    ISeatingRepository repo, IMembershipQueries membership, IGameNightQueries nights, ISelectionQueries selection, TimeProvider clock)
    : IArrangeSeating
{
    public async Task<Result<SeatingDto>> GetDraftAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var loaded = await LoadAsync(night, organiser, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        await repo.SaveAsync(ct);
        return await ViewAsync(loaded.Value!, ct);
    }

    public Task<Result<SeatingDto>> SeatAsync(GameNightId night, PersonId person, int tableNo, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, async plan =>
        {
            if (!(await nights.GetRegistrationsAsync(night, ct)).Any(r => r.PersonId == person) && !plan.Draft.Any(t => t.Host == person))
            {
                return Refuse.Conflict("not-registered", "Only people registered for the game night can be seated.");
            }

            var refused = plan.Seat(person, tableNo);
            if (refused is null)
            {
                repo.Outbox.Add(new SeatChanged(night, person, tableNo, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return refused;
        }, ct);

    public Task<Result<SeatingDto>> UnseatAsync(GameNightId night, PersonId person, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, plan =>
        {
            var wasSeated = plan.TableOf(person) is not null;
            var refused = plan.Unseat(person);
            if (refused is null && wasSeated)
            {
                repo.Outbox.Add(new SeatChanged(night, person, null, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return Task.FromResult(refused);
        }, ct);

    public Task<Result<SeatingDto>> OverrideTableAsync(GameNightId night, int tableNo, PersonId host, int minPlayers, int maxPlayers, PersonId organiser, CancellationToken ct) =>
        ChangeAsync(night, organiser, plan =>
        {
            var refused = plan.OverrideTable(tableNo, host, minPlayers, maxPlayers);
            if (refused is null)
            {
                repo.Outbox.Add(new TableOverridden(night, tableNo, host, minPlayers, maxPlayers, organiser) { OccurredAt = clock.GetUtcNow() });
            }

            return Task.FromResult(refused);
        }, ct);

    public async Task<Result<PublishResultDto>> PublishAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        var loaded = await LoadAsync(night, organiser, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        var plan = loaded.Value!;
        if (plan.Draft.Count == 0)
        {
            return Refuse.Conflict("no-tables", "Decide the games that run before publishing tables.");
        }

        var participants = await ParticipantsAsync(night, ct);
        var now = clock.GetUtcNow();
        var published = plan.Publish(participants, now);
        repo.Outbox.Add(new TablesPublished(night, published.First, published.Changed, organiser) { OccurredAt = now });
        await repo.SaveAsync(ct);
        return Result<PublishResultDto>.Ok(new PublishResultDto(
            published.First, published.Changed, published.Warnings.Unseated, published.Warnings.TablesBelowMinimum));
    }

    private async Task<Result<SeatingDto>> ChangeAsync(GameNightId night, PersonId organiser, Func<SeatingPlan, Task<Refusal?>> change, CancellationToken ct)
    {
        var loaded = await LoadAsync(night, organiser, ct);
        if (!loaded.IsSuccess)
        {
            return loaded.Refusal!;
        }

        var refused = await change(loaded.Value!);
        if (refused is not null)
        {
            return refused;
        }

        await repo.SaveAsync(ct);
        return await ViewAsync(loaded.Value!, ct);
    }

    /// <summary>The night's plan, with one draft table per game that runs (organisers only).</summary>
    private async Task<Result<SeatingPlan>> LoadAsync(GameNightId night, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can seat people.");
        }

        if (await nights.GetAsync(night, ct) is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var plan = await repo.GetAsync(night, ct);
        if (plan is null)
        {
            plan = SeatingPlan.Start(night);
            repo.Add(plan);
        }

        var games = (await selection.GetGamesThatRunAsync(night, ct)).Select(g => g.ToTableGame()).ToList();
        if (!plan.IsSameGames(games))
        {
            plan.SetGames(games);
        }

        return Result<SeatingPlan>.Ok(plan);
    }

    private async Task<IReadOnlyList<PersonId>> ParticipantsAsync(GameNightId night, CancellationToken ct) =>
        (await nights.GetRegistrationsAsync(night, ct)).OrderBy(r => r.RegisteredAt).Select(r => r.PersonId).ToList();

    private async Task<Result<SeatingDto>> ViewAsync(SeatingPlan plan, CancellationToken ct)
    {
        var warnings = plan.Check(await ParticipantsAsync(plan.GameNightId, ct));
        return Result<SeatingDto>.Ok(new SeatingDto(
            plan.GameNightId,
            plan.Draft.Select(t => t.ToDto()).ToList(),
            plan.Published?.Select(t => t.ToDto()).ToList(),
            plan.PublishedAt,
            plan.HasUnpublishedChanges,
            warnings.Unseated,
            warnings.TablesBelowMinimum));
    }
}

public sealed class SeatingQueries(ISeatingRepository repo) : ISeatingQueries
{
    public async Task<IReadOnlyList<TableDto>?> GetPublishedAsync(GameNightId night, CancellationToken ct) =>
        (await repo.GetAsync(night, ct))?.Published?.Select(t => t.ToDto()).ToList();
}

/// <summary>When the games that run change, lay the draft tables out again, keeping seats where it can.</summary>
/// <summary>A merged name-only member's seats and hosting move to their account, on every game night.</summary>
public sealed class RepointMergedSeats(ISeatingRepository repo) : IDomainEventHandler<People.Contracts.PeopleMerged>
{
    public async Task HandleAsync(People.Contracts.PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        foreach (var plan in await repo.GetAllAsync(cancellationToken))
        {
            plan.Repoint(domainEvent.From, domainEvent.To);
        }

        await repo.SaveAsync(cancellationToken);
    }
}

public sealed class LayOutTablesForChosenGames(ISeatingRepository repo) : IDomainEventHandler<GamesChosen>
{
    public async Task HandleAsync(GamesChosen e, CancellationToken cancellationToken)
    {
        var plan = await repo.GetAsync(e.GameNightId, cancellationToken);
        if (plan is null)
        {
            plan = SeatingPlan.Start(e.GameNightId);
            repo.Add(plan);
        }

        var games = e.Games.Select(g => g.ToTableGame()).ToList();
        if (!plan.IsSameGames(games))
        {
            plan.SetGames(games);
        }

        await repo.SaveAsync(cancellationToken);
    }
}
