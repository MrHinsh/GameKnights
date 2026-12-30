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
    /// <summary>The phases of all these nights, in one query.</summary>
    Task<IReadOnlyList<Phase>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>The nominations of all these nights, withdrawn ones included, in one query.</summary>
    Task<IReadOnlyList<Nomination>> GetNominationsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>The ballots of all these nights, in one query.</summary>
    Task<IReadOnlyList<Ballot>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>The settings snapshots of these nights, in one query; a night with none is left out.</summary>
    Task<IReadOnlyList<NightSettings>> GetNightSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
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
    /// <summary>Which of these nights have a settings snapshot, in one read.</summary>
    Task<IReadOnlySet<GameNightId>> GetNightsWithSettingsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>Which of these nights' snapshots have all four of their own points per rank (nights opened before #117), in one read.</summary>
    Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct);
    /// <summary>
    /// Saves a night's settings snapshot unless one is already there (the night opening and a first read can race,
    /// and an import opens nights more than once), and returns the one kept.
    /// </summary>
    Task<NightSettings> AddNightSettingsOnceAsync(NightSettings settings, CancellationToken ct);
    /// <summary>The club's default selection mode (#117); null until one is set or copied.</summary>
    Task<ClubSelectionDefaults?> GetClubDefaultsAsync(CancellationToken ct);
    void AddClubDefaults(ClubSelectionDefaults defaults);
    IOutbox Outbox { get; }
    /// <summary>
    /// Loads, checks and saves as one change, in its turn: requests that arrive together are each decided on what the one
    /// before saved. The change loads what it needs itself.
    /// </summary>
    Task<T> InTurnAsync<T>(Func<Task<T>> change, CancellationToken ct);
    Task SaveAsync(CancellationToken ct);
}

internal static class SelectionMap
{
    /// <summary>The phase, with the purpose the night's mode gives it; none for a phase the mode doesn't name.</summary>
    public static PhaseDto ToDto(this Phase p, DateTimeOffset now, IReadOnlyList<ModePhase> list) =>
        new(p.Kind, p.OpensAt, p.ClosesAt, (PhaseStateDto)(int)p.StateAt(now), p.Locked, list.FirstOrDefault(m => m.Id == p.Kind)?.Purpose);

    public static BallotDto ToDto(this Ballot b) => new(b.PersonId, b.Ranks, b.Ok, b.No, b.Channel, b.IsProxy, b.UpdatedAt, b.Teach, b.IsDefault, b.Places, b.AnyGame, b.PreferredComplexity);

    /// <summary>The ballot with each game its host has withdrawn gone, its own place left empty (FR-017).</summary>
    public static BallotDto ToDto(this Ballot b, IReadOnlySet<GameId> offered) => b.ToDto() with
    {
        Ranks = b.EffectiveRanks(offered), Places = b.EffectivePlaces(offered), Ok = b.EffectiveOk(offered),
        No = b.No.Where(offered.Contains).ToList(), Teach = b.EffectiveTeach(offered),
    };

    public static OfferedHostDto ToHostDto(this Nomination n) => new(n.Id, n.HostPersonId, n.Preferred, n.MinPlayers, n.MaxPlayers,
        n.Expansions.Select(e => new ExpansionDto(e.BggId, e.Name, e.MaxPlayers)).ToList(), n.Teaching, n.TutorialLink, n.TableTeach, n.Number);

}

/// <summary>The options the night's settings snapshot chooses for each Selection slot, with the snapshot (T101).</summary>
public sealed record ChosenSelectionOptions(
    SelectionClubSettings Club,
    IHostSelectionPolicy HostSelection,
    IGameOfferingPolicy GameOffering,
    IParticipantChoicePolicy ParticipantChoice);

/// <summary>
/// The one place Selection turns a mode's name into the mode a night runs: the named mode when the app registers it,
/// else the first mode the app registers. An empty or unknown name never throws; an app that registers no mode doesn't
/// start.
/// </summary>
public sealed class SelectionModeForNight
{
    private readonly OptionRegistry<ISelectionMode> _modes;

    public SelectionModeForNight(OptionRegistry<ISelectionMode> modes)
    {
        RequireAtLeastOneSelectionMode(modes);
        _modes = modes;
    }

    /// <summary>Refuses an app that registers no selection mode: it cannot run a night. The app calls this as it starts.</summary>
    public static void RequireAtLeastOneSelectionMode(OptionRegistry<ISelectionMode> modes)
    {
        if (modes.All.Count == 0)
        {
            throw new InvalidOperationException("No selection mode is registered; the app must register at least one selection mode.");
        }
    }

    public ISelectionMode ModeFor(string? name) => Named(name) ?? _modes.All.First();


