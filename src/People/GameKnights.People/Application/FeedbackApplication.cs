using System.Text.Json;
using GameKnights.People.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.People.Application;

/// <summary>Driven port: where feedback is kept (#113, data-model.md Feedback).</summary>
public interface IFeedbackRepository
{
    void Add(Feedback feedback);
    /// <summary>Newest first, optionally given at or after <paramref name="from"/> and before <paramref name="to"/>.</summary>
    Task<IReadOnlyList<Feedback>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct);
    Task<IReadOnlyList<Feedback>> ForPersonAsync(PersonId person, CancellationToken ct);
    Task<int> DeleteGivenBeforeAsync(DateTimeOffset cutoff, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

/// <summary>Keep a person's feedback; the server adds who and when. True when a row was kept.</summary>
public sealed class SendFeedback(IFeedbackRepository feedback, TimeProvider clock) : ISendFeedback
{
    public async Task<Result<bool>> SendAsync(PersonId person, FeedbackRequest request, CancellationToken ct)
    {
        var given = Feedback.Give(person, request, clock.GetUtcNow());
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
public sealed class FeedbackQueries(IFeedbackRepository feedback, IPeopleRepository people) : IFeedbackQueries
{
    public async Task<IReadOnlyList<FeedbackDto>> ListAsync(DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var rows = await feedback.ListAsync(from, to, ct);
        var who = (await people.GetManyAsync(rows.Select(r => r.PersonId).Distinct().ToList(), ct)).ToDictionary(p => p.Id);
        return [.. rows.Select(r => new FeedbackDto(r.Question, r.AskedWhere, r.Answer, r.ContactOk,
            who.TryGetValue(r.PersonId, out var p) ? p.ToSummary() : new PersonSummary(r.PersonId, "(removed)", PersonKindDto.NameOnly), r.GivenAt))];
    }
}

/// <summary>Deletes feedback 365 days after it was given (data-model.md Feedback.GivenAt). Safe to run twice.</summary>
public sealed class PurgeFeedback(IFeedbackRepository feedback, TimeProvider clock) : IPurgeFeedback
{
    public Task<int> PurgeAsync(CancellationToken ct) => feedback.DeleteGivenBeforeAsync(Feedback.KeptSince(clock.GetUtcNow()), ct);
}

/// <summary>
/// A merge repoints the name-only member's feedback to the account (data-model.md Feedback.PersonId). A merge record
/// keeps which rows moved, so <see cref="UndoMergedFeedback"/> can give them back (FR-006a).
/// </summary>
public sealed class RepointMergedFeedback(IFeedbackRepository feedback, IMergeRecords<Feedback> records, TimeProvider clock) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged domainEvent, CancellationToken cancellationToken)
    {
        var rows = await feedback.ForPersonAsync(domainEvent.From, cancellationToken);
        foreach (var row in rows)
        {
            row.Repoint(domainEvent.To);
        }

        records.Add(domainEvent.From, domainEvent.To, JsonSerializer.Serialize(new MovedFeedback([.. rows.Select(r => r.Id)]), MergeJson.Options), clock.GetUtcNow());
        await feedback.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: the feedback the merge moved goes back to the name-only member.</summary>
public sealed class UndoMergedFeedback(IFeedbackRepository feedback, IMergeRecords<Feedback> records, TimeProvider clock) : IDomainEventHandler<NameClaimUndone>
{
    public async Task HandleAsync(NameClaimUndone domainEvent, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(domainEvent.NameOnly, domainEvent.Account, cancellationToken) is not { } record)
        {
            return;
        }

        var moved = (JsonSerializer.Deserialize<MovedFeedback>(record.Payload, MergeJson.Options)?.Ids ?? []).ToHashSet();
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
public sealed record MovedFeedback(IReadOnlyList<Guid> Ids);
