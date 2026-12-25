using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Settings;
using GameKnights.Selection.Domain.Votes;
using GameKnights.SharedKernel.Options;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Application;

public interface ISelectionRepository
{
    Task<IReadOnlyList<Phase>> GetPhasesAsync(GameNightId night, CancellationToken ct);
    Task<IReadOnlyList<Phase>> GetUnsettledPhasesAsync(CancellationToken ct);
    void AddPhase(Phase phase);
    Task<IReadOnlyList<Nomination>> GetNominationsAsync(GameNightId night, CancellationToken ct);
    void AddNomination(Nomination nomination);
    Task<IReadOnlyList<Ballot>> GetBallotsAsync(GameNightId night, CancellationToken ct);
    Task<Ballot?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct);
    /// <summary>The person's ballots on every game night.</summary>
    Task<IReadOnlyList<Ballot>> GetBallotsOfAsync(PersonId person, CancellationToken ct);
    void RemoveBallot(Ballot ballot);
    /// <summary>The person's remembered OK and Not for me marks, one per game (FR-101-12).</summary>
    Task<IReadOnlyList<RememberedMark>> GetRememberedMarksAsync(PersonId person, CancellationToken ct);
    void AddRememberedMark(RememberedMark mark);
    void RemoveRememberedMark(RememberedMark mark);
    /// <summary>Nominations the person hosts or brings a copy for, on every game night.</summary>
    Task<IReadOnlyList<Nomination>> GetNominationsOfAsync(PersonId person, CancellationToken ct);
    void AddBallot(Ballot ballot);
    /// <summary>The night's settings snapshot, taken when it opened (T101); null when none was taken.</summary>
    Task<NightSettings?> GetNightSettingsAsync(GameNightId night, CancellationToken ct);
    /// <summary>
    /// Saves a night's settings snapshot unless one is already there (the night opening and a first read can race,
    /// and an import opens nights more than once), and returns the one kept.
    /// </summary>
    Task<NightSettings> AddNightSettingsOnceAsync(NightSettings settings, CancellationToken ct);
    /// <summary>The club's default selection mode (#117); null until one is set or copied.</summary>
    Task<ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct);
    void AddClubDefaults(ClubSelectionDefaults defaults);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class SelectionMap
{
    public static PhaseDto ToDto(this Phase p, DateTimeOffset now) =>
        new(p.Kind, p.OpensAt, p.ClosesAt, (PhaseStateDto)(int)p.StateAt(now), p.Locked);

    public static BallotDto ToDto(this Ballot b) => new(b.PersonId, b.Ranks, b.Ok, b.No, b.Channel, b.IsProxy, b.UpdatedAt, b.Teach, b.IsDefault, b.Places);

    public static OfferedHostDto ToHostDto(this Nomination n) => new(n.Id, n.HostPersonId, n.Preferred, n.MinPlayers, n.MaxPlayers,
        n.Expansions.Select(e => new ExpansionDto(e.BggId, e.Name, e.MaxPlayers)).ToList(), n.Teaching, n.TutorialLink, n.TableTeach);

}

/// <summary>The options the night's settings snapshot chooses for each Selection slot, with the snapshot (T101).</summary>
public sealed record ChosenSelectionOptions(
    SelectionClubSettings Club,
    IHostSelectionPolicy HostSelection,
    IGameOfferingPolicy GameOffering,
    IParticipantChoicePolicy ParticipantChoice);

/// <summary>
/// The one place Selection turns a mode's name into the mode a night runs: the named mode when the host registers it,
/// else the first mode the host registers. An empty or unknown name never throws; a host that registers no mode fails
/// when it starts.
/// </summary>
public sealed class SelectionModeForNight
{
    private readonly OptionRegistry<ISelectionMode> _modes;
    private readonly NightSettingsSnapshot? _snapshots;

    public SelectionModeForNight(OptionRegistry<ISelectionMode> modes, NightSettingsSnapshot? snapshots = null)
    {
        RequireAtLeastOneSelectionMode(modes);
        _modes = modes;
        _snapshots = snapshots;
    }

    /// <summary>Refuses a host that registers no selection mode: it cannot run a night.</summary>
    public static void RequireAtLeastOneSelectionMode(OptionRegistry<ISelectionMode> modes)
    {
        if (modes.All.Count == 0)
        {
            throw new InvalidOperationException("No selection mode is registered; the host must register at least one selection mode.");
        }
    }

    public ISelectionMode ModeFor(string? name) => Named(name) ?? _modes.All.First();

    /// <summary>
    /// The mode the night runs. An opened night takes and keeps its settings snapshot, as choosing its options does;
    /// a night not yet opened previews the club's current settings and stores nothing.
    /// </summary>
    public async Task<ISelectionMode> ModeForNightAsync(GameNightId night, bool opened, CancellationToken ct)
    {
        var snapshots = _snapshots ?? throw new InvalidOperationException("No night settings to read the night's mode from.");
        return ModeFor((opened ? await snapshots.GetAsync(night, ct) : await snapshots.PeekAsync(night, ct)).Mode);
    }

