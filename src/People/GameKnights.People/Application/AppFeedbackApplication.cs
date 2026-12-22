using System.Text.Json;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.People.Application;

/// <summary>Driven port: where feedback is kept (#113, data-model.md AppFeedback).</summary>
public interface IAppFeedbackRepository
{
    void Add(AppFeedback feedback);
    /// <summary>Newest first, optionally given at or after <paramref name="from"/> and before <paramref name="to"/>.</summary>
    Task<IReadOnlyList<AppFeedback>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
    Task<IReadOnlyList<AppFeedback>> ForPersonAsync(PersonId person, CancellationToken ct);
    Task<int> DeleteGivenBeforeAsync(DateTimeOffset cutoff, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Keep a person's feedback; the server adds who and when. True when a row was kept.</summary>
public sealed class GiveAppFeedback(IAppFeedbackRepository feedback, TimeProvider clock) : IGiveAppFeedback
{
    public async Task<Result<bool>> GiveAsync(PersonId person, AppFeedbackRequest request, CancellationToken ct)
    {
        var given = AppFeedback.Give(person, request, clock.GetUtcNow());
        if (!given.IsSuccess)
        {
            return given.Refusal!;
        }

        if (given.Value is not { } row)
        {
            return Result<bool>.Ok(false);
        }

        feedback.Add(row);
        await feedback.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }
}

/// <summary>The feedback given, newest first, with who gave it (system administrators read it; the caller checks).</summary>
public sealed class AppFeedbackQueries(IAppFeedbackRepository feedback, IPeopleRepository people) : IAppFeedbackQueries
{
    public async Task<IReadOnlyList<AppFeedbackDto>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var rows = await feedback.ListAsync(from, to, ct);
        var who = (await people.GetManyAsync(rows.Select(r => r.PersonId).Distinct().ToList(), ct)).ToDictionary(p => p.Id);
        return [.. rows.Select(r => new AppFeedbackDto(r.Question, r.Moment, r.Answer, r.MayContact,
            who.TryGetValue(r.PersonId, out var p) ? p.ToSummary() : new PersonSummary(r.PersonId, "(removed)", PersonKindDto.NameOnly), r.GivenAt))];
    }
}

/// <summary>Deletes feedback 365 days after it was given (data-model.md AppFeedback.GivenAt). Safe to run twice.</summary>
public sealed class PurgeAppFeedback(IAppFeedbackRepository feedback, TimeProvider clock) : IPurgeAppFeedback
{
    public Task<int> PurgeAsync(CancellationToken ct) => feedback.DeleteGivenBeforeAsync(AppFeedback.KeptSince(clock.GetUtcNow()), ct);
}

/// <summary>
/// A merge repoints the name-only member's feedback to the account (data-model.md AppFeedback.PersonId). A merge record
/// keeps which rows moved, so <see cref="UndoMergedAppFeedback"/> can give them back (FR-006a).
/// </summary>
public sealed class RepointMergedAppFeedback(IAppFeedbackRepository feedback, IMergeRecords<AppFeedback> records, TimeProvider clock) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var rows = await feedback.ForPersonAsync(domainEvent.From, cancellationToken);
        foreach (var row in rows)
        {
            row.Repoint(domainEvent.To);
        }

        records.Add(domainEvent.From, domainEvent.To, JsonSerializer.Serialize(new MovedAppFeedback([.. rows.Select(r => r.Id)]), MergeJson.Options), clock.GetUtcNow());
        await feedback.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: the feedback the merge moved goes back to the name-only member.</summary>
public sealed class UndoMergedAppFeedback(IAppFeedbackRepository feedback, IMergeRecords<AppFeedback> records, TimeProvider clock) : IDomainEventHandler<NameClaimUndone>
{
    public async Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return;
        }

        var moved = (JsonSerializer.Deserialize<MovedAppFeedback>(record.Payload, MergeJson.Options)?.Ids ?? []).ToHashSet();
        foreach (var row in await feedback.ForPersonAsync(domainEvent.Account, cancellationToken))
        {
            if (moved.Contains(row.Id))
            {
                row.Repoint(domainEvent.NameOnly);
            }
        }

        record.UndoneAt = clock.GetUtcNow();
        await feedback.SaveAsync(cancellationToken);
    }
}

/// <summary>The feedback rows a merge moved, as its merge record keeps them.</summary>
public sealed record MovedAppFeedback(IReadOnlyList<Guid> Ids);