    private ISelectionMode? Named(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : _modes.All.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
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
        var club = await snapshots.ForNightAsync(night, ct);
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
/// A night's settings snapshot (FR-040, FR-021a; T101): taken from the club's settings when the night opens, with the
/// night's own selection mode where it has one, and read from then on. A night opened before snapshots were kept takes its snapshot the first time it is read.
/// Every answer names the mode the night runs; a stored name that is blank or no longer offered stays stored as it is.
/// </summary>
public sealed class NightSettingsSnapshot(ISelectionRepository repo, IMembershipQueries membership, IGameNightQueries nights, TimeProvider clock, OptionRegistry<ISelectionMode>? modes = null)
{
    public async Task<SelectionClubSettings> GetAsync(GameNightId night, CancellationToken ct) =>
        Resolved((await GetOrTakeAsync(night, ct)).ToSettings());

    public async Task<NightSettings> GetOrTakeAsync(GameNightId night, CancellationToken ct)
    {
        if (await repo.GetNightSettingsAsync(night, ct) is { } taken)
        {
            return taken;
        }

        return await KeepAsync(night, await NowAsync(await nights.GetAsync(night, ct), ct), ct);
    }

    private Task<NightSettings> KeepAsync(GameNightId night, SelectionClubSettings settings, CancellationToken ct) =>
        repo.AddNightSettingsOnceAsync(NightSettings.Take(night, settings, clock.GetUtcNow()), ct);

    /// <summary>
    /// The night's settings, to read. An opened night takes and keeps its snapshot, the first time it is read if it has none;
    /// a night not yet opened previews the club's current settings and stores nothing. Whether it has opened is GameNights'
    /// fact, which holds a night from the moment it opens: the opening event reaches Selection later (#115 FR-008).
    /// </summary>
    public async Task<SelectionClubSettings> ForNightAsync(GameNightId night, CancellationToken ct)
    {
        if (await repo.GetNightSettingsAsync(night, ct) is { } taken)
        {
            return Resolved(taken.ToSettings());
        }

        var opened = await nights.GetAsync(night, ct);
        var now = await NowAsync(opened, ct);
        return Resolved(opened is null ? now : (await KeepAsync(night, now, ct)).ToSettings());
    }

    /// <summary>
    /// The night's snapshot if it has one, else what one taken now would hold; stores nothing, so another module may ask
    /// inside its own turn (a write would wait for that turn to end). It never follows a later default mode, as
    /// <see cref="FixOpenNightsAsync"/> runs before one is set.
    /// </summary>
    public async Task<SelectionClubSettings> PeekAsync(GameNightId night, CancellationToken ct) =>
        (await PeekAsync([night], ct))[night];

    /// <summary>The same for each of these nights. The club's settings and the nights are read only when a night has no snapshot.</summary>
    public async Task<IReadOnlyDictionary<GameNightId, SelectionClubSettings>> PeekAsync(IReadOnlyCollection<GameNightId> wanted, CancellationToken ct)
    {
        var settings = (await repo.GetNightSettingsAsync(wanted, ct)).ToDictionary(s => s.GameNightId, s => Resolved(s.ToSettings()));
        var without = wanted.Where(n => !settings.ContainsKey(n)).Distinct().ToList();
        if (without.Count > 0)
        {
            var club = await ClubNowAsync(ct);
            var own = await nights.GetManyAsync(without, ct);
            foreach (var night in without)
            {
                settings[night] = Resolved(InMode(club, own.GetValueOrDefault(night)?.SelectionMode));
            }
        }

        return settings;
    }

    /// <summary>
    /// Every open or restorable night without a snapshot takes one from <paramref name="club"/>, the settings still in force,
    /// before the club's default mode changes, so a night whose opening Selection has not heard of yet keeps the mode it
    /// opened with.
    /// </summary>
    public async Task FixOpenNightsAsync(SelectionClubSettings club, CancellationToken ct)
    {
        var open = await nights.GetOpenOrRestorableAsync(ct);
        var fixedAlready = await repo.GetNightsWithSettingsAsync(open.Select(n => n.Id).ToList(), ct);
        foreach (var night in open.Where(n => !fixedAlready.Contains(n.Id)))
        {
            await KeepAsync(night.Id, InMode(club, night.SelectionMode), ct);
        }
    }

    /// <summary>The club's current settings, with the night's own selection mode where it was given one.</summary>
    private async Task<SelectionClubSettings> NowAsync(GameNightDto? night, CancellationToken ct) =>
        InMode(await ClubNowAsync(ct), night?.SelectionMode);

    private static SelectionClubSettings InMode(SelectionClubSettings club, string? own) => own is null ? club : club with { Mode = own };

    /// <summary>The club's current settings as Selection reads them, naming the mode the resolver picks for the club.</summary>
    public async Task<SelectionClubSettings> ClubNowAsync(CancellationToken ct) =>
        Resolved(SelectionOptions.ToSelection(await membership.GetClubSettingsAsync(ct), await ClubModeAsync(repo, ct)));

    /// <summary>The name of the mode the resolver picks for the club, from Selection's own defaults alone.</summary>
    public async Task<string> ClubModeNowAsync(CancellationToken ct) => Resolved(new SelectionClubSettings(await ClubModeAsync(repo, ct))).Mode;

    private SelectionClubSettings Resolved(SelectionClubSettings club) =>
        modes is null ? club : club with { Mode = new SelectionModeForNight(modes).ModeFor(club.Mode).Name };

    /// <summary>The club's default selection mode as stored, Selection's own (#117); unset (no mode named) when none is set.</summary>
    public static async Task<string> ClubModeAsync(ISelectionRepository repo, CancellationToken ct) =>
        (await repo.GetClubDefaultsAsync(ct))?.Mode ?? ClubSelectionDefaults.Unset.Mode;
}

/// <summary>Set the club's default selection mode (#117); organisers only. The mode is a name the club offers.</summary>
internal sealed class SetClubSelectionDefaults(ISelectionRepository repo, IMembershipQueries membership, NightSettingsSnapshot snapshots) : ISetClubSelectionDefaults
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

        // In one turn: a night opens before it and is fixed with the mode in force, or after it and takes the new one.
        return await repo.InTurnAsync(async () =>
        {
            // Only a change of mode can move a night, so a save that keeps the mode the club runs reads no nights and no club settings.
            if (!mode.Equals(await snapshots.ClubModeNowAsync(ct), StringComparison.OrdinalIgnoreCase))
            {
                var current = await snapshots.ClubNowAsync(ct);
                await snapshots.FixOpenNightsAsync(current, ct);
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
        }, ct);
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
/// mode no longer offered gives way to the first mode the app registers.
/// </summary>
public sealed class NightPhaseList(NightSettingsSnapshot snapshots, OptionRegistry<ISelectionMode> modes)
{
    /// <summary>The choice of mode each list comes from.</summary>
    public SelectionModeForNight ModeForNight { get; } = new(modes);

    /// <summary>
    /// The night's list, from its settings snapshot. Only opening the night takes the snapshot (<paramref name="take"/>);
    /// reading stores nothing (<see cref="NightSettingsSnapshot.PeekAsync"/>).
    /// </summary>
    public async Task<IReadOnlyList<ModePhase>> ForNightAsync(GameNightId night, CancellationToken ct, bool take = false) =>
        Of(take ? await snapshots.GetAsync(night, ct) : await snapshots.PeekAsync(night, ct));

    /// <summary>The same for each of these nights; takes no snapshot.</summary>
    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<ModePhase>>> ForNightsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        (await snapshots.PeekAsync(nights, ct)).ToDictionary(n => n.Key, n => Of(n.Value));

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
    public static readonly Refusal NightNotOpen = Refuse.Conflict("night-not-open", "That game night is already closed or cancelled.");

    public DateTimeOffset Now => clock.GetUtcNow();

    public NightPhaseList PhaseList => phaseList;

    public async Task<bool> IsOrganiserAsync(PersonId? person, CancellationToken ct) =>
        person is { } p && await membership.GetRoleAsync(p, ct) == RoleDto.Organiser;

    /// <summary>The night's phase with a purpose, whatever its mode calls it; null when the night has none.</summary>
    public async Task<Phase?> PhaseAsync(GameNightId night, PhasePurpose purpose, CancellationToken ct)
    {
        var id = ModePhase.WithPurpose(await phaseList.ForNightAsync(night, ct), purpose);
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
    public Task<Result<BallotDto>> CastAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, CancellationToken ct, IReadOnlyDictionary<GameId, TeachAnswer>? teach = null, bool? anyGame = null,
        PreferredComplexity? preferredComplexity = null) =>
        repo.InTurnAsync(() => CastInTurnAsync(nightId, person, ranks, ok, no, actor, channel, teach, anyGame, preferredComplexity, ct), ct);

    public async Task<Refusal?> MayCastAsync(GameNightId nightId, PersonId person, PersonId? actor, Channel channel, CancellationToken ct)
    {
        if ((await nights.GetAsync(nightId, ct))?.Status == GameNightStatusDto.Cancelled)
        {
            return SelectionContext.NightNotOpen;
        }

        if (!await context.IsOrganiserAsync(actor, ct))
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

            var voting = await context.PhaseAsync(nightId, PhasePurpose.Voting, ct);
            if (voting is null || !voting.IsOpen(context.Now))
            {
                return voting is not null && voting.StateAt(context.Now) == PhaseState.Pending
                    ? Refuse.Conflict("voting-not-open", voting.OpensAt is { } opens ? $"Voting opens {opens:dddd HH:mm}." : "Voting opens when the host call closes.")
                    : Refuse.Conflict("voting-closed", "Voting has closed for this game night.");
            }
        }

        return await nights.IsRegisteredAsync(nightId, person, ct) ? null : Refuse.Conflict("not-registered", "Register for the game night first, then rank games.");
    }

    private async Task<Result<BallotDto>> CastInTurnAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, IReadOnlyDictionary<GameId, TeachAnswer>? teach, bool? anyGame,
        PreferredComplexity? preferredComplexity, CancellationToken ct)
    {
        if (await MayCastAsync(nightId, person, actor, channel, ct) is { } mayNot)
        {
            return mayNot;
        }

        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        var chosen = await options.ChosenAsync(nightId, ct);
        var offered = SelectionContext.Offered(await repo.GetNominationsAsync(nightId, ct));
        // Withdrawn and back before the withdrawal reached Selection: the old choices have gone, so this is a first ballot (FR-022).
        var withdrawals = await nights.GetWithdrawalsOnTheirWayAsync(nightId, ct);
        var stored = await repo.GetBallotAsync(nightId, person, ct);
        var gone = stored?.GoesWithWithdrawal(withdrawals) == true ? stored : null;
        var isNew = stored is null || gone is not null;
        var ballot = isNew ? Ballot.Start(nightId, person) : stored!;
        var isProxy = isOrganiser && actor != person;
        // An import keeps its own channel, so the audit trail shows where the votes came from.
        var effectiveChannel = isProxy && channel != Channel.Import ? Channel.Proxy : channel;
        var refused = ballot.Cast(chosen.ParticipantChoice, chosen.Club, ranks, ok, no, offered, effectiveChannel, isProxy, context.Now, teach, anyGame, preferredComplexity);
        if (refused is not null)
        {
            return refused;
        }

        if (gone is not null)
        {
            RemoveChoicesOnWithdrawal.Remove(repo, gone, withdrawals[person]);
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

        repo.Outbox.Add(new VotesChanged(nightId, person, actor, effectiveChannel, Audited(ballot)) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<BallotDto>.Ok(ballot.ToDto());
    }

    /// <summary>The ballot as the audit trail keeps it: each rank in its own place (an all-zeros id where empty), the marks, the teach answers, any game and how heavy.</summary>
    internal static string Audited(Ballot ballot) => JsonSerializer.Serialize(new
    {
        ranks = ballot.Places, ok = ballot.Ok, no = ballot.No,
        teach = ballot.Teach.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value.ToString()), anyGame = ballot.AnyGame,
        preferredComplexity = ballot.PreferredComplexity?.ToString(),
    });
}

/// <summary>
/// Withdrawing from a night, by any route, removes the person's choices for it (#113, FR-022): the ballot goes whole, so
/// someone who comes back chooses again, and a host's own games stand in for them again (FR-020). The marks remembered for
/// later nights are not changed, and the audit trail keeps what was chosen and that it went. Until this has run, everything
/// that reads or changes a ballot takes one that goes with a withdrawal on its way
/// (<see cref="IGameNightQueries.GetWithdrawalsOnTheirWayAsync"/>) as gone, so it makes no difference when the event arrives.
/// </summary>
public sealed class RemoveChoicesOnWithdrawal(ISelectionRepository repo) : IDomainEventHandler<RegistrationChanged>
{
    public Task HandleAsync(RegistrationChanged domainEvent, CancellationToken cancellationToken) =>
        domainEvent.Registered ? Task.CompletedTask : repo.InTurnAsync(() => RemoveAsync(domainEvent, cancellationToken), cancellationToken);

    private async Task<bool> RemoveAsync(RegistrationChanged domainEvent, CancellationToken cancellationToken)
    {
        if (await repo.GetBallotAsync(domainEvent.GameNightId, domainEvent.PersonId, cancellationToken) is not { } ballot
            || !ballot.GoesWithWithdrawal(domainEvent.OccurredAt))
        {
            return false;
        }

        Remove(repo, ballot, domainEvent.OccurredAt);
        await repo.SaveAsync(cancellationToken);
        return true;
    }

    /// <summary>The ballot goes whole, and the audit trail says so, at the time its voter withdrew.</summary>
    internal static void Remove(ISelectionRepository repo, Ballot ballot, DateTimeOffset withdrewAt)
    {
        repo.RemoveBallot(ballot);
        repo.Outbox.Add(new VotesChanged(ballot.GameNightId, ballot.PersonId, null, Channel.System,
            RankOfferedGames.Audited(Ballot.Start(ballot.GameNightId, ballot.PersonId))) { OccurredAt = withdrewAt });
    }
}

public sealed class Nominate(
    ISelectionRepository repo, SelectionContext context, IGameQueries games, IMembershipQueries membership, IPeopleQueries people, SelectionOptions options, INightPlaces places, IGameNightQueries nights)
    : INominate
{
    public Task<Result<OfferedHostDto>> NominateAsync(NominateRequest request, PersonId host, PersonId? actor, Channel channel, CancellationToken ct) =>
        NominateCoreAsync(request, host, actor, channel, forMember: false, ct);

    public async Task<Result<OfferedHostDto>> NominateForAsync(NominateRequest request, PersonId host, PersonId organiser, Channel channel, CancellationToken ct) =>
        await context.IsOrganiserAsync(organiser, ct)
            ? await NominateCoreAsync(request, host, organiser, channel, forMember: true, ct)
            : NotAnOrganiser;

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

    public async Task<Refusal?> MayNominateAsync(
        GameNightId nightId, PersonId host, PersonId? actor, Channel channel, int? number, CancellationToken ct,
        PlayerRange? newGame = null, int? min = null, int? max = null) =>
        await MayNominateAsync(nightId, host, actor, channel, number, forMember: false, ct)
            ?? await MayNominateNewGameAsync(nightId, host, actor, number, newGame, min, max, ct);

    public async Task<Refusal?> MayNominateForAsync(
        GameNightId nightId, PersonId host, PersonId organiser, int? number, CancellationToken ct,
        PlayerRange? newGame = null, int? min = null, int? max = null) =>
        await context.IsOrganiserAsync(organiser, ct)
            ? await MayNominateAsync(nightId, host, organiser, Channel.SignedIn, number, forMember: true, ct)
                ?? await MayNominateNewGameAsync(nightId, host, organiser, number, newGame, min, max, ct)
            : NotAnOrganiser;

    /// <summary>What would refuse a game that is saved only to be offered, asked before it is saved (FR-019).</summary>
    private async Task<Refusal?> MayNominateNewGameAsync(
        GameNightId nightId, PersonId host, PersonId? actor, int? number, PlayerRange? newGame, int? min, int? max, CancellationToken ct)
    {
        if (newGame is null)
        {
            return null;
        }

        var hostsActive = await ActiveOfAsync(nightId, host, ct);
        if (await ReplacingRefusalAsync(nightId, hostsActive, number, await context.IsOrganiserAsync(actor, ct), ct) is { } refused)
        {
            return refused;
        }

        var chosen = await options.ChosenAsync(nightId, ct);
        // The game's own players are the Library's to refuse, in its words, when they are all there is.
        var players = min is null && max is null ? new PlayerRange(1, 1) : newGame;
        return HostCall.Offer(chosen.GameOffering, chosen.Club, hostsActive, GameId.New(), players, min, max, preferred: false, number).Refusal;
    }

    private async Task<List<Nomination>> ActiveOfAsync(GameNightId nightId, PersonId host, CancellationToken ct) =>
        (await repo.GetNominationsAsync(nightId, ct)).Where(n => n.HostPersonId == host && !n.Withdrawn).ToList();

    /// <summary>A number in use takes that game off the night, so it is held to the rule for withdrawing one: not once voting has closed.</summary>
    private async Task<Refusal?> ReplacingRefusalAsync(GameNightId nightId, List<Nomination> hostsActive, int? number, bool isOrganiser, CancellationToken ct) =>
        number is not null && !isOrganiser && hostsActive.Any(n => n.Number == number) && await VotingHasClosedAsync(nightId, ct) ? VotingClosed : null;

    private static readonly Refusal NotAnOrganiser = Refuse.Forbidden("organisers-only", "Only organisers can nominate for someone else.");

    /// <summary>The refusals known before the game is looked at, in order (docs/specs/selection/behaviour.md): who may offer now, a place, then the number.</summary>
    private async Task<Refusal?> MayNominateAsync(GameNightId nightId, PersonId host, PersonId? actor, Channel channel, int? number, bool forMember, CancellationToken ct)
    {
        var (allowed, isOrganiser) = await MayActForAsync(host, actor, channel, ct);
        if (!allowed)
        {
            return Refuse.Forbidden("not-yours", "You can only nominate games for yourself.");
        }

        if ((await nights.GetAsync(nightId, ct))?.Status == GameNightStatusDto.Cancelled)
        {
            return SelectionContext.NightNotOpen;
        }

        var proxy = Recorded(isOrganiser, actor, host, channel) == Channel.Proxy;
        var chosen = await options.ChosenAsync(nightId, ct);
        var role = await membership.GetRoleAsync(host, ct);
        // A name-only member is a member with no account, and may host (decided 2026-12-09).
        var isMember = role is not null || await people.GetAsync(host, ct) is { Kind: PersonKindDto.NameOnly };
        var hostCall = await context.PhaseAsync(nightId, PhasePurpose.HostCall, ct);
        var mayHost = chosen.HostSelection.MayHost(
            new HostCandidate(isMember, role == RoleDto.Organiser, forMember || proxy || (hostCall is not null && hostCall.IsOpen(context.Now))), chosen.Club);
        if (mayHost is not null)
        {
            return mayHost;
        }

        // Hosting takes a place (FR-012), and hosts count towards the limit like everyone else (#113, FR-008): someone who
        // isn't coming can't offer a game to a full night, or while anyone waits. An organiser's sign-up is never refused.
        var noPlace = isOrganiser || channel is Channel.System or Channel.Import ? null : await places.NoPlaceForAsync(nightId, host, ct);
        return noPlace ?? HostCall.NumberRefusal(chosen.Club, number);
    }

    // An organiser acting for a member may do so at any time, so the host call need not be open (M21).
    private Task<Result<OfferedHostDto>> NominateCoreAsync(
        NominateRequest request, PersonId host, PersonId? actor, Channel channel, bool forMember, CancellationToken ct) =>
        repo.InTurnAsync(() => NominateInTurnAsync(request, host, actor, channel, forMember, ct), ct);

    private async Task<Result<OfferedHostDto>> NominateInTurnAsync(
        NominateRequest request, PersonId host, PersonId? actor, Channel channel, bool forMember, CancellationToken ct)
    {
        if (await MayNominateAsync(request.NightId, host, actor, channel, request.Number, forMember, ct) is { } refused)
        {
            return refused;
        }

        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        var recorded = Recorded(isOrganiser, actor, host, channel);
        var proxy = recorded == Channel.Proxy;
        var chosen = await options.ChosenAsync(request.NightId, ct);
        var found = await games.GetAsync(request.GameId, ct);
        if (found is null)
        {
            return Refuse.NotFound("game-not-found", "Look the game up first, then nominate it.");
        }

        // A club file's nominations are records of what happened, so none is left out.
        if (found.AddOn && channel != Channel.Import)
        {
            return Refuse.NotFound("game-not-found", "That's an expansion or accessory, so it can't be offered as a game. Offer the main game, then add the expansion to it.");
        }

        var game = Result<GameDto>.Ok(found);

        var hostsActive = await ActiveOfAsync(request.NightId, host, ct);
        if (await ReplacingRefusalAsync(request.NightId, hostsActive, request.Number, isOrganiser, ct) is { } late)
        {
            return late;
        }

        var replacing = request.Number is null ? null : hostsActive.FirstOrDefault(n => n.Number == request.Number);

        var nomination = HostCall.Nominate(chosen.GameOffering, chosen.Club, hostsActive, request.NightId, host, game.Value!.Id,
            new PlayerRange(game.Value.MinPlayers, game.Value.MaxPlayers), request.MinPlayers, request.MaxPlayers, request.Preferred, request.Number);
        if (!nomination.IsSuccess)
        {
            return nomination.Refusal!;
        }

        repo.AddNomination(nomination.Value!);
        if (replacing is not null)
        {
            repo.Outbox.Add(new NominationWithdrawn(request.NightId, replacing.GameId, host, actor, recorded) { OccurredAt = context.Now });
        }

        repo.Outbox.Add(new GamesOffered(request.NightId, game.Value.Id, host) { OccurredAt = context.Now });
        // GameNights signs the host up from this (FR-012; #120).
        repo.Outbox.Add(new HostNominated(request.NightId, host, isOrganiser || channel is Channel.System or Channel.Import) { OccurredAt = context.Now });
        // One audit row each: a proxy nomination is NominatedForMember, any other is Nominated (#54).
        repo.Outbox.Add(proxy
            ? new NominatedForMember(request.NightId, game.Value.Id, host, actor) { OccurredAt = context.Now }
            : new Nominated(request.NightId, game.Value.Id, host, actor, recorded) { OccurredAt = context.Now });

        // The withdrawal and the new nomination are one save (FR-019): both happen, or neither.
        await repo.SaveAsync(ct);
        return Result<OfferedHostDto>.Ok(nomination.Value!.ToHostDto() with { ReplacedNominationId = replacing?.Id });
    }

    private async Task<bool> VotingHasClosedAsync(GameNightId nightId, CancellationToken ct) =>
        await context.PhaseAsync(nightId, PhasePurpose.Voting, ct) is { } voting && voting.StateAt(context.Now) == PhaseState.Closed;

    private static readonly Refusal VotingClosed = Refuse.Conflict("voting-closed", "Voting has closed; ask an organiser to change the games.");

    public Task<Result<bool>> WithdrawAsync(GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, CancellationToken ct) =>
        repo.InTurnAsync(() => WithdrawInTurnAsync(nightId, nominationId, actor, channel, ct), ct);

    private async Task<Result<bool>> WithdrawInTurnAsync(GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, CancellationToken ct)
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

        // The app itself takes back the games of a host who got no place at any time (TakeBackUnplacedHostsGames, #113).
        if (!isOrganiser && channel != Channel.System && await VotingHasClosedAsync(nightId, ct))
        {
            return VotingClosed;
        }

        HostCall.Withdraw(nomination);
        repo.Outbox.Add(new NominationWithdrawn(nightId, nomination.GameId, nomination.HostPersonId, actor,
            Recorded(isOrganiser, actor, nomination.HostPersonId, channel)) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public Task<Result<bool>> MarkPreferredAsync(GameNightId nightId, Guid nominationId, PersonId host, PersonId? actor, Channel channel, CancellationToken ct) =>
        repo.InTurnAsync(() => MarkPreferredInTurnAsync(nightId, nominationId, host, actor, channel, ct), ct);

    private async Task<Result<bool>> MarkPreferredInTurnAsync(GameNightId nightId, Guid nominationId, PersonId host, PersonId? actor, Channel channel, CancellationToken ct)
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
    private Task<Result<OfferedHostDto>> Change(
        GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, string change,
        Func<IGameOfferingPolicy, Nomination, PlayerRange, Result<bool>> apply, CancellationToken ct, bool afterVoting = false) =>
        repo.InTurnAsync(() => ChangeInTurnAsync(nightId, nominationId, actor, channel, change, apply, afterVoting, ct), ct);

    private async Task<Result<OfferedHostDto>> ChangeInTurnAsync(
        GameNightId nightId, Guid nominationId, PersonId? actor, Channel channel, string change,
        Func<IGameOfferingPolicy, Nomination, PlayerRange, Result<bool>> apply, bool afterVoting, CancellationToken ct)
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

        if (!isOrganiser && !afterVoting && await VotingHasClosedAsync(nightId, ct))
        {
            return VotingClosed;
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

    private Task<Result<PhaseDto>> Change(GameNightId nightId, string kind, PersonId organiser, string change, Func<Phase, Refusal?> apply, CancellationToken ct) =>
        repo.InTurnAsync(() => ChangeInTurnAsync(nightId, kind, organiser, change, apply, ct), ct);

    private async Task<Result<PhaseDto>> ChangeInTurnAsync(GameNightId nightId, string kind, PersonId organiser, string change, Func<Phase, Refusal?> apply, CancellationToken ct)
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
        var open = phases.Where(p => p.IsOpen(context.Now)).ToHashSet();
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
        // #113: a phase is open that was not (opened, reopened, given more time after it closed, or opened by the one before it
        // closing): GameNights gives the free places to the first people waiting. Said once for the change. One open for the
        // first time is announced here too, so the minute worker has nothing left to say about it.
        var opened = phases.Where(p => p.IsOpen(context.Now) && !open.Contains(p)).ToList();
        foreach (var p in opened.Where(p => p.TakeOpenedAnnouncement()))
        {
            repo.Outbox.Add(new PhaseOpened(nightId, p.Kind, p.ClosesAt) { OccurredAt = context.Now });
        }

        if (opened.Count > 0)
        {
            repo.Outbox.Add(new PhaseOpenedOrReopened(nightId) { OccurredAt = context.Now });
        }

        await repo.SaveAsync(ct);
        return Result<PhaseDto>.Ok(phase.ToDto(context.Now, list));
    }
}
/// <summary>
/// Tables are published: the night's phases lock, so none can be reopened or changed (FR-010), and any phase still
/// open, or not yet opened, closes then. Each close is audited with PhaseChanged; no "voting closed" or "voting open"
/// message goes out, as the tables published message is the one people get. Publishing again changes nothing.
/// </summary>
public sealed class LockPhases(ISelectionRepository repo, NightPhaseList phaseList, TimeProvider? clock = null) : ILockPhases
{
    // Each in its turn: a phase an organiser changes at this moment is closed, and said to be, once.
    public Task LockAsync(GameNightId nightId, CancellationToken ct) => repo.InTurnAsync(() => LockInTurnAsync(nightId, ct), ct);

    public Task CloseForPublishedTablesAsync(GameNightId nightId, PersonId? actor, CancellationToken ct) =>
        repo.InTurnAsync(() => CloseInTurnAsync(nightId, actor, ct), ct);

    private async Task<bool> LockInTurnAsync(GameNightId nightId, CancellationToken ct)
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

        return true;
    }

    private async Task<bool> CloseInTurnAsync(GameNightId nightId, PersonId? actor, CancellationToken ct)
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

        return changed;
    }
}

public sealed class AdvanceDuePhases(ISelectionRepository repo, TimeProvider clock) : IAdvanceDuePhases
{
    // In its turn, so a phase an organiser opens at this moment is announced by one of the two.
    public Task<int> AdvanceAsync(CancellationToken ct) => repo.InTurnAsync(() => AdvanceInTurnAsync(ct), ct);

