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

    /// <summary>
    /// Which of the host's games this is (#113, FR-019): 1 to the most a host may bring, unique among their nominations
    /// on the night that are not withdrawn. It never changes when another game is withdrawn or marked preferred.
    /// </summary>
    public int Number { get; private set; }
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

    internal static Nomination Create(GameNightId night, PersonId host, GameId game, int number, int min, int max, PersonId copyOwner) =>
        new() { Id = Guid.NewGuid(), GameNightId = night, HostPersonId = host, GameId = game, Number = number, MinPlayers = min, MaxPlayers = max, CopyOwnerPersonId = copyOwner };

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

    internal void Renumber(int number) => Number = number;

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

    /// <summary>
    /// Undo a merge (FR-006a): host, copy owner and number go back to what they were; a merge from before nominations had
    /// numbers kept none, so the number stays.
    /// </summary>
    internal void GiveBack(PersonId host, PersonId copyOwner, int? number = null)
    {
        HostPersonId = host;
        CopyOwnerPersonId = copyOwner;
        Number = number ?? Number;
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

    /// <summary>Why a number can't be given to a nomination (FR-019), or null: it is 1 to the club's most games a host may bring.</summary>
    public static Refusal? NumberRefusal(SelectionClubSettings club, int? number) =>
        number is { } n && (n < 1 || n > club.MaxNominationsPerHost)
            ? Refuse.Invalid("nomination-number-invalid", $"Give a number from 1 to {club.MaxNominationsPerHost}: the most games you can bring.")
            : null;

    /// <summary>The lowest number none of these nominations has.</summary>
    public static int LowestFreeNumber(IEnumerable<Nomination> active)
    {
        var used = active.Select(n => n.Number).ToHashSet();
        return Enumerable.Range(1, used.Count + 1).First(n => !used.Contains(n));
    }

    /// <summary>
    /// What the game offering makes of a new game, or why it is refused; it changes nothing. A game at the number asked for is on
    /// its way out, so it is not counted: a host a merge left over the limit may still replace one, since that adds no game.
    /// </summary>
    public static Result<NewOffer> Offer(
        IGameOfferingPolicy offering, SelectionClubSettings club, IReadOnlyList<Nomination> hostsActive,
        GameId game, PlayerRange bgg, int? min, int? max, bool preferred, int? number)
    {
        var others = hostsActive.Where(n => number is null || n.Number != number).Select(ToOffer).ToList();
        var limits = others.Count < hostsActive.Count
            ? club with { MaxNominationsPerHost = Math.Max(club.MaxNominationsPerHost, hostsActive.Count) }
            : club;
        return offering.Offer(others, game, bgg, min, max, preferred, limits);
    }

    /// <summary>
    /// Add a nomination if the game offering accepts it; a new preferred game replaces the host's old one. With no
    /// <paramref name="number"/> it takes the lowest free one and replaces nothing. With a number in use, the game there is
    /// withdrawn, once nothing refuses the new one, and it does not count towards the limit (FR-019).
    /// </summary>
    public static Result<Nomination> Nominate(
        IGameOfferingPolicy offering, SelectionClubSettings club, IReadOnlyList<Nomination> hostsActive,
        GameNightId night, PersonId host, GameId game, PlayerRange bgg, int? min, int? max, bool preferred, int? number = null)
    {
        if (NumberRefusal(club, number) is { } invalid)
        {
            return invalid;
        }

        var replaced = number is null ? null : hostsActive.FirstOrDefault(n => n.Number == number);
        // The same game at its own number is no change: refused as any game offered twice, so its details are not lost.
        if (replaced?.GameId == game)
        {
            return Refuse.Conflict("already-nominated", "You've already nominated that game.");
        }

        var offer = Offer(offering, club, hostsActive, game, bgg, min, max, preferred, number);
        if (!offer.IsSuccess)
        {
            return offer.Refusal!;
        }

        replaced?.Withdraw();
        var nomination = Nomination.Create(night, host, game, number ?? LowestFreeNumber(hostsActive), offer.Value!.MinPlayers, offer.Value.MaxPlayers, host);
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

    /// <summary>
    /// A merged name's nomination becomes their account's. The account's own numbers stay; a game that moves keeps its number
    /// when it is free there, else takes the lowest free one (FR-019). <paramref name="onNight"/>: the night's nominations.
    /// </summary>
    public static void Repoint(Nomination nomination, PersonId from, PersonId to, IReadOnlyList<Nomination> onNight)
    {
        if (nomination.HostPersonId == from && !nomination.Withdrawn)
        {
            var theirs = onNight.Where(n => n != nomination && n.HostPersonId == to && !n.Withdrawn).ToList();
            if (theirs.Any(n => n.Number == nomination.Number))
            {
                nomination.Renumber(LowestFreeNumber(theirs));
            }
        }

        nomination.Repoint(from, to);
    }

    /// <summary>
    /// Undo a merge: a nomination goes back to its host with the number it had, or the lowest free one when another of that
    /// host's games has it (FR-019). <paramref name="onNight"/>: the night's nominations.
    /// </summary>
    public static void GiveBack(Nomination nomination, PersonId host, PersonId copyOwner, int? number, IReadOnlyList<Nomination> onNight)
    {
        nomination.GiveBack(host, copyOwner, number);
        var theirs = onNight.Where(n => n != nomination && n.HostPersonId == host && !n.Withdrawn).ToList();
        if (!nomination.Withdrawn && theirs.Any(n => n.Number == nomination.Number))
        {
            nomination.Renumber(LowestFreeNumber(theirs));
        }
    }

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