using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Selection.Domain.Nominations;

/// <summary>A game a host offers to bring to a game night.</summary>
public sealed class Nomination
{
    private Nomination() { }

    public Guid Id { get; private set; }
    public GameNightId GameNightId { get; private set; }
    public PersonId HostPersonId { get; private set; }
    public GameId GameId { get; private set; }
    public bool Preferred { get; private set; }
    public int MinPlayers { get; private set; }
    public int MaxPlayers { get; private set; }
    public PersonId CopyOwnerPersonId { get; private set; }
    public bool Withdrawn { get; private set; }

    /// <summary>How the game is learned (FR-012b); "Watch a video" until the host changes it.</summary>
    public TeachingChoice Teaching { get; private set; } = TeachingChoice.WatchVideo;

    /// <summary>The host's tutorial link for the game (FR-012a), when they gave one.</summary>
    public string? TutorialLink { get; private set; }

    /// <summary>The host's table-teach switch for their table (FR-046a, T221); null follows the club's policy.</summary>
    public bool? TableTeach { get; private set; }

    private List<NominationExpansion> _expansions = [];

    /// <summary>The expansions the host will bring, from BGG's list or as free text (FR-037).</summary>
    public IReadOnlyList<NominationExpansion> Expansions => _expansions;

    internal static Nomination Create(GameNightId night, PersonId host, GameId game, int min, int max, PersonId copyOwner) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, HostPersonId = host, GameId = game, MinPlayers = min, MaxPlayers = max, CopyOwnerPersonId = copyOwner };

    internal void SetPreferred(bool preferred) => Preferred = preferred;

    internal void SetPlayers(int min, int max)
    {
        MinPlayers = min;
        MaxPlayers = max;
    }

    internal void SetTeaching(TeachingChoice teaching) => Teaching = teaching;

    internal void SetTutorialLink(string? link) => TutorialLink = link;

    internal void SetTableTeach(bool? on) => TableTeach = on;

    internal void AddExpansion(NominationExpansion expansion) => _expansions.Add(expansion);

    internal void RemoveExpansion(NominationExpansion expansion) => _expansions.Remove(expansion);

    internal void Withdraw()
    {
        Withdrawn = true;
        Preferred = false;
    }

    internal void Repoint(PersonId from, PersonId to)
    {
        if (HostPersonId == from)
        {
            HostPersonId = to;
        }

        if (CopyOwnerPersonId == from)
        {
            CopyOwnerPersonId = to;
        }
    }

    /// <summary>Undo a merge (FR-006a): host and copy owner go back to who they were.</summary>
    public void GiveBack(PersonId host, PersonId copyOwner)
    {
        HostPersonId = host;
        CopyOwnerPersonId = copyOwner;
    }
}

/// <summary>An expansion on a nomination: from BGG (with its id and player maximum, when BGG gives one) or free text.</summary>
public sealed record NominationExpansion(int? BggId, string Name, int? MaxPlayers);

/// <summary>
/// A game night's nominations: applies the night's game offering option's decisions to them. The
/// rules themselves (limits, player ranges, expansions) belong to the option.
/// </summary>
public static class HostCall
{
    public static OfferState ToOffer(this Nomination n) =>
        new(n.Id, n.GameId, n.Preferred, n.MinPlayers, n.MaxPlayers, n.Expansions.Select(e => new ExpansionDto(e.BggId, e.Name, e.MaxPlayers)).ToList());

