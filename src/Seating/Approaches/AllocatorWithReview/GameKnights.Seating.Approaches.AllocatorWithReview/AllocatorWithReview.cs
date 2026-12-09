using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Options;

namespace GameKnights.Seating.Approaches.AllocatorWithReview;

/// <summary>Allocator with review's settings: the allocator that drafts the tables (ClubSettings.Allocator).</summary>
public sealed record AllocatorWithReviewSettings(string Allocator = "Manual")
{
    public static AllocatorWithReviewSettings From(SeatingClubSettings club) => new(club.Allocator);
}

/// <summary>
/// An allocator drafts the tables, the organiser reviews them, warned about anyone unseated and any
/// table short of its minimum, and publishes. Edits after publishing stay in the draft until the
/// organiser publishes again; publishing warns and never blocks (FR-024, FR-025).
/// </summary>
public sealed class AllocatorWithReview : ISeatingApproach
{
    public string Name => "AllocatorWithReview";

    public OptionDescription Description { get; } = new(
        "Allocator with review",
        "The tables are drafted, the organiser reviews and adjusts them, and members see them only once the organiser publishes.",
        []);

    public Type SettingsType => typeof(AllocatorWithReviewSettings);

    public string AllocatorFor(SeatingClubSettings club) => AllocatorWithReviewSettings.From(club).Allocator;

    public SeatingReview Review(IReadOnlyList<TableDto> draft, IReadOnlyList<PersonId> participants)
    {
        var seated = draft.SelectMany(t => t.Seats).ToHashSet();
        return new SeatingReview(
            participants.Where(p => !seated.Contains(p)).Distinct().ToList(),
            draft.Where(t => t.Seats.Count < t.MinPlayers).Select(t => t.TableNo).ToList());
    }

    /// <summary>Who to tell: everyone seated the first time, else only those whose table or game changed.</summary>
    public SeatingPublication Publish(IReadOnlyList<TableDto> draft, IReadOnlyList<TableDto>? published, IReadOnlyList<PersonId> participants)
    {
        var before = published is null ? [] : Seats(published);
        var after = Seats(draft);
        var changed = after.Keys.Concat(before.Keys).Distinct()
            .Where(p => !before.TryGetValue(p, out var b) || !after.TryGetValue(p, out var a) || a != b)
            .ToList();
        return new SeatingPublication(published is null, changed, Review(draft, participants));
    }

    private static Dictionary<PersonId, (int TableNo, GameId GameId)> Seats(IEnumerable<TableDto> tables) =>
        tables.SelectMany(t => t.Seats.Select(p => (p, t))).ToDictionary(x => x.p, x => (x.t.TableNo, x.t.GameId));
}