    private ISelectionMode? Named(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : _modes.All.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>A host that registers no selection mode fails when it starts, before any night is read.</summary>
internal sealed class RefuseHostWithoutSelectionMode(OptionRegistry<ISelectionMode> modes) : GameKnights.SharedKernel.Application.IUpgradeStep
{
    public Task RunAsync(CancellationToken ct)
    {
        SelectionModeForNight.RequireAtLeastOneSelectionMode(modes);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Resolves the option for each slot by the name the night's settings snapshot gives (FR-040), through each
/// slot's registry. Selection never names or creates an option itself.
/// </summary>
public sealed class SelectionOptions(
    NightSettingsSnapshot snapshots,
    OptionRegistry<ISelectionMode> modes,
    OptionRegistry<IHostSelectionPolicy> hostSelection,
    OptionRegistry<IGameOfferingPolicy> gameOffering,
    OptionRegistry<IParticipantChoicePolicy> participantChoice)
{
    public async Task<ChosenSelectionOptions> ChosenAsync(GameNightId night, CancellationToken ct)
    {
        var club = await snapshots.GetAsync(night, ct);
        var stages = new SelectionModeForNight(modes).ModeFor(club.Mode).Stages(club);
        return new ChosenSelectionOptions(
            club,
            hostSelection.Get(stages.HostSelection),
            gameOffering.Get(stages.GameOffering),
            participantChoice.Get(stages.ParticipantChoice));
    }

    /// <summary>
    /// The club's settings as Selection's options read them: the mode from Selection's own club defaults (#117), the
    /// nomination and rank limits from Membership. No points: they are Seating's.
    /// </summary>
    public static SelectionClubSettings ToSelection(ClubSettingsDto s, string mode) => new(mode, s.MaxNominationsPerHost, s.MaxRanks);
}

/// <summary>
/// A night's settings snapshot (FR-040, FR-021a; T101): taken from the club's settings when the night opens, and
/// read from then on. A night opened before snapshots were kept takes its snapshot the first time it is read.
/// </summary>
public sealed class NightSettingsSnapshot(ISelectionRepository repo, IMembershipQueries membership, TimeProvider clock, OptionRegistry<ISelectionMode>? modes = null)
{
    public async Task<SelectionClubSettings> GetAsync(GameNightId night, CancellationToken ct) =>
        (await GetOrTakeAsync(night, ct)).ToSettings();

    public async Task<NightSettings> GetOrTakeAsync(GameNightId night, CancellationToken ct)
    {
        if (await repo.GetNightSettingsAsync(night, ct) is { } taken)
        {
            return taken;
        }

        var snapshot = NightSettings.Take(night, await ClubNowAsync(ct), clock.GetUtcNow());
        return await repo.AddNightSettingsOnceAsync(snapshot, ct);
    }

    /// <summary>The night's snapshot if it has one, else the club's current settings; stores nothing.</summary>
    public async Task<SelectionClubSettings> PeekAsync(GameNightId night, CancellationToken ct) =>
        (await repo.GetNightSettingsAsync(night, ct))?.ToSettings() ?? await ClubNowAsync(ct);

    /// <summary>The club's current settings as Selection reads them, naming the mode the resolver picks for the club.</summary>
    public async Task<SelectionClubSettings> ClubNowAsync(CancellationToken ct) =>
        Resolved(SelectionOptions.ToSelection(await membership.GetClubSettingsAsync(ct), await ClubModeAsync(repo, ct)));

    private SelectionClubSettings Resolved(SelectionClubSettings club) =>
        modes is null ? club : club with { Mode = new SelectionModeForNight(modes).ModeFor(club.Mode).Name };

    /// <summary>The club's default selection mode as stored, Selection's own (#117); unset (no mode named) when none is set.</summary>
    public static async Task<string> ClubModeAsync(ISelectionRepository repo, CancellationToken ct) =>
        (await repo.GetClubDefaultsAsync(ct))?.Mode ?? ClubSelectionDefaults.Unset.Mode;
}

/// <summary>Set the club's default selection mode (#117); organisers only. The mode is a name the club offers.</summary>
internal sealed class SetClubSelectionDefaults(ISelectionRepository repo, IMembershipQueries membership) : ISetClubSelectionDefaults
{
    public async Task<Result<string>> SetAsync(string mode, PersonId organiser, CancellationToken ct)
    {
        if (await membership.GetRoleAsync(organiser, ct) != RoleDto.Organiser)
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change the club's defaults.");
        }

        if (mode is not { Length: > 0 and <= 64 })
        {
            return Refuse.Invalid("option-invalid", "Choose one of the options offered.");
        }

        if (await repo.GetClubDefaultsAsync(ct) is { } stored)
        {
            stored.Set(mode);
        }
        else
        {
            repo.AddClubDefaults(ClubSelectionDefaults.Start(mode));
        }

        await repo.SaveAsync(ct);
        return Result<string>.Ok(mode);
    }
}

/// <summary>
/// The copy-first move (#117, FR-002): on the first start after the upgrade, Membership's default selection mode is
/// copied into Selection's own club defaults unless Selection already holds one. A second run changes nothing.
/// </summary>
internal sealed class CopyClubSelectionDefaults(ISelectionRepository repo, IMembershipQueries membership) : GameKnights.SharedKernel.Application.IUpgradeStep
{
    public async Task RunAsync(CancellationToken ct)
    {
        if (await repo.GetClubDefaultsAsync(ct) is not null)
        {
            return;
        }

        repo.AddClubDefaults(ClubSelectionDefaults.Start((await membership.GetClubSettingsAsync(ct)).SelectionMode));
        await repo.SaveAsync(ct);
    }
}

/// <summary>
/// A night's phase list: the phases its selection mode (the one in the night's settings snapshot) declares, in order. A
/// mode no longer offered gives way to the default mode's list.
/// </summary>
public sealed class NightPhaseList(NightSettingsSnapshot snapshots, OptionRegistry<ISelectionMode> modes)
{
    /// <summary>The choice of mode each list comes from.</summary>
    public SelectionModeForNight ModeForNight { get; } = new(modes, snapshots);

    /// <summary>
    /// The night's list, from its settings snapshot. Only opening the night takes the snapshot (<paramref name="take"/>);
    /// reading a night that has none uses the club's current settings and stores nothing.
    /// </summary>
    public async Task<IReadOnlyList<ModePhase>> ForNightAsync(GameNightId night, CancellationToken ct, bool take = false) =>
        Of(take ? await snapshots.GetAsync(night, ct) : await snapshots.PeekAsync(night, ct));

    public IReadOnlyList<ModePhase> Of(SelectionClubSettings club) => ModeForNight.ModeFor(club.Mode).Phases(club);

    /// <summary>The club's current settings as Selection reads them, for what no night has yet (the My messages list).</summary>
    public Task<SelectionClubSettings> ClubNowAsync(CancellationToken ct) => snapshots.ClubNowAsync(ct);

    /// <summary>The stored phases in the order the list gives them; a phase the list doesn't name comes last.</summary>
    public static IEnumerable<Phase> InOrder(IEnumerable<Phase> phases, IReadOnlyList<ModePhase> list) =>
        phases.OrderBy(p => list.ToList().FindIndex(m => m.Id == p.Kind) is var i and >= 0 ? i : int.MaxValue);
}

/// <summary>When a game night opens, snapshot the club's Selection settings for it (FR-040, FR-021a; T101).</summary>
public sealed class TakeNightSettings(NightSettingsSnapshot snapshots) : IDomainEventHandler<GameNightOpened>
{
    public Task HandleAsync(GameNightOpened e, CancellationToken cancellationToken) =>
        snapshots.GetOrTakeAsync(e.GameNightId, cancellationToken);
}

/// <summary>Shared look-ups used by several Selection use cases.</summary>
public sealed class SelectionContext(ISelectionRepository repo, IMembershipQueries membership, TimeProvider clock, NightPhaseList phaseList)
{
    public DateTimeOffset Now => clock.GetUtcNow();

    public NightPhaseList PhaseList => phaseList;

    public async Task<bool> IsOrganiserAsync(PersonId? person, CancellationToken ct) =>
        person is { } p && await membership.GetRoleAsync(p, ct) == RoleDto.Organiser;

    /// <summary>The night's phase run by a stage (the first, if the mode gives it more than one); null when it has none.</summary>
    public async Task<Phase?> PhaseAsync(GameNightId night, SelectionStage stage, CancellationToken ct)
    {
        var id = (await phaseList.ForNightAsync(night, ct)).FirstOrDefault(p => p.RunBy == stage)?.Id;
        return id is null ? null : (await repo.GetPhasesAsync(night, ct)).FirstOrDefault(p => p.Kind == id);
    }

    public static IReadOnlySet<GameId> Offered(IEnumerable<Nomination> nominations) =>
        nominations.Where(n => !n.Withdrawn).Select(n => n.GameId).ToHashSet();
}

/// <summary>
/// When a game night opens, set up the phases its selection mode declares, in order, from the times it was opened
/// with (FR-009). Nothing is scheduled in code: a phase with no time closes when the organiser closes it, and the phase
/// after it opens then. The first phase opens at once unless the schedule says when.
/// </summary>
public sealed class SetUpPhases(ISelectionRepository repo, NightPhaseList phaseList) : IDomainEventHandler<GameNightOpened>
{
    public async Task HandleAsync(GameNightOpened e, CancellationToken cancellationToken)
    {
        if ((await repo.GetPhasesAsync(e.GameNightId, cancellationToken)).Count > 0)
        {
            return;
        }

        PhaseTimesDto? Times(string phase) => e.Phases?.FirstOrDefault(p => p.Phase == phase);
        var first = true;
        DateTimeOffset? beforeCloses = null;
        foreach (var phase in await phaseList.ForNightAsync(e.GameNightId, cancellationToken, take: true))
        {
            var times = Times(phase.Id);
            // Each phase opens at its own time, else when the one before it closes: at its scheduled close, or by hand.
            var opens = times?.OpensAt ?? (first ? e.OccurredAt : beforeCloses);
            repo.AddPhase(Phase.Create(e.GameNightId, phase.Id, opens, times?.ClosesAt, times?.RemindMinutesBefore));
            beforeCloses = times?.ClosesAt;
            first = false;
        }

        await repo.SaveAsync(cancellationToken);
    }
}
public sealed class RankOfferedGames(
    ISelectionRepository repo, SelectionContext context, IPeopleQueries people, IGameNightQueries nights, SelectionOptions options)
    : IRankOfferedGames
{
    public async Task<Result<BallotDto>> CastAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, CancellationToken ct, IReadOnlyDictionary<GameId, TeachAnswer>? teach = null)
    {
        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        if (!isOrganiser)
        {
            var target = await people.GetAsync(person, ct);
            if (target is null)
            {
                return Refuse.NotFound("person-not-found", "We don't know that person.");
            }

            if (channel == Channel.OpenLink && target.Kind == PersonKindDto.Account)
            {
                return Refuse.Forbidden("account-holder", $"{target.DisplayName} has an account, so they need to sign in to change their votes.");
            }

            if (channel != Channel.OpenLink && actor != person)
            {
                return Refuse.Forbidden("not-yours", "You can only change your own votes.");
            }

            var voting = await context.PhaseAsync(nightId, SelectionStage.ParticipantChoice, ct);
            if (voting is null || !voting.IsOpen(context.Now))
            {
                return voting is not null && voting.StateAt(context.Now) == PhaseState.Pending
                    ? Refuse.Conflict("voting-not-open", voting.OpensAt is { } opens ? $"Voting opens {opens:dddd HH:mm}." : "Voting opens when the host call closes.")
                    : Refuse.Conflict("voting-closed", "Voting has closed for this game night.");
            }
        }

        var registered = (await nights.GetRegistrationsAsync(nightId, ct)).Any(r => r.PersonId == person);
        if (!registered)
        {
            return Refuse.Conflict("not-registered", "Register for the game night first, then rank games.");
        }

        var chosen = await options.ChosenAsync(nightId, ct);
        var offered = SelectionContext.Offered(await repo.GetNominationsAsync(nightId, ct));
        var ballot = await repo.GetBallotAsync(nightId, person, ct);
        var isNew = ballot is null;
        ballot ??= Ballot.Start(nightId, person);
        var isProxy = isOrganiser && actor != person;
        // An import keeps its own channel, so the audit trail shows where the votes came from.
        var effectiveChannel = isProxy && channel != Channel.Import ? Channel.Proxy : channel;
        var refused = ballot.Cast(chosen.ParticipantChoice, chosen.Club, ranks, ok, no, offered, effectiveChannel, isProxy, context.Now, teach);
        if (refused is not null)
        {
            return refused;
        }

        if (isNew)
        {
            repo.AddBallot(ballot);
        }

        // FR-101-12: each OK or Not for me the member gives becomes their remembered mark for that game; marks an
        // organiser casts for them (sign_up_for_member, an import) are not remembered as the member's own.
        var remembered = isProxy ? [] : (await repo.GetRememberedMarksAsync(person, ct)).ToDictionary(m => m.GameId);
        foreach (var (game, mark) in isProxy ? [] : RememberedMark.From(ballot.Ok, ballot.No))
        {
            if (remembered.TryGetValue(game, out var known))
            {
                known.Change(mark, context.Now);
            }
            else
            {
                repo.AddRememberedMark(RememberedMark.Give(person, game, mark, context.Now));
            }
        }

        repo.Outbox.Add(new VotesChanged(nightId, person, actor, effectiveChannel,
            JsonSerializer.Serialize(new { ranks = ballot.Ranks, ok = ballot.Ok, no = ballot.No, teach = ballot.Teach.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.ToString()) })) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<BallotDto>.Ok(ballot.ToDto());
    }
}

public sealed class Nominate(
    ISelectionRepository repo, SelectionContext context, IGameQueries games, IMembershipQueries membership, IPeopleQueries people, SelectionOptions options)
    : INominate
{
    public Task<Result<OfferedHostDto>> NominateAsync(NominateRequest request, PersonId host, PersonId? actor, Channel channel, CancellationToken ct) =>
        NominateCoreAsync(request, host, actor, channel, forMember: false, ct);

    public async Task<Result<OfferedHostDto>> NominateForAsync(NominateRequest request, PersonId host, PersonId organiser, Channel channel, CancellationToken ct) =>
        await context.IsOrganiserAsync(organiser, ct)
            ? await NominateCoreAsync(request, host, organiser, channel, forMember: true, ct)
            : Refuse.Forbidden("organisers-only", "Only organisers can nominate for someone else.");

    /// <summary>
    /// Who may act for a host (the shape of Permissions.CheckAsync): an organiser; the host themselves; anyone through the
    /// club link for a name-only host; the app itself (seeds) and an organiser's import.
    /// </summary>
    private async Task<(bool Allowed, bool IsOrganiser)> MayActForAsync(PersonId host, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        var allowed = isOrganiser
            || channel is Channel.System or Channel.Import
            || actor == host
            || (channel == Channel.OpenLink && await people.GetAsync(host, ct) is { Kind: PersonKindDto.NameOnly });
        return (allowed, isOrganiser);
    }

    /// <summary>Proxy only when an organiser acts for someone else and it is not the import (as registration and votes).</summary>
    private static Channel Recorded(bool isOrganiser, PersonId? actor, PersonId host, Channel channel) =>
        isOrganiser && actor is { } a && a != host && channel != Channel.Import ? Channel.Proxy : channel;

    // An organiser acting for a member may do so at any time, so the host call need not be open (M21).
    private async Task<Result<OfferedHostDto>> NominateCoreAsync(
        NominateRequest request, PersonId host, PersonId? actor, Channel channel, bool forMember, CancellationToken ct)
    {
        var (allowed, isOrganiser) = await MayActForAsync(host, actor, channel, ct);
        if (!allowed)
        {
            return Refuse.Forbidden("not-yours", "You can only nominate games for yourself.");
        }

        var recorded = Recorded(isOrganiser, actor, host, channel);
        var proxy = recorded == Channel.Proxy;
        var chosen = await options.ChosenAsync(request.NightId, ct);
        var role = await membership.GetRoleAsync(host, ct);
        // A name-only member is a member with no account, and may host (decided 2026-12-09).
        var isMember = role is not null || await people.GetAsync(host, ct) is { Kind: PersonKindDto.NameOnly };
        var hostCall = await context.PhaseAsync(request.NightId, SelectionStage.HostSelection, ct);
        var mayHost = chosen.HostSelection.MayHost(
            new HostCandidate(isMember, role == RoleDto.Organiser, forMember || proxy || (hostCall is not null && hostCall.IsOpen(context.Now))), chosen.Club);
        if (mayHost is not null)
        {
            return mayHost;
        }

        var found = await games.GetAsync(request.GameId, ct);
        if (found is null)
        {
            return Refuse.NotFound("game-not-found", "Look the game up first, then nominate it.");
        }

        var game = Result<GameDto>.Ok(found);

        var all = await repo.GetNominationsAsync(request.NightId, ct);
        var hostsActive = all.Where(n => n.HostPersonId == host && !n.Withdrawn).ToList();
        var nomination = HostCall.Nominate(chosen.GameOffering, chosen.Club, hostsActive, request.NightId, host, game.Value!.Id,
            new PlayerRange(game.Value.MinPlayers, game.Value.MaxPlayers), request.MinPlayers, request.MaxPlayers, request.Preferred);
        if (!nomination.IsSuccess)
        {
            return nomination.Refusal!;
        }

        repo.AddNomination(nomination.Value!);
        repo.Outbox.Add(new GamesOffered(request.NightId, game.Value.Id, host) { OccurredAt = context.Now });
        // GameNights signs the host up from this (FR-012; #120).
        repo.Outbox.Add(new HostNominated(request.NightId, host) { OccurredAt = context.Now });
        // One audit row each: a proxy nomination is NominatedForMember, any other is Nominated (#54).
        repo.Outbox.Add(proxy
            ? new NominatedForMember(request.NightId, game.Value.Id, host, actor) { OccurredAt = context.Now }
            : new Nominated(request.NightId, game.Value.Id, host, actor, recorded) { OccurredAt = context.Now });

        await repo.SaveAsync(ct);
        return Result<OfferedHostDto>.Ok(nomination.Value!.ToHostDto());
    }

    public async Task<Result<bool>> WithdrawAsync(GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var all = await repo.GetNominationsAsync(nightId, ct);
        var nomination = all.FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        var (allowed, isOrganiser) = await MayActForAsync(nomination.HostPersonId, actor, channel, ct);
        if (!allowed)
        {
            return Refuse.Forbidden("not-yours", "You can only withdraw your own nominations.");
        }

        var voting = await context.PhaseAsync(nightId, SelectionStage.ParticipantChoice, ct);
        if (!isOrganiser && voting is not null && voting.StateAt(context.Now) == PhaseState.Closed)
        {
            return Refuse.Conflict("voting-closed", "Voting has closed; ask an organiser to change the games.");
        }

        HostCall.Withdraw(nomination);
        repo.Outbox.Add(new NominationWithdrawn(nightId, nomination.GameId, nomination.HostPersonId, actor,
            Recorded(isOrganiser, actor, nomination.HostPersonId, channel)) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public async Task<Result<bool>> MarkPreferredAsync(GameNightId nightId, Guid nominationId, PersonId host, PersonId? actor, Channel channel, CancellationToken ct)
    {
        var all = await repo.GetNominationsAsync(nightId, ct);
        var nomination = all.FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn && n.HostPersonId == host);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        var (allowed, isOrganiser) = await MayActForAsync(host, actor, channel, ct);
        if (!allowed)
        {
            return Refuse.Forbidden("not-yours", "You can only change your own nominations.");
        }

        HostCall.MarkPreferred(nomination, all.Where(n => n.HostPersonId == host && !n.Withdrawn).ToList());
        repo.Outbox.Add(new NominationPreferred(nightId, nomination.GameId, host, actor, Recorded(isOrganiser, actor, host, channel)) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public Task<Result<OfferedHostDto>> SetPlayersAsync(GameNightId nightId, Guid nominationId, int minPlayers, int maxPlayers, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"players {minPlayers}-{maxPlayers}", (offering, n, bgg) => HostCall.SetPlayers(offering, n, bgg, minPlayers, maxPlayers), ct);

    public Task<Result<OfferedHostDto>> AddExpansionAsync(GameNightId nightId, Guid nominationId, ExpansionDto expansion, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"+{expansion.Name}",
            (offering, n, _) => HostCall.AddExpansion(offering, n, new NominationExpansion(expansion.BggId, expansion.Name, expansion.MaxPlayers)), ct);

    public Task<Result<OfferedHostDto>> RemoveExpansionAsync(GameNightId nightId, Guid nominationId, string name, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"-{name}", (offering, n, bgg) => HostCall.RemoveExpansion(offering, n, bgg, name), ct);

    public Task<Result<OfferedHostDto>> SetTeachingAsync(GameNightId nightId, Guid nominationId, TeachingChoice teaching, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"teaching {teaching}", (_, n, _) => HostCall.SetTeaching(n, teaching), ct, afterVoting: true);

    public Task<Result<OfferedHostDto>> SetTutorialLinkAsync(GameNightId nightId, Guid nominationId, string? tutorialLink, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"tutorial {tutorialLink?.Trim() ?? "none"}", (_, n, _) => HostCall.SetTutorialLink(n, tutorialLink), ct, afterVoting: true);

    public Task<Result<OfferedHostDto>> SetTableTeachAsync(GameNightId nightId, Guid nominationId, bool? on, PersonId? actor, Channel channel, CancellationToken ct) =>
        Change(nightId, nominationId, actor, channel, $"table teach {(on is null ? "club policy" : on.Value ? "on" : "off")}", (_, n, _) => HostCall.SetTableTeach(n, on), ct, afterVoting: true);

    // The host, or an organiser, until voting closes (organisers any time), as for withdrawing. The teaching
    // choice and the tutorial link help the night itself, so the host can change them after voting closes too.
    private async Task<Result<OfferedHostDto>> Change(
        GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, string change,
        Func<IGameOfferingPolicy, Nomination, PlayerRange, Result<bool>> apply, CancellationToken ct, bool afterVoting = false)
    {
        var nomination = (await repo.GetNominationsAsync(nightId, ct)).FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        var (allowed, isOrganiser) = await MayActForAsync(nomination.HostPersonId, actor, channel, ct);
        if (!allowed)
        {
            return Refuse.Forbidden("not-yours", "You can only change your own nominations.");
        }

        var voting = await context.PhaseAsync(nightId, SelectionStage.ParticipantChoice, ct);
        if (!isOrganiser && !afterVoting && voting is not null && voting.StateAt(context.Now) == PhaseState.Closed)
        {
            return Refuse.Conflict("voting-closed", "Voting has closed; ask an organiser to change the games.");
        }

        var game = await games.GetAsync(nomination.GameId, ct);
        if (game is null)
        {
            return Refuse.NotFound("game-not-found", "That game isn't known any more.");
        }

        var offering = (await options.ChosenAsync(nightId, ct)).GameOffering;
        var done = apply(offering, nomination, new PlayerRange(game.MinPlayers, game.MaxPlayers));
        if (!done.IsSuccess)
        {
            return done.Refusal!;
        }

        repo.Outbox.Add(new NominationChanged(nightId, nomination.GameId, nomination.HostPersonId, actor,
            Recorded(isOrganiser, actor, nomination.HostPersonId, channel), change) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<OfferedHostDto>.Ok(nomination.ToHostDto());
    }
}

/// <summary>
/// The organiser closes, extends, reopens or opens a phase (FR-010), whichever way it closes. Closing a
/// phase opens the one after it; each change is audited with PhaseChanged.
/// </summary>
public sealed class ControlPhases(ISelectionRepository repo, SelectionContext context) : IControlPhases
{
    public Task<Result<PhaseDto>> CloseAsync(GameNightId nightId, string kind, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Closed", p => p.CloseNow(context.Now), ct);

    public Task<Result<PhaseDto>> ExtendAsync(GameNightId nightId, string kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Extended", p => p.Extend(context.Now, until), ct);

    public Task<Result<PhaseDto>> ReopenAsync(GameNightId nightId, string kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Reopened", p => p.Reopen(context.Now, until), ct);

    public Task<Result<PhaseDto>> OpenAsync(GameNightId nightId, string kind, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Opened", p => p.OpenNow(context.Now), ct);

    private async Task<Result<PhaseDto>> Change(GameNightId nightId, string kind, PersonId organiser, string change, Func<Phase, Refusal?> apply, CancellationToken ct)
    {
        if (!await context.IsOrganiserAsync(organiser, ct))
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change phases.");
        }

        // A name is checked against the night's mode's phase list (FR-003); the change is made and audited under its id.
        var list = await context.PhaseList.ForNightAsync(nightId, ct);
        var id = ModePhase.Find(list, kind);
        var phases = await repo.GetPhasesAsync(nightId, ct);
        var phase = id is null ? null : phases.FirstOrDefault(p => p.Kind == id);
        if (phase is null)
        {
            return Refuse.NotFound("phase-not-found", "That phase doesn't exist for this game night.");
        }

        var oldClose = phase.ClosesAt;
        var refused = apply(phase);
        if (refused is not null)
        {
            return refused;
        }

        // The phase after this one opens when this one closes; a moved close moves an opening that followed it.
        var next = NightPhaseList.InOrder(phases, list).SkipWhile(p => p != phase).Skip(1).FirstOrDefault();
        if (next is not null && next.StateAt(context.Now) == PhaseState.Pending)
        {
            if (change == "Closed")
            {
                next.Follow(context.Now);
            }
            else if (change == "Extended" && next.OpensAt == oldClose)
            {
                next.FollowAt(phase.ClosesAt);
            }
        }

        repo.Outbox.Add(new PhaseChanged(nightId, phase.Kind, change, phase.ClosesAt, organiser) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<PhaseDto>.Ok(phase.ToDto(context.Now));
    }
}
/// <summary>
/// Tables are published: the night's phases lock, so none can be reopened or changed (FR-010), and any phase still
/// open, or not yet opened, closes then. Each close is audited with PhaseChanged; no "voting closed" or "voting open"
/// message goes out, as the tables published message is the one people get. Publishing again changes nothing.
/// </summary>
public sealed class LockPhases(ISelectionRepository repo, NightPhaseList phaseList, TimeProvider? clock = null) : ILockPhases
{
    public async Task LockAsync(GameNightId nightId, CancellationToken ct)
    {
        var phases = await repo.GetPhasesAsync(nightId, ct);
        if (phases.Any(p => !p.Locked))
        {
            foreach (var phase in phases)
            {
                phase.Lock();
            }

            await repo.SaveAsync(ct);
        }
    }

    public async Task CloseForPublishedTablesAsync(GameNightId nightId, PersonId? actor, CancellationToken ct)
    {
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var changed = false;
        foreach (var phase in NightPhaseList.InOrder(await repo.GetPhasesAsync(nightId, ct), await phaseList.ForNightAsync(nightId, ct)).ToList())
        {
            if (phase.CloseForPublishedTables(now))
            {
                repo.Outbox.Add(new PhaseChanged(nightId, phase.Kind, "Closed", phase.ClosesAt, actor) { OccurredAt = now });
                changed = true;
            }

            if (!phase.Locked)
            {
                phase.Lock();
                changed = true;
            }
        }

        if (changed)
        {
            await repo.SaveAsync(ct);
        }
    }
}

public sealed class AdvanceDuePhases(ISelectionRepository repo, TimeProvider clock) : IAdvanceDuePhases
{
    public async Task<int> AdvanceAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var count = 0;
        foreach (var phase in await repo.GetUnsettledPhasesAsync(ct))
        {
            foreach (var a in phase.TakeDueAnnouncements(now))
            {
                IDomainEvent e = a switch
                {
                    PhaseAnnouncement.Opened => new PhaseOpened(phase.GameNightId, phase.Kind, phase.ClosesAt) { OccurredAt = now },
                    PhaseAnnouncement.ClosingSoon => ClosingSoon(phase, now),
                    _ => new PhaseClosed(phase.GameNightId, phase.Kind) { OccurredAt = now },
                };
                repo.Outbox.Add(e);
                count++;
            }
        }

        await repo.SaveAsync(ct);
        return count;
    }

    /// <summary>"Closes soon", saying which of the phase's reminders it is and how long before the close it was set for.</summary>
    private static PhaseClosingSoon ClosingSoon(Phase phase, DateTimeOffset now)
    {
        var number = Math.Max(1, phase.ReminderNumber(now));
        var minutes = phase.ReminderMinutes.Count >= number ? phase.ReminderMinutes[number - 1] : (int?)null;
        return new PhaseClosingSoon(phase.GameNightId, phase.Kind, phase.ClosesAt!.Value, number, minutes) { OccurredAt = now };
    }
}

public sealed class SelectionQueries(
    ISelectionRepository repo, TimeProvider clock, NightSettingsSnapshot snapshots, NightPhaseList phaseList, PhaseMessageOwners messages) : ISelectionQueries
{
    public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => snapshots.GetAsync(night, ct);

    public async Task<string> GetClubSelectionModeAsync(CancellationToken ct) => phaseList.ModeForNight.ModeFor(await NightSettingsSnapshot.ClubModeAsync(repo, ct)).Name;

    /// <summary>An opened night (one with phases) runs the mode its snapshot keeps; a night not yet opened previews the club's.</summary>
    public async Task<ISelectionMode?> GetNightSelectionModeAsync(GameNightId night, CancellationToken ct) =>
        await phaseList.ModeForNight.ModeForNightAsync(night, (await repo.GetPhasesAsync(night, ct)).Count > 0, ct);

    public async Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) =>
        NightPhaseList.InOrder(await repo.GetPhasesAsync(night, ct), await phaseList.ForNightAsync(night, ct)).Select(p => p.ToDto(clock.GetUtcNow())).ToList();

    public Task<IReadOnlyList<ModePhase>> GetPhaseListAsync(GameNightId night, CancellationToken ct) => phaseList.ForNightAsync(night, ct);

    public async Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        messages.For(night is { } n ? await snapshots.GetAsync(n, ct) : await phaseList.ClubNowAsync(ct));

    /// <summary>The id of the phase the night's participant choice runs.</summary>
    private async Task<string?> ChoicePhaseAsync(GameNightId night, CancellationToken ct) =>
        (await phaseList.ForNightAsync(night, ct)).FirstOrDefault(p => p.RunBy == SelectionStage.ParticipantChoice)?.Id;

    public async Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct)
    {
        var nominations = (await repo.GetNominationsAsync(night, ct)).Where(n => !n.Withdrawn).ToList();
        var offered = SelectionContext.Offered(nominations);
        var ballots = Ballot.WithHostDefaults(night, await repo.GetBallotsAsync(night, ct), nominations.Select(n => (n.HostPersonId, n.GameId, n.Preferred)), await repo.GetPhasesAsync(night, ct), await ChoicePhaseAsync(night, ct));
        return nominations.GroupBy(n => n.GameId)
            .Select(g => new OfferedGameDto(
                g.Key,
                g.Select(n => n.ToHostDto()).ToList(),
                ballots.Count(b => b.EffectiveRanks(offered).Contains(g.Key))))
            .ToList();
    }

    public async Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        (await repo.GetBallotAsync(night, person, ct))?.ToDto()
            ?? (await CountingAsync(night, ct)).FirstOrDefault(b => b.PersonId == person)?.ToDto();

    public async Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct)
    {
        var offered = SelectionContext.Offered(await repo.GetNominationsAsync(night, ct)).ToHashSet();
        var ballot = await repo.GetBallotAsync(night, person, ct);
        var (ok, no) = RememberedMark.Offered(await repo.GetRememberedMarksAsync(person, ct), offered, ballot?.Ranks ?? [], ballot?.Ok ?? [], ballot?.No ?? []);
        return new RememberedMarksDto(ok, no);
    }

    /// <summary>Every ballot that counts, hosts' defaults included (FR-016a).</summary>
    public async Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) =>
        (await CountingAsync(night, ct)).Select(b => b.ToDto()).ToList();

    private async Task<IReadOnlyList<Ballot>> CountingAsync(GameNightId night, CancellationToken ct)
    {
        var nominations = (await repo.GetNominationsAsync(night, ct)).Where(n => !n.Withdrawn);
        return Ballot.WithHostDefaults(night, await repo.GetBallotsAsync(night, ct), nominations.Select(n => (n.HostPersonId, n.GameId, n.Preferred)), await repo.GetPhasesAsync(night, ct), await ChoicePhaseAsync(night, ct));
    }
}

/// <summary>
/// A past night's nominations and ballots, written straight as they stood (the club import): no phase, policy or
/// notification is involved, and nothing already there changes. Each host's first game is their preferred one unless
/// they already have one.
/// </summary>
public sealed class RecordPastSelection(ISelectionRepository repo, SelectionContext context) : IRecordPastSelection
{
    public async Task<Result<PastSelectionOutcome>> RecordAsync(
        GameNightId night, IReadOnlyList<PastNomination> nominations, IReadOnlyList<PastBallot> ballots, PersonId organiser, bool dry, CancellationToken ct)
    {
        if (!await context.IsOrganiserAsync(organiser, ct))
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can bring in the club's history.");
        }

        int nAdded = 0, nSkipped = 0, bAdded = 0, bSkipped = 0;
        var all = (await repo.GetNominationsAsync(night, ct)).Where(n => !n.Withdrawn).ToList();
        foreach (var host in nominations.GroupBy(n => n.Host))
        {
            var hasPreferred = all.Any(n => n.HostPersonId == host.Key && n.Preferred);
            foreach (var p in host.DistinctBy(p => p.GameId))
            {
                if (all.Any(n => n.HostPersonId == host.Key && n.GameId == p.GameId))
                {
                    nSkipped++;
                    continue;
                }

                var nomination = Nomination.Create(night, host.Key, p.GameId, p.MinPlayers, p.MaxPlayers, host.Key);
                if (!hasPreferred)
                {
                    nomination.SetPreferred(true);
                    hasPreferred = true;
                }

                all.Add(nomination);
                if (!dry)
                {
                    repo.AddNomination(nomination);
                }

                nAdded++;
            }
        }

        var offered = SelectionContext.Offered(all);
        var cast = (await repo.GetBallotsAsync(night, ct)).Select(b => b.PersonId).ToHashSet();
        foreach (var b in ballots.DistinctBy(b => b.Voter))
        {
            if (cast.Contains(b.Voter))
            {
                bSkipped++;
                continue;
            }

            var ballot = Ballot.Record(night, b.Voter, b.Top, b.Happy, offered, context.Now);
            if (ballot.Ranks.Count + ballot.Ok.Count == 0)
            {
                continue;
            }

            if (!dry)
            {
                repo.AddBallot(ballot);
            }

            bAdded++;
        }

        if (!dry && nAdded + bAdded > 0)
        {
            repo.Outbox.Add(new PastSelectionRecorded(night, nAdded, bAdded, organiser) { OccurredAt = context.Now });
            await repo.SaveAsync(ct);
        }

        return Result<PastSelectionOutcome>.Ok(new PastSelectionOutcome(nAdded, nSkipped, bAdded, bSkipped));
    }
}

/// <summary>Repoint a merged member's ballots and nominations, on every game night, to their account.</summary>
/// <remarks>
/// The account's own ballot wins a clash; the merge record keeps the losing ballot whole, and which ballots and
/// nominations moved, so <see cref="UndoMergedSelection"/> puts everything back (FR-006a).
/// </remarks>
public sealed class RepointMergedSelection(ISelectionRepository repo, IMergeRecords<Ballot> records, TimeProvider clock) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged e, CancellationToken cancellationToken)
    {
        var moved = new List<Guid>();
        var lost = new List<BallotSnapshot>();
        foreach (var b in await repo.GetBallotsOfAsync(e.From, cancellationToken))
        {
            var snapshot = b.Snapshot();
            if (b.MergeInto(e.To, await repo.GetBallotAsync(b.GameNightId, e.To, cancellationToken)))
            {
                lost.Add(snapshot);
                repo.RemoveBallot(b);
            }
            else
            {
                moved.Add(b.Id);
            }
        }

        var nominations = new List<NominationPeople>();
        foreach (var n in await repo.GetNominationsOfAsync(e.From, cancellationToken))
        {
            nominations.Add(new NominationPeople(n.Id, n.HostPersonId.Value, n.CopyOwnerPersonId.Value));
            HostCall.Repoint(n, e.From, e.To);
        }

        // The name's last OK and Not for me marks go with it (FR-101-12); the later of two on one game is kept.
        var (moveMarks, loseMarks) = RememberedMark.Merge(await repo.GetRememberedMarksAsync(e.From, cancellationToken), await repo.GetRememberedMarksAsync(e.To, cancellationToken));
        var lostMarks = loseMarks.Select(m => m.Snapshot()).ToList();
        foreach (var m in loseMarks)
        {
            repo.RemoveRememberedMark(m);
        }

        foreach (var m in moveMarks)
        {
            m.Repoint(e.To);
        }

        records.Add(e.From, e.To, JsonSerializer.Serialize(new MergedSelection(moved, lost, nominations, [.. moveMarks.Select(m => m.Id)], lostMarks), MergeJson.Options), clock.GetUtcNow());
        await repo.SaveAsync(cancellationToken);
    }
}

/// <summary>An organiser undid a claim: ballots and nominations go back to the name-only member, clashing ballots included.</summary>
public sealed class UndoMergedSelection(ISelectionRepository repo, IMergeRecords<Ballot> records, TimeProvider clock) : IDomainEventHandler<NameClaimUndone>
{
    public async Task HandleAsync(NameClaimUndone e, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(e.NameOnly, e.Account, cancellationToken) is not { } record
            || JsonSerializer.Deserialize<MergedSelection>(record.Payload, MergeJson.Options) is not { } kept)
        {
            return;
        }

        foreach (var b in await repo.GetBallotsOfAsync(e.Account, cancellationToken))
        {
            if (kept.MovedBallots.Contains(b.Id))
            {
                b.GiveBack(e.NameOnly);
            }
        }

        foreach (var lost in kept.LostBallots)
        {
            repo.AddBallot(Ballot.Restore(lost));
        }

        var nominations = (await repo.GetNominationsOfAsync(e.Account, cancellationToken)).ToDictionary(n => n.Id);
        foreach (var n in kept.Nominations)
        {
            if (nominations.TryGetValue(n.Id, out var nomination))
            {
                nomination.GiveBack(new PersonId(n.Host), new PersonId(n.CopyOwner));
            }
        }

        var movedMarks = kept.MovedMarks ?? [];
        var accountMarks = await repo.GetRememberedMarksAsync(e.Account, cancellationToken);
        foreach (var m in accountMarks.Where(m => movedMarks.Contains(m.Id)))
        {
            m.Repoint(e.NameOnly);
        }

        // A lost mark comes back unless its person has marked that game again since.
        var nameOnlyGames = (await repo.GetRememberedMarksAsync(e.NameOnly, cancellationToken)).Select(m => m.GameId)
            .Concat(accountMarks.Where(m => movedMarks.Contains(m.Id)).Select(m => m.GameId)).ToHashSet();
        var accountGames = accountMarks.Where(m => !movedMarks.Contains(m.Id)).Select(m => m.GameId).ToHashSet();
        foreach (var s in kept.LostMarks ?? [])
        {
            var games = s.Person == e.NameOnly.Value ? nameOnlyGames : accountGames;
            if (games.Add(new GameId(s.Game)))
            {
                repo.AddRememberedMark(RememberedMark.Restore(s));
            }
        }

        record.UndoneAt = clock.GetUtcNow();
        await repo.SaveAsync(cancellationToken);
    }
}

public sealed record NominationPeople(Guid Id, Guid Host, Guid CopyOwner);

/// <summary>What a merge did in Selection: ballots moved, ballots that lost a clash (kept whole), nominations repointed, and remembered marks moved or lost (kept whole).</summary>
public sealed record MergedSelection(IReadOnlyList<Guid> MovedBallots, IReadOnlyList<BallotSnapshot> LostBallots, IReadOnlyList<NominationPeople> Nominations,
    IReadOnlyList<Guid>? MovedMarks = null, IReadOnlyList<RememberedMarkSnapshot>? LostMarks = null);