    /// <summary>Add a nomination if the game offering accepts it; a new preferred game replaces the host's old one.</summary>
    public static Result<Nomination> Nominate(
        IGameOfferingPolicy offering, SelectionClubSettings club, IReadOnlyList<Nomination> hostsActive,
        GameNightId night, PersonId host, GameId game, PlayerRange bgg, int? min, int? max, bool preferred)
    {
        var offer = offering.Offer(hostsActive.Select(ToOffer).ToList(), game, bgg, min, max, preferred, club);
        if (!offer.IsSuccess)
        {
            return offer.Refusal!;
        }

        var nomination = Nomination.Create(night, host, game, offer.Value!.MinPlayers, offer.Value.MaxPlayers, host);
        if (offer.Value.Preferred)
        {
            foreach (var n in hostsActive)
            {
                n.SetPreferred(false);
            }
        }

        nomination.SetPreferred(offer.Value.Preferred);
        return Result<Nomination>.Ok(nomination);
    }

    /// <summary>Withdraw a nomination; no other game becomes preferred unless the host marks one.</summary>
    public static void Withdraw(Nomination nomination) => nomination.Withdraw();

    public static void MarkPreferred(Nomination nomination, IReadOnlyList<Nomination> hostsActive)
    {
        foreach (var n in hostsActive)
        {
            n.SetPreferred(n.Id == nomination.Id);
        }
    }

    public static void Repoint(Nomination nomination, PersonId from, PersonId to) => nomination.Repoint(from, to);

    public static Result<bool> SetPlayers(IGameOfferingPolicy offering, Nomination nomination, PlayerRange bgg, int min, int max)
    {
        var players = offering.SetPlayers(nomination.ToOffer(), bgg, min, max);
        if (!players.IsSuccess)
        {
            return players.Refusal!;
        }

        nomination.SetPlayers(players.Value!.Min, players.Value.Max);
        return Result<bool>.Ok(true);
    }

    /// <summary>How the game is learned (FR-012b). Any of the three is accepted: it is a suggestion, never a block.</summary>
    public static Result<bool> SetTeaching(Nomination nomination, TeachingChoice teaching)
    {
        if (!Enum.IsDefined(teaching))
        {
            return Refuse.Invalid("teaching-unknown", "Choose Watch a video, Willing to teach or Must watch a video.");
        }

        nomination.SetTeaching(teaching);
        return Result<bool>.Ok(true);
    }

    /// <summary>The tutorial link (FR-012a): an http or https address, or empty to clear it.</summary>
    /// <summary>The host turns table teach on or off for their own table, or back to the club's policy (null).</summary>
    public static Result<bool> SetTableTeach(Nomination nomination, bool? on)
    {
        nomination.SetTableTeach(on);
        return Result<bool>.Ok(true);
    }

    public static Result<bool> SetTutorialLink(Nomination nomination, string? link)
    {
        var text = link?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            nomination.SetTutorialLink(null);
            return Result<bool>.Ok(true);
        }

        if (text.Length > 500 || !Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return Refuse.Invalid("tutorial-link-invalid", "Paste a web address that starts with https://, such as a video's link.");
        }

        nomination.SetTutorialLink(uri.ToString());
        return Result<bool>.Ok(true);
    }

    public static Result<bool> AddExpansion(IGameOfferingPolicy offering, Nomination nomination, NominationExpansion expansion)
    {
        var added = offering.AddExpansion(nomination.ToOffer(), new ExpansionDto(expansion.BggId, expansion.Name, expansion.MaxPlayers));
        if (!added.IsSuccess)
        {
            return added.Refusal!;
        }

        nomination.AddExpansion(new NominationExpansion(added.Value!.BggId, added.Value.Name, added.Value.MaxPlayers));
        return Result<bool>.Ok(true);
    }

    public static Result<bool> RemoveExpansion(IGameOfferingPolicy offering, Nomination nomination, PlayerRange bgg, string name)
    {
        var removed = offering.RemoveExpansion(nomination.ToOffer(), bgg, name);
        if (!removed.IsSuccess)
        {
            return removed.Refusal!;
        }

        var (expansion, players) = removed.Value;
        nomination.RemoveExpansion(nomination.Expansions.First(e => e.BggId == expansion.BggId && e.Name == expansion.Name));
        nomination.SetPlayers(players.Min, players.Max);
        return Result<bool>.Ok(true);
    }
}