    private async Task<int> AdvanceInTurnAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var count = 0;
        var opened = new HashSet<GameNightId>();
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
                // #113: a phase opened on its schedule: GameNights gives the free places to the first people waiting. Once a night.
                if (a == PhaseAnnouncement.Opened && opened.Add(phase.GameNightId))
                {
                    repo.Outbox.Add(new PhaseOpenedOrReopened(phase.GameNightId) { OccurredAt = now });
                }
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
    ISelectionRepository repo, TimeProvider clock, NightSettingsSnapshot snapshots, NightPhaseList phaseList, PhaseMessageOwners messages, IGameNightQueries gameNights) : ISelectionQueries
{
    public Task<SelectionClubSettings> GetNightSettingsAsync(GameNightId night, CancellationToken ct) => snapshots.ForNightAsync(night, ct);

    public Task<IReadOnlySet<GameNightId>> GetNightsWithCompleteOwnPointsPerRankAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) => repo.GetNightsWithCompleteOwnPointsPerRankAsync(nights, ct);

    public async Task<string> GetClubSelectionModeAsync(CancellationToken ct) => phaseList.ModeForNight.ModeFor(await NightSettingsSnapshot.ClubModeAsync(repo, ct)).Name;

    public ISelectionMode SelectionModeOf(SelectionClubSettings nightSettings) => phaseList.ModeForNight.ModeFor(nightSettings.Mode);

