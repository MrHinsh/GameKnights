using GameKnights.Library.Contracts;

namespace GameKnights.Games.Reference.Recorded;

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
        new(266192, "Wingspan", null, 1, 5, 3, 70, 2.48m, 8.1m, [new(290448, "Wingspan: European Expansion"), new(461932, "Wingspan: Americas Expansion")]),
        new(224517, "Brass: Birmingham", null, 2, 4, 4, 120, 3.87m, 8.6m),
        new(173346, "7 Wonders Duel", null, 2, 2, 2, 30, 2.22m, 8.1m),
        new(342942, "Ark Nova", null, 1, 4, 2, 150, 3.77m, 8.5m),
        new(295947, "Cascadia", null, 1, 4, 3, 45, 1.85m, 7.9m, [new(385318, "Cascadia: Landmarks"), new(343277, "Cascadia: Kickstarter Promo Cards")]),
        new(284083, "The Crew: The Quest for Planet Nine", null, 2, 5, 4, 20, 1.98m, 7.8m),

        // Further games for the private sheet seed (recorded from BGG, December 2026).
        new(258779, "Planet Unknown", null, 1, 6, 4, 80, 2.26m, 7.8m),
        new(465849, "Codenames: Critical Role Adventures", null, 2, 4, 4, 25, 2.62m, 8.1m),
        new(469383, "Greenwood", null, 1, 4, 3, 160, 3.29m, 8.0m),
        new(349750, "Molly House", null, 1, 5, 4, 120, 3.76m, 7.3m),
        new(451994, "Salamandra", null, 1, 4, 2, 60, 3.14m, 7.6m),
        new(384213, "Fromage", null, 1, 4, 4, 45, 2.37m, 7.7m),
        new(209010, "Mechs vs. Minions", null, 2, 4, 4, 120, 2.46m, 7.9m),
        new(199478, "Flamme Rouge", null, 2, 4, 4, 45, 1.71m, 7.5m),
        new(70919, "Takenoko", null, 2, 4, 3, 45, 1.97m, 7.2m),
        new(371330, "Luthier", null, 1, 4, 3, 150, 3.84m, 8.1m),
        new(246684, "Smartphone Inc.", null, 1, 5, 5, 90, 2.82m, 7.5m),
        new(362020, "Cosmoctopus", null, 1, 4, 2, 90, 2.24m, 7.2m),
        new(192153, "Pandemic: Reign of Cthulhu", null, 2, 4, 4, 40, 2.18m, 7.4m),
        new(410991, "Looot", null, 2, 4, 3, 35, 2.07m, 7.1m),
        new(143693, "Glass Road", null, 1, 4, 2, 80, 2.95m, 7.4m, [new(189653, "Die Glasstraße: Die Adventskalendererweiterung"), new(356147, "Glass Road: Upgrade Promo Pack")]),
        new(391137, "Galactic Cruise", null, 1, 4, 3, 150, 3.99m, 8.3m),
        new(382518, "Sankoré: The Pride of Mansa Musa", null, 1, 4, 3, 180, 4.26m, 7.9m),
        new(123096, "Space Cadets", null, 3, 6, 5, 120, 2.75m, 6.5m),
        new(368432, "The Fox Experiment", null, 1, 4, 3, 60, 2.59m, 7.3m),
        new(110327, "Lords of Waterdeep", null, 2, 5, 3, 120, 2.45m, 7.7m, [new(134342, "Lords of Waterdeep: Scoundrels of Skullport"), new(146704, "Lords of Waterdeep: Rapid Expansion Promo Card")]),
        new(30645, "Tammany Hall", null, 3, 5, 5, 90, 2.78m, 7.3m),
        new(353942, "Santa's Workshop (Second Edition)", null, 2, 5, 4, 60, 2.09m, 7.7m),
        new(391856, "WunderWaffen", null, 2, 4, 4, 180, 2.00m, 7.1m),
        new(276086, "Hamlet: The Village Building Game", null, 1, 4, 3, 100, 2.95m, 6.8m),
        new(348554, "Autobahn", null, 1, 4, 3, 150, 3.82m, 7.0m),
        new(292894, "The Cost", null, 2, 4, 4, 75, 3.55m, 7.0m),
        new(402663, "Salton Sea", null, 1, 4, 2, 120, 3.86m, 7.4m),
        new(417197, "Rebirth", null, 2, 4, 3, 60, 1.97m, 7.8m),
    ];

    /// <summary>Expansions the catalogue links to, as BGG returns them (recorded December 2026; 0 = BGG gives no player count).</summary>
    public static IReadOnlyList<GameReferenceData> Expansions { get; } =
    [
        new(290448, "Wingspan: European Expansion", null, 1, 5, null, 0, 0m, 0m),
        new(461932, "Wingspan: Americas Expansion", null, 1, 5, null, 0, 0m, 0m),
        new(385318, "Cascadia: Landmarks", null, 1, 6, null, 0, 0m, 0m),
        new(343277, "Cascadia: Kickstarter Promo Cards", null, 0, 0, null, 0, 0m, 0m),
        new(189653, "Die Glasstraße: Die Adventskalendererweiterung", null, 0, 0, null, 0, 0m, 0m),
        new(356147, "Glass Road: Upgrade Promo Pack", null, 1, 4, null, 0, 0m, 0m),
        new(134342, "Lords of Waterdeep: Scoundrels of Skullport", null, 2, 6, null, 0, 0m, 0m),
        new(146704, "Lords of Waterdeep: Rapid Expansion Promo Card", null, 0, 0, null, 0, 0m, 0m),
    ];

    private readonly IReadOnlyList<GameReferenceData> games;

    public RecordedBggStub()
        : this([])
    {
    }

    /// <summary>The fixed catalogue plus further recorded games, such as those a seed file carries.</summary>
    public RecordedBggStub(IEnumerable<GameReferenceData> recorded) =>
        games = [.. Catalogue, .. recorded.Where(r => Catalogue.All(g => g.BggId != r.BggId))];

    /// <summary>As BGG answers: its expansions and promos come back as well, marked as add-ons.</summary>
    public Task<IReadOnlyList<ReferenceSearchHit>> SearchAsync(string query, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ReferenceSearchHit>>(games.Concat(Expansions)
            .Where(g => g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(g => new ReferenceSearchHit(g.BggId, g.Name, null, AddOn: Expansions.Contains(g)))
            .ToList());

    /// <summary>BGG's mechanisms and a short description for some catalogue games (recorded December 2026, FR-013).</summary>
    public static IReadOnlyDictionary<int, (string[] Mechanisms, string Description)> Details { get; } = new Dictionary<int, (string[], string)>
    {
        [13] = (["Dice Rolling", "Hexagon Grid", "Trading", "Network and Route Building"], "Settle an island by trading and building roads, settlements and cities."),
        [822] = (["Tile Placement", "Area Majority / Influence"], "Draw and place tiles to build a landscape of cities, roads and fields."),
        [9209] = (["Set Collection", "Network and Route Building", "Hand Management"], "Collect train cards to claim railway routes across the map."),
        [30549] = (["Cooperative Game", "Action Points", "Hand Management"], "Work together to treat and cure four diseases before they spread."),
        [148228] = (["Set Collection", "Engine Building"], "Collect gems to buy cards that make more gems, and attract nobles."),
        [230802] = (["Pattern Building", "Tile Placement", "Open Drafting"], "Draft coloured tiles to decorate the walls of the royal palace."),
        [266192] = (["Engine Building", "Hand Management", "Dice Rolling", "Set Collection"], "Attract birds to your wildlife preserves and build an engine of habitats."),
        [295947] = (["Tile Placement", "Pattern Building", "Open Drafting"], "Draft habitat tiles and wildlife tokens to build an ecosystem."),
    };

    /// <summary>BGG's box images for the same games (recorded December 2026).</summary>
    public static IReadOnlyDictionary<int, string> Images { get; } = new Dictionary<int, string>
    {
        [13] = "https://cf.geekdo-images.com/0XODRpReiZBFUffEcqT5-Q__original/img/oRc0AomWA9ZtFqQDZiZbIyKE1j0=/0x0/filters:format(png)/pic9156909.png",
        [822] = "https://cf.geekdo-images.com/peUgu3A20LRmAXAMyDQfpQ__original/img/bP18m_PYjyFOv1IBGgMOteQUneA=/0x0/filters:format(jpeg)/pic8621446.jpg",
        [9209] = "https://cf.geekdo-images.com/kdWYkW-7AqG63HhqPL6ekA__original/img/rWF8r4JXXCQQ7QhiWHhmT-rQ3Pc=/0x0/filters:format(jpeg)/pic8937637.jpg",
        [30549] = "https://cf.geekdo-images.com/S3ybV1LAp-8SnHIXLLjVqA__original/img/IsrvRLpUV1TEyZsO5rC-btXaPz0=/0x0/filters:format(jpeg)/pic1534148.jpg",
        [148228] = "https://cf.geekdo-images.com/vNFe4JkhKAERzi4T0Ntwpw__original/img/rqcUdtu_N4v-SpI96XVmpYHnJww=/0x0/filters:format(png)/pic8234167.png",
        [230802] = "https://cf.geekdo-images.com/aPSHJO0d0XOpQR5X-wJonw__original/img/AkbtYVc6xXJF3c9EUrakklcclKw=/0x0/filters:format(png)/pic6973671.png",
        [266192] = "https://cf.geekdo-images.com/yLZJCVLlIx4c7eJEWUNJ7w__original/img/cI782Zis9cT66j2MjSHKJGnFPNw=/0x0/filters:format(jpeg)/pic4458123.jpg",
        [295947] = "https://cf.geekdo-images.com/MjeJZfulbsM1DSV3DrGJYA__original/img/B374C04Eip7fmQBGJzgiOTp-jyQ=/0x0/filters:format(jpeg)/pic5100691.jpg",
    };

    /// <summary>
    /// BGG's subdomains (game types, T248) for catalogue games, as BGG's family ranks name them; a game left out has
    /// none and shows as Unclassified (Hamlet, as on board 32).
    /// </summary>
    public static IReadOnlyDictionary<int, string[]> Types { get; } = new Dictionary<int, string[]>
    {
        [13] = [GameTypes.Strategy, GameTypes.Family],
        [822] = [GameTypes.Family],
        [9209] = [GameTypes.Family],
        [30549] = [GameTypes.Strategy],
        [68448] = [GameTypes.Strategy, GameTypes.Family],
        [148228] = [GameTypes.Strategy],
        [167791] = [GameTypes.Strategy],
        [174430] = [GameTypes.Strategy, GameTypes.Thematic],
        [178900] = [GameTypes.Party],
        [230802] = [GameTypes.Family, GameTypes.Abstract],
        [266192] = [GameTypes.Strategy],
        [224517] = [GameTypes.Strategy],
        [173346] = [GameTypes.Strategy],
        [342942] = [GameTypes.Strategy],
        [295947] = [GameTypes.Family],
        [284083] = [GameTypes.Family],
        [209010] = [GameTypes.Thematic],
        [391137] = [GameTypes.Strategy],
    };

    public async Task<IReadOnlyList<GameReferenceData>> GetManyAsync(IReadOnlyCollection<int> bggIds, CancellationToken ct)
    {
        var found = new List<GameReferenceData>();
        foreach (var id in bggIds)
        {
            if (await GetAsync(id, ct) is { } g)
            {
                found.Add(g);
            }
        }

        return found;
    }

    public Task<GameReferenceData?> GetAsync(int bggId, CancellationToken ct)
    {
        var found = games.FirstOrDefault(g => g.BggId == bggId) ?? (Expansions.FirstOrDefault(g => g.BggId == bggId) is { } expansion ? expansion with { AddOn = true } : null);
        if (found is not null && found.ImageUrl is null && Images.TryGetValue(bggId, out var image))
        {
            found = found with { ImageUrl = image };
        }

        if (found is not null && found.GameTypes is null && Types.TryGetValue(bggId, out var types))
        {
            found = found with { GameTypes = types };
        }

        return Task.FromResult(found is not null && found.Mechanisms is null && Details.TryGetValue(bggId, out var d)
            ? found with { Mechanisms = d.Mechanisms, Description = d.Description }
            : found);
    }
}
