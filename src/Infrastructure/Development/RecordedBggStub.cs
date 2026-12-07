using BoardGameClub.Games.Application;
using BoardGameClub.Games.Domain;

namespace BoardGameClub.Infrastructure.Development;

/// <summary>
/// A recorded stand-in for the BGG XML API, used locally and in tests so no developer needs a BGG
/// token. Details are a small fixed catalogue of well-known games.
/// </summary>
public sealed class RecordedBggStub : IGameReference
{
    public static IReadOnlyList<GameReferenceData> Catalogue { get; } =
    [
        new(13, "CATAN", null, 3, 4, 4, 120, 2.29m, 7.1m),
        new(822, "Carcassonne", null, 2, 5, 2, 45, 1.89m, 7.4m),
        new(9209, "Ticket to Ride", null, 2, 5, 4, 60, 1.82m, 7.4m),
        new(30549, "Pandemic", null, 2, 4, 4, 45, 2.40m, 7.6m),
        new(68448, "7 Wonders", null, 2, 7, 4, 30, 2.32m, 7.7m),
        new(148228, "Splendor", null, 2, 4, 3, 30, 1.79m, 7.4m),
        new(167791, "Terraforming Mars", null, 1, 5, 3, 120, 3.26m, 8.4m),
        new(174430, "Gloomhaven", null, 1, 4, 3, 120, 3.91m, 8.6m),
        new(178900, "Codenames", null, 2, 8, 6, 15, 1.27m, 7.6m),
        new(230802, "Azul", null, 2, 4, 2, 45, 1.76m, 7.8m),
        new(266192, "Wingspan", null, 1, 5, 3, 70, 2.48m, 8.1m),
        new(224517, "Brass: Birmingham", null, 2, 4, 4, 120, 3.87m, 8.6m),
        new(173346, "7 Wonders Duel", null, 2, 2, 2, 30, 2.22m, 8.1m),
        new(342942, "Ark Nova", null, 1, 4, 2, 150, 3.77m, 8.5m),
        new(295947, "Cascadia", null, 1, 4, 3, 45, 1.85m, 7.9m),
        new(284083, "The Crew: The Quest for Planet Nine", null, 2, 5, 4, 20, 1.98m, 7.8m),
    ];

    public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReferenceSearchHit>>(Catalogue
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(g => new ReferenceSearchHit(g.BggId, g.Name, null))
            .ToList());

    public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct) =>
        Task.FromResult(Catalogue.FirstOrDefault(g => g.BggId == bggId));
}