    public async Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) => (await GetPhasesAsync([night], ct))[night];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PhaseDto>>> GetPhasesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct)
    {
        if (nights.Count == 0)
        {
            return new Dictionary<GameNightId, IReadOnlyList<PhaseDto>>();
        }

        var phases = (await repo.GetPhasesAsync(nights, ct)).ToLookup(p => p.GameNightId);
        var now = clock.GetUtcNow();
        return (await phaseList.ForNightsAsync(nights, ct)).ToDictionary(n => n.Key, n => (IReadOnlyList<PhaseDto>)
            NightPhaseList.InOrder(phases[n.Key], n.Value).Select(p => p.ToDto(now, n.Value)).ToList());
    }

    public Task<IReadOnlyList<ModePhase>> GetPhaseListAsync(GameNightId night, CancellationToken ct) => phaseList.ForNightAsync(night, ct);

    public async Task<IReadOnlyList<(string Phase, PhaseMessage Message)>> GetPhaseMessagesAsync(GameNightId? night, CancellationToken ct) =>
        messages.For(night is { } n ? await snapshots.ForNightAsync(n, ct) : await phaseList.ClubNowAsync(ct));

    public async Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct) => (await GetOfferedGamesAsync([night], ct))[night];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<OfferedGameDto>>> GetOfferedGamesAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        (await OnOfferAsync(nights, ct)).ToDictionary(n => n.Key, n => (IReadOnlyList<OfferedGameDto>)
            n.Value.GroupBy(x => x.GameId).Select(g => new OfferedGameDto(g.Key, g.Select(x => x.ToHostDto()).ToList())).ToList());

    public async Task<IReadOnlyList<PersonId>> GetHostsAsync(GameNightId night, CancellationToken ct) => (await GetHostsAsync([night], ct))[night];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<PersonId>>> GetHostsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        (await OnOfferAsync(nights, ct)).ToDictionary(n => n.Key, n => (IReadOnlyList<PersonId>)n.Value.Select(x => x.HostPersonId).Distinct().ToList());

    /// <summary>The nominations of each night that are not withdrawn; every night asked for is in the answer.</summary>
    private async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<Nomination>>> OnOfferAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct)
    {
        var found = (await repo.GetNominationsAsync(nights, ct)).Where(n => !n.Withdrawn).ToLookup(n => n.GameNightId);
        return nights.Distinct().ToDictionary(n => n, n => (IReadOnlyList<Nomination>)found[n].ToList());
    }

    public async Task<IReadOnlyList<RankedCount>> GetRankedCountsAsync(GameNightId night, CancellationToken ct)
    {
        var (nominations, ballots) = (await CountingAsync([night], ct))[night];
        return CountRanked(nominations.Where(n => !n.Withdrawn).Select(n => n.GameId).Distinct(), ballots.Select(b => b.Ranks).ToList());
    }

    /// <summary>How many of the ballots that count rank each game.</summary>
    internal static IReadOnlyList<RankedCount> CountRanked(IEnumerable<GameId> offered, IReadOnlyList<IReadOnlyList<GameId>> ranks) =>
        offered.Select(g => new RankedCount(g.Value, ranks.Count(r => r.Contains(g)))).ToList();

    public async Task<IReadOnlyList<PersonId>> GetPeopleWhoHaveChosenAsync(GameNightId night, CancellationToken ct) =>
        (await GetBallotsAsync(night, ct)).Where(b => b.HasChosen).Select(b => b.PersonId).ToList();

    public async Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct)
    {
        var nominations = await repo.GetNominationsAsync(night, ct);
        var withdrawals = await gameNights.GetWithdrawalsOnTheirWayAsync(night, ct);
        var cast = await repo.GetBallotAsync(night, person, ct) is { } own && !own.GoesWithWithdrawal(withdrawals) ? own : null;
        var theirs = nominations.Where(n => n.HostPersonId == person).ToList();
        if (cast is null && theirs.All(n => n.Withdrawn))
        {
            return null;
        }

        // The phases say whether a host's games stand in, and whether someone who isn't coming still counts (a night brought in).
        var coming = await gameNights.IsRegisteredAsync(night, person, ct);
        var ballot = cast is not null && coming
            ? cast
            : Counting(night, cast is null ? [] : [cast], theirs, coming ? [person] : [], await repo.GetPhasesAsync(night, ct), await phaseList.ForNightAsync(night, ct))
                is [var counted] ? counted : null;
        // A game its host withdrew leaves its own place empty, so the ballot read can be saved again as it is.
        return ballot?.ToDto(SelectionContext.Offered(nominations));
    }

    public async Task<RememberedMarksDto> GetRememberedMarksAsync(GameNightId night, PersonId person, CancellationToken ct)
    {
        var offered = SelectionContext.Offered(await repo.GetNominationsAsync(night, ct)).ToHashSet();
        var withdrawals = await gameNights.GetWithdrawalsOnTheirWayAsync(night, ct);
        var ballot = await repo.GetBallotAsync(night, person, ct) is { } stored && !stored.GoesWithWithdrawal(withdrawals) ? stored : null;
        var (ok, no) = RememberedMark.Offered(await repo.GetRememberedMarksAsync(person, ct), offered, ballot?.Ranks ?? [], ballot?.Ok ?? [], ballot?.No ?? []);
        // Never offered to someone on any game (FR-021): an OK would replace it. What is remembered is not changed.
        return new RememberedMarksDto(ballot is { AnyGame: true } ? [] : ok, no);
    }

    /// <summary>Every ballot that counts, hosts' defaults included (FR-016a), of the people coming (FR-022).</summary>
    public async Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) => (await GetBallotsAsync([night], ct))[night];

    public async Task<IReadOnlyDictionary<GameNightId, IReadOnlyList<BallotDto>>> GetBallotsAsync(IReadOnlyCollection<GameNightId> nights, CancellationToken ct) =>
        (await CountingAsync(nights, ct)).ToDictionary(n => n.Key, n => (IReadOnlyList<BallotDto>)n.Value.Ballots.Select(b => b.ToDto()).ToList());

    /// <summary>
    /// The one place the ballots that count are worked out, for every reader, with one query for each kind of data however many
    /// nights are asked for; each night's nominations, withdrawn ones included, come with them. Who is coming is asked of
    /// GameNights now, so a withdrawal counts at once, before its event has reached <see cref="RemoveChoicesOnWithdrawal"/>, and
    /// what went with it stays gone for someone who has come back.
    /// </summary>
    private async Task<IReadOnlyDictionary<GameNightId, (IReadOnlyList<Nomination> Nominations, IReadOnlyList<Ballot> Ballots)>> CountingAsync(
        IReadOnlyCollection<GameNightId> wanted, CancellationToken ct)
    {
        if (wanted.Count == 0)
        {
            return new Dictionary<GameNightId, (IReadOnlyList<Nomination>, IReadOnlyList<Ballot>)>();
        }

        var nominations = (await repo.GetNominationsAsync(wanted, ct)).ToLookup(n => n.GameNightId);
        var withdrawals = await gameNights.GetWithdrawalsOnTheirWayAsync(wanted, ct);
        var ballots = (await repo.GetBallotsAsync(wanted, ct)).ToLookup(b => b.GameNightId);
        var coming = await gameNights.GetRegistrationsAsync(wanted, ct);
        var phases = (await repo.GetPhasesAsync(wanted, ct)).ToLookup(p => p.GameNightId);
        return (await phaseList.ForNightsAsync(wanted, ct)).ToDictionary(n => n.Key, n =>
        {
            var night = n.Key;
            var offers = nominations[night].ToList();
            return ((IReadOnlyList<Nomination>)offers, Counting(
                night, ballots[night].Where(b => !b.GoesWithWithdrawal(withdrawals[night])).ToList(), offers,
                coming[night].Select(r => r.PersonId).ToHashSet(), phases[night], n.Value));
        });
    }

    private static IReadOnlyList<Ballot> Counting(
        GameNightId night, IReadOnlyList<Ballot> cast, IReadOnlyList<Nomination> nominations, HashSet<PersonId> coming, IEnumerable<Phase> phases,
        IReadOnlyList<ModePhase> list) =>
        Ballot.WithHostDefaults(
            night, cast, nominations.Where(x => !x.Withdrawn).Select(x => (x.HostPersonId, x.GameId, x.Preferred, x.Number)),
            coming, phases, ModePhase.WithPurpose(list, PhasePurpose.Voting));
}

