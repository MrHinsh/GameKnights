using GameKnights.Seating.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Seating.Domain;

/// <summary>
/// One entry in Build tables' History (data-model.md TablesBuild, T280, M138): the draft as it stood after a method was
/// run, a kept draft was used, the board was cleared or an earlier build was restored. Every build is kept: how long
/// they are kept is not decided (NM-42), so nothing purges them.
/// </summary>
public sealed class TablesBuild
{
    /// <summary>The method a restore is recorded with.</summary>
    public const string RestoreMethod = "Restore";

    /// <summary>The method a cleared board is recorded with: by hand, from nothing.</summary>
    public const string ByHandMethod = "ByHand";

    private List<TableDto> _draft = [];

    private TablesBuild()
    {
    }

    public Guid Id { get; private set; }
    public GameNightId NightId { get; private set; }
    public DateTimeOffset At { get; private set; }
    public PersonId By { get; private set; }

    /// <summary>ByHand, Borda, Stv (a strategy's name) or Restore.</summary>
    public string Method { get; private set; } = ByHandMethod;

    public int SeatedCount { get; private set; }
    public int ProblemCount { get; private set; }

    /// <summary>The full draft: tables, games and seats (who is unseated follows from the night's sign-ups).</summary>
    public IReadOnlyList<TableDto> Draft => _draft;

    /// <summary>The build this one restored, when <see cref="Method"/> is Restore.</summary>
    public Guid? RestoredFrom { get; private set; }

    /// <summary>Record the plan's draft as it stands now.</summary>
    public static TablesBuild Record(SeatingPlan plan, string method, PersonId by, DateTimeOffset at, int problemCount, Guid? restoredFrom = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        if (restoredFrom is not null != (method == RestoreMethod))
        {
            throw new ArgumentException("Only a restore names the build it restored.", nameof(restoredFrom));
        }

        var draft = plan.DraftView;
        return new TablesBuild
        {
            Id = Guid.NewGuid(),
            NightId = plan.GameNightId,
            At = at,
            By = by,
            Method = method,
            SeatedCount = draft.Sum(t => t.Seats.Count),
            ProblemCount = Math.Max(0, problemCount),
            _draft = draft.ToList(),
            RestoredFrom = restoredFrom,
        };
    }
}
