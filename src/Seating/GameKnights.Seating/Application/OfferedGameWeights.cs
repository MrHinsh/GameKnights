using GameKnights.Library.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Application;

/// <summary>
/// The offered games' weights as Library has them, read once for each request (this service is scoped) however many strategies and
/// placement rules go by them. A game Library doesn't have is left out.
/// </summary>
public sealed class OfferedGameWeights(IGameQueries games)
{
    private readonly Dictionary<GameId, decimal> _weights = [];
    private readonly HashSet<GameId> _read = [];

    public async Task<IReadOnlyDictionary<GameId, decimal>> GetAsync(IEnumerable<GameId> ids, CancellationToken ct)
    {
        var unread = ids.Where(id => !_read.Contains(id)).Distinct().ToList();
        if (unread.Count > 0)
        {
            foreach (var (id, weight) in await games.GetWeightsAsync(unread, ct))
            {
                _weights[id] = weight;
            }

            _read.UnionWith(unread);
        }

        return _weights;
    }
}