/// <summary>
/// A past night's nominations and ballots, written straight as they stood (the club import): no phase, policy or
/// notification is involved, and nothing already there changes. Each host's first game is their preferred one unless
/// they already have one.
/// </summary>
public sealed class RecordPastSelection(ISelectionRepository repo, SelectionContext context) : IRecordPastSelection
{
    public Task<Result<PastSelectionOutcome>> RecordAsync(
        GameNightId night, IReadOnlyList<PastNomination> nominations, IReadOnlyList<PastBallot> ballots, PersonId organiser, bool dry, CancellationToken ct) =>
        repo.InTurnAsync(() => RecordInTurnAsync(night, nominations, ballots, organiser, dry, ct), ct);

    private async Task<Result<PastSelectionOutcome>> RecordInTurnAsync(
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

                var theirs = all.Where(n => n.HostPersonId == host.Key).ToList();
                var number = p.Number is { } n and > 0 && theirs.All(t => t.Number != n) ? n : HostCall.LowestFreeNumber(theirs);
                var nomination = Nomination.Create(night, host.Key, p.GameId, number, p.MinPlayers, p.MaxPlayers, host.Key);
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

            var ballot = Ballot.Record(night, b.Voter, b.Top, b.Happy, offered, context.Now, b.AnyGame, b.PreferredComplexity);
            if (ballot.Ranks.Count + ballot.Ok.Count == 0 && !ballot.AnyGame)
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
public sealed class RepointMergedSelection(ISelectionRepository repo, IMergeRecords<Ballot> records, TimeProvider clock, IGameNightQueries nights) : IDomainEventHandler<PeopleMerged>
{
    public Task HandleAsync(PeopleMerged e, CancellationToken cancellationToken) => repo.InTurnAsync(() => MergeAsync(e, cancellationToken), cancellationToken);

    private async Task<bool> MergeAsync(PeopleMerged e, CancellationToken cancellationToken)
    {
        // Choices that go with a withdrawal still on its way go now: they would no longer be under the name it is about (FR-022).
        var mine = new List<Ballot>();
        var theirs = new Dictionary<GameNightId, Ballot>();
        foreach (var b in (await repo.GetBallotsOfAsync(e.From, cancellationToken)).Concat(await repo.GetBallotsOfAsync(e.To, cancellationToken)).ToList())
        {
            var withdrawals = await nights.GetWithdrawalsOnTheirWayAsync(b.GameNightId, cancellationToken);
            if (b.GoesWithWithdrawal(withdrawals))
            {
                RemoveChoicesOnWithdrawal.Remove(repo, b, withdrawals[b.PersonId]);
            }
            else if (b.PersonId == e.From)
            {
                mine.Add(b);
            }
            else
            {
                theirs[b.GameNightId] = b;
            }
        }

        var moved = new List<Guid>();
        var lost = new List<BallotSnapshot>();
        foreach (var b in mine)
        {
            var snapshot = b.Snapshot();
            if (b.MergeInto(e.To, theirs.GetValueOrDefault(b.GameNightId)))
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
        foreach (var n in (await repo.GetNominationsOfAsync(e.From, cancellationToken)).OrderBy(n => n.Number))
        {
            nominations.Add(new NominationPeople(n.Id, n.HostPersonId.Value, n.CopyOwnerPersonId.Value, n.Number));
            HostCall.Repoint(n, e.From, e.To, await repo.GetNominationsAsync(n.GameNightId, cancellationToken));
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
        return true;
    }
}

/// <summary>An organiser undid a claim: ballots and nominations go back to the name-only member, clashing ballots included.</summary>
public sealed class UndoMergedSelection(ISelectionRepository repo, IMergeRecords<Ballot> records, TimeProvider clock) : IDomainEventHandler<NameClaimUndone>
{
    public Task HandleAsync(NameClaimUndone e, CancellationToken cancellationToken) => repo.InTurnAsync(() => UndoAsync(e, cancellationToken), cancellationToken);

    private async Task<bool> UndoAsync(NameClaimUndone e, CancellationToken cancellationToken)
    {
        if (await records.FindAsync(e.NameOnly, e.Account, cancellationToken) is not { } record
            || JsonSerializer.Deserialize<MergedSelection>(record.Payload, MergeJson.Options) is not { } kept)
        {
            return false;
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
                HostCall.GiveBack(nomination, new PersonId(n.Host), new PersonId(n.CopyOwner), n.Number, await repo.GetNominationsAsync(nomination.GameNightId, cancellationToken));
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
        return true;
    }
}

/// <summary>A nomination's people and number as they were before a merge; no number in a record from before there were any.</summary>
public sealed record NominationPeople(Guid Id, Guid Host, Guid CopyOwner, int? Number = null);

/// <summary>What a merge did in Selection: ballots moved, ballots that lost a clash (kept whole), nominations repointed, and remembered marks moved or lost (kept whole).</summary>
public sealed record MergedSelection(IReadOnlyList<Guid> MovedBallots, IReadOnlyList<BallotSnapshot> LostBallots, IReadOnlyList<NominationPeople> Nominations,
    IReadOnlyList<Guid>? MovedMarks = null, IReadOnlyList<RememberedMarkSnapshot>? LostMarks = null);
