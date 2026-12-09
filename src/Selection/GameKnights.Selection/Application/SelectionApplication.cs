using System.Text.Json;
using GameKnights.GameNights.Contracts;
using GameKnights.Library.Contracts;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.Selection.Domain.Nominations;
using GameKnights.Selection.Domain.Phases;
using GameKnights.Selection.Domain.Votes;
using GameKnights.Selection.Domain.VoteScoring;
using GameKnights.SharedKernel.Options;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;

namespace GameKnights.Selection.Application;

/// <summary>A game that runs, as Selection stores it.</summary>
public sealed class ChosenGame
{
    public long Id { get; set; }
    public GameNightId GameNightId { get; set; }
    public GameId GameId { get; set; }
    public PersonId Host { get; set; }
    public int MinPlayers { get; set; }
    public int MaxPlayers { get; set; }
    public int Order { get; set; }
}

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
    /// <summary>Nominations the person hosts or brings a copy for, on every game night.</summary>
    Task<IReadOnlyList<Nomination>> GetNominationsOfAsync(PersonId person, CancellationToken ct);
    void AddBallot(Ballot ballot);
    Task<IReadOnlyList<ChosenGame>> GetChosenAsync(GameNightId night, CancellationToken ct);
    void ReplaceChosen(GameNightId night, IReadOnlyList<ChosenGame> games);
    IOutbox Outbox { get; }
    Task SaveAsync(CancellationToken ct);
}

internal static class SelectionMap
{
    public static PhaseKindDto ToDto(this PhaseKind k) => k == PhaseKind.Voting ? PhaseKindDto.Voting : PhaseKindDto.HostCall;

    public static PhaseKind ToDomain(this PhaseKindDto k) => k == PhaseKindDto.Voting ? PhaseKind.Voting : PhaseKind.HostCall;

    public static PhaseDto ToDto(this Phase p, DateTimeOffset now) =>
        new(p.Kind.ToDto(), p.OpensAt, p.ClosesAt, (PhaseStateDto)(int)p.StateAt(now), p.Locked);

    public static BallotDto ToDto(this Ballot b) => new(b.PersonId, b.Ranks, b.Ok, b.No, b.Channel, b.IsProxy, b.UpdatedAt);

    public static OfferedHostDto ToHostDto(this Nomination n) => new(n.Id, n.HostPersonId, n.Preferred, n.MinPlayers, n.MaxPlayers,
        n.Expansions.Select(e => new ExpansionDto(e.BggId, e.Name, e.MaxPlayers)).ToList());

    public static RunningGameDto ToDto(this ChosenGame c) => new(c.GameId, c.Host, c.MinPlayers, c.MaxPlayers);
}

/// <summary>The options the club's settings choose for each Selection slot (a snapshot per night is T101).</summary>
public sealed record ChosenSelectionOptions(
    SelectionClubSettings Club,
    IHostSelectionPolicy HostSelection,
    IGameOfferingPolicy GameOffering,
    IParticipantChoicePolicy ParticipantChoice,
    IVoteScoringPolicy VoteScoring);

/// <summary>
/// Resolves the option for each slot by the name the club's settings give, through each slot's
/// registry. Selection never names or creates an option itself.
/// </summary>
public sealed class SelectionOptions(
    IMembershipQueries membership,
    OptionRegistry<ISelectionMode> modes,
    OptionRegistry<IHostSelectionPolicy> hostSelection,
    OptionRegistry<IGameOfferingPolicy> gameOffering,
    OptionRegistry<IParticipantChoicePolicy> participantChoice,
    OptionRegistry<IVoteScoringPolicy> voteScoring)
{
    public async Task<ChosenSelectionOptions> ChosenAsync(CancellationToken ct)
    {
        var club = ToSelection(await membership.GetClubSettingsAsync(ct));
        var stages = modes.Get(club.Mode).Stages(club);
        return new ChosenSelectionOptions(
            club,
            hostSelection.Get(stages.HostSelection),
            gameOffering.Get(stages.GameOffering),
            participantChoice.Get(stages.ParticipantChoice),
            voteScoring.Get(stages.VoteScoring));
    }

    /// <summary>The club's settings as Selection's options read them.</summary>
    public static SelectionClubSettings ToSelection(ClubSettingsDto s) => new(
        s.SelectionMode,
        s.ScoringMethod == ScoringMethodDto.Stv ? "Stv" : "Borda",
        s.MaxNominationsPerHost,
        s.MaxRanks,
        s.Borda.First,
        s.Borda.Second,
        s.Borda.Third,
        s.Borda.Ok);
}

/// <summary>Shared look-ups used by several Selection use cases.</summary>
public sealed class SelectionContext(ISelectionRepository repo, IMembershipQueries membership, TimeProvider clock)
{
    public DateTimeOffset Now => clock.GetUtcNow();

    public async Task<bool> IsOrganiserAsync(PersonId? person, CancellationToken ct) =>
        person is { } p && await membership.GetRoleAsync(p, ct) == RoleDto.Organiser;

    public async Task<Phase?> PhaseAsync(GameNightId night, PhaseKind kind, CancellationToken ct) =>
        (await repo.GetPhasesAsync(night, ct)).FirstOrDefault(p => p.Kind == kind);

    public static IReadOnlySet<GameId> Offered(IEnumerable<Nomination> nominations) =>
        nominations.Where(n => !n.Withdrawn).Select(n => n.GameId).ToHashSet();
}

/// <summary>
/// When a game night opens, set up its phases from the times it was opened with (FR-009). Nothing is
/// scheduled in code: a phase with no time closes when the organiser closes it, and the phase after it
/// opens then. The host call opens at once unless the schedule says when.
/// </summary>
public sealed class SetUpPhases(ISelectionRepository repo) : IDomainEventHandler<GameNightOpened>
{
    public async Task HandleAsync(GameNightOpened e, CancellationToken cancellationToken)
    {
        if ((await repo.GetPhasesAsync(e.GameNightId, cancellationToken)).Count > 0)
        {
            return;
        }

        PhaseTimesDto? Times(string phase) => e.Phases?.FirstOrDefault(p => p.Phase == phase);
        var hostCall = Times(nameof(PhaseKind.HostCall));
        var voting = Times(nameof(PhaseKind.Voting));
        var hostOpens = hostCall?.OpensAt ?? e.OccurredAt;
        repo.AddPhase(Phase.Create(e.GameNightId, PhaseKind.HostCall, hostOpens, hostCall?.ClosesAt));
        // Voting opens at its own time, else when the host call closes: at its scheduled close, or by hand.
        repo.AddPhase(Phase.Create(e.GameNightId, PhaseKind.Voting, voting?.OpensAt ?? hostCall?.ClosesAt, voting?.ClosesAt));
        await repo.SaveAsync(cancellationToken);
    }
}
public sealed class RankOfferedGames(
    ISelectionRepository repo, SelectionContext context, IPeopleQueries people, IGameNightQueries nights, SelectionOptions options)
    : IRankOfferedGames
{
    public async Task<Result<BallotDto>> CastAsync(
        GameNightId nightId, PersonId person, IReadOnlyList<GameId> ranks, IReadOnlyList<GameId> ok, IReadOnlyList<GameId> no,
        PersonId? actor, Channel channel, CancellationToken ct)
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

            var voting = await context.PhaseAsync(nightId, PhaseKind.Voting, ct);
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

        var chosen = await options.ChosenAsync(ct);
        var offered = SelectionContext.Offered(await repo.GetNominationsAsync(nightId, ct));
        var ballot = await repo.GetBallotAsync(nightId, person, ct);
        var isNew = ballot is null;
        ballot ??= Ballot.Start(nightId, person);
        var isProxy = isOrganiser && actor != person;
        var effectiveChannel = isProxy ? Channel.Proxy : channel;
        var refused = ballot.Cast(chosen.ParticipantChoice, chosen.Club, ranks, ok, no, offered, effectiveChannel, isProxy, context.Now);
        if (refused is not null)
        {
            return refused;
        }

        if (isNew)
        {
            repo.AddBallot(ballot);
        }

        repo.Outbox.Add(new VotesChanged(nightId, person, actor, effectiveChannel,
            JsonSerializer.Serialize(new { ranks = ballot.Ranks, ok = ballot.Ok, no = ballot.No })) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<BallotDto>.Ok(ballot.ToDto());
    }
}

public sealed class Nominate(
    ISelectionRepository repo, SelectionContext context, IGameQueries games, IMembershipQueries membership, IPeopleQueries people, SelectionOptions options)
    : INominate
{
    public async Task<Result<OfferedHostDto>> NominateAsync(NominateRequest request, PersonId host, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var role = await membership.GetRoleAsync(host, ct);
        // A name-only member is a member with no account, and may host (decided 2026-12-09).
        var isMember = role is not null || await people.GetAsync(host, ct) is { Kind: PersonKindDto.NameOnly };
        var hostCall = await context.PhaseAsync(request.NightId, PhaseKind.HostCall, ct);
        var mayHost = chosen.HostSelection.MayHost(
            new HostCandidate(isMember, role == RoleDto.Organiser, hostCall is not null && hostCall.IsOpen(context.Now)), chosen.Club);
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
        await repo.SaveAsync(ct);
        return Result<OfferedHostDto>.Ok(nomination.Value!.ToHostDto());
    }

    public async Task<Result<bool>> WithdrawAsync(GameNightId nightId, Guid nominationId, PersonId actor, CancellationToken ct)
    {
        var all = await repo.GetNominationsAsync(nightId, ct);
        var nomination = all.FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        if (nomination.HostPersonId != actor && !isOrganiser)
        {
            return Refuse.Forbidden("not-yours", "You can only withdraw your own nominations.");
        }

        var voting = await context.PhaseAsync(nightId, PhaseKind.Voting, ct);
        if (!isOrganiser && voting is not null && voting.StateAt(context.Now) == PhaseState.Closed)
        {
            return Refuse.Conflict("voting-closed", "Voting has closed; ask an organiser to change the games.");
        }

        HostCall.Withdraw(nomination, all.Where(n => n.HostPersonId == nomination.HostPersonId && !n.Withdrawn).ToList());
        repo.Outbox.Add(new NominationWithdrawn(nightId, nomination.GameId, nomination.HostPersonId, actor) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public async Task<Result<bool>> MarkPreferredAsync(GameNightId nightId, Guid nominationId, PersonId host, CancellationToken ct)
    {
        var all = await repo.GetNominationsAsync(nightId, ct);
        var nomination = all.FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn && n.HostPersonId == host);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        HostCall.MarkPreferred(nomination, all.Where(n => n.HostPersonId == host && !n.Withdrawn).ToList());
        await repo.SaveAsync(ct);
        return Result<bool>.Ok(true);
    }

    public Task<Result<OfferedHostDto>> SetPlayersAsync(GameNightId nightId, Guid nominationId, int minPlayers, int maxPlayers, PersonId actor, CancellationToken ct) =>
        Change(nightId, nominationId, actor, $"players {minPlayers}-{maxPlayers}", (offering, n, bgg) => HostCall.SetPlayers(offering, n, bgg, minPlayers, maxPlayers), ct);

    public Task<Result<OfferedHostDto>> AddExpansionAsync(GameNightId nightId, Guid nominationId, ExpansionDto expansion, PersonId actor, CancellationToken ct) =>
        Change(nightId, nominationId, actor, $"+{expansion.Name}",
            (offering, n, _) => HostCall.AddExpansion(offering, n, new NominationExpansion(expansion.BggId, expansion.Name, expansion.MaxPlayers)), ct);

    public Task<Result<OfferedHostDto>> RemoveExpansionAsync(GameNightId nightId, Guid nominationId, string name, PersonId actor, CancellationToken ct) =>
        Change(nightId, nominationId, actor, $"-{name}", (offering, n, bgg) => HostCall.RemoveExpansion(offering, n, bgg, name), ct);

    // The host, or an organiser, until voting closes (organisers any time), as for withdrawing.
    private async Task<Result<OfferedHostDto>> Change(
        GameNightId nightId, Guid nominationId, PersonId actor, string change, Func<IGameOfferingPolicy, Nomination, PlayerRange, Result<bool>> apply, CancellationToken ct)
    {
        var nomination = (await repo.GetNominationsAsync(nightId, ct)).FirstOrDefault(n => n.Id == nominationId && !n.Withdrawn);
        if (nomination is null)
        {
            return Refuse.NotFound("nomination-not-found", "That nomination doesn't exist.");
        }

        var isOrganiser = await context.IsOrganiserAsync(actor, ct);
        if (nomination.HostPersonId != actor && !isOrganiser)
        {
            return Refuse.Forbidden("not-yours", "You can only change your own nominations.");
        }

        var voting = await context.PhaseAsync(nightId, PhaseKind.Voting, ct);
        if (!isOrganiser && voting is not null && voting.StateAt(context.Now) == PhaseState.Closed)
        {
            return Refuse.Conflict("voting-closed", "Voting has closed; ask an organiser to change the games.");
        }

        var game = await games.GetAsync(nomination.GameId, ct);
        if (game is null)
        {
            return Refuse.NotFound("game-not-found", "That game isn't known any more.");
        }

        var offering = (await options.ChosenAsync(ct)).GameOffering;
        var done = apply(offering, nomination, new PlayerRange(game.MinPlayers, game.MaxPlayers));
        if (!done.IsSuccess)
        {
            return done.Refusal!;
        }

        repo.Outbox.Add(new NominationChanged(nightId, nomination.GameId, nomination.HostPersonId, actor, change) { OccurredAt = context.Now });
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
    public Task<Result<PhaseDto>> CloseAsync(GameNightId nightId, PhaseKindDto kind, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Closed", p => p.CloseNow(context.Now), ct);

    public Task<Result<PhaseDto>> ExtendAsync(GameNightId nightId, PhaseKindDto kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Extended", p => p.Extend(context.Now, until), ct);

    public Task<Result<PhaseDto>> ReopenAsync(GameNightId nightId, PhaseKindDto kind, DateTimeOffset? until, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Reopened", p => p.Reopen(context.Now, until), ct);

    public Task<Result<PhaseDto>> OpenAsync(GameNightId nightId, PhaseKindDto kind, PersonId organiser, CancellationToken ct) =>
        Change(nightId, kind, organiser, "Opened", p => p.OpenNow(context.Now), ct);

    private async Task<Result<PhaseDto>> Change(GameNightId nightId, PhaseKindDto kind, PersonId organiser, string change, Func<Phase, Refusal?> apply, CancellationToken ct)
    {
        if (!await context.IsOrganiserAsync(organiser, ct))
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can change phases.");
        }

        var phases = await repo.GetPhasesAsync(nightId, ct);
        var phase = phases.FirstOrDefault(p => p.Kind == kind.ToDomain());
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
        var next = phases.Where(p => p.Kind > phase.Kind).OrderBy(p => p.Kind).FirstOrDefault();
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

        repo.Outbox.Add(new PhaseChanged(nightId, kind, change, phase.ClosesAt, organiser) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<PhaseDto>.Ok(phase.ToDto(context.Now));
    }
}
public sealed class AdvanceDuePhases(ISelectionRepository repo, TimeProvider clock) : IAdvanceDuePhases
{
    public static TimeSpan ClosingSoonWindow { get; set; } = TimeSpan.FromHours(3);

    public async Task<int> AdvanceAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var count = 0;
        foreach (var phase in await repo.GetUnsettledPhasesAsync(ct))
        {
            foreach (var a in phase.TakeDueAnnouncements(now, ClosingSoonWindow))
            {
                IDomainEvent e = a switch
                {
                    PhaseAnnouncement.Opened => new PhaseOpened(phase.GameNightId, phase.Kind.ToDto(), phase.ClosesAt) { OccurredAt = now },
                    PhaseAnnouncement.ClosingSoon => new PhaseClosingSoon(phase.GameNightId, phase.Kind.ToDto(), phase.ClosesAt!.Value) { OccurredAt = now },
                    _ => new PhaseClosed(phase.GameNightId, phase.Kind.ToDto()) { OccurredAt = now },
                };
                repo.Outbox.Add(e);
                count++;
            }
        }

        await repo.SaveAsync(ct);
        return count;
    }
}

/// <summary>Builds the scoring inputs once, for the score sheet and the games that run.</summary>
public sealed class Scorer(ISelectionRepository repo, SelectionOptions options)
{
    public async Task<(ScoreSheet Sheet, IReadOnlyList<Nomination> Nominations, int Tables)> ScoreAsync(GameNightId night, int tables, CancellationToken ct)
    {
        var chosen = await options.ChosenAsync(ct);
        var nominations = (await repo.GetNominationsAsync(night, ct)).Where(n => !n.Withdrawn).ToList();
        var offered = SelectionContext.Offered(nominations);
        var games = nominations.GroupBy(n => n.GameId)
            .Select(g => new ScoringGame(g.Key, g.Min(n => n.MinPlayers)))
            .ToList();
        var ballots = (await repo.GetBallotsAsync(night, ct))
            .Select(b => new ScoringBallot(b.PersonId, b.EffectiveRanks(offered), b.EffectiveOk(offered)))
            .ToList();
        return (chosen.VoteScoring.Score(games, ballots, new VoteScoringContext(tables, chosen.Club)), nominations, tables);
    }
}

public sealed class ChooseGamesThatRun(ISelectionRepository repo, SelectionContext context, Scorer scorer, IGameNightQueries nights) : IChooseGamesThatRun
{
    public async Task<Result<IReadOnlyList<RunningGameDto>>> ChooseAsync(GameNightId nightId, PersonId organiser, CancellationToken ct)
    {
        if (!await context.IsOrganiserAsync(organiser, ct))
        {
            return Refuse.Forbidden("organisers-only", "Only organisers can decide the games that run.");
        }

        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        var (sheet, nominations, tables) = await scorer.ScoreAsync(nightId, night.Tables, ct);
        var offers = nominations.Select(n => new HostOffer(n.HostPersonId, n.GameId, n.MinPlayers, n.MaxPlayers, n.Preferred)).ToList();
        var running = GamesThatRunRule.Choose(sheet, offers, tables);
        repo.ReplaceChosen(nightId, running.Select((r, i) => new ChosenGame
        {
            GameNightId = nightId, GameId = r.GameId, Host = r.Host, MinPlayers = r.MinPlayers, MaxPlayers = r.MaxPlayers, Order = i,
        }).ToList());
        var dto = running.Select(r => new RunningGameDto(r.GameId, r.Host, r.MinPlayers, r.MaxPlayers)).ToList();
        repo.Outbox.Add(new GamesChosen(nightId, dto, organiser) { OccurredAt = context.Now });
        await repo.SaveAsync(ct);
        return Result<IReadOnlyList<RunningGameDto>>.Ok(dto);
    }
}

public sealed class SelectionQueries(ISelectionRepository repo, Scorer scorer, IGameNightQueries nights, TimeProvider clock) : ISelectionQueries
{
    public async Task<IReadOnlyList<PhaseDto>> GetPhasesAsync(GameNightId night, CancellationToken ct) =>
        (await repo.GetPhasesAsync(night, ct)).OrderBy(p => p.Kind).Select(p => p.ToDto(clock.GetUtcNow())).ToList();

    public async Task<IReadOnlyList<OfferedGameDto>> GetOfferedGamesAsync(GameNightId night, CancellationToken ct)
    {
        var nominations = (await repo.GetNominationsAsync(night, ct)).Where(n => !n.Withdrawn).ToList();
        var offered = SelectionContext.Offered(nominations);
        var ballots = await repo.GetBallotsAsync(night, ct);
        return nominations.GroupBy(n => n.GameId)
            .Select(g => new OfferedGameDto(
                g.Key,
                g.Select(n => n.ToHostDto()).ToList(),
                ballots.Count(b => b.EffectiveRanks(offered).Contains(g.Key))))
            .ToList();
    }

    public async Task<BallotDto?> GetBallotAsync(GameNightId night, PersonId person, CancellationToken ct) =>
        (await repo.GetBallotAsync(night, person, ct))?.ToDto();

    public async Task<IReadOnlyList<BallotDto>> GetBallotsAsync(GameNightId night, CancellationToken ct) =>
        (await repo.GetBallotsAsync(night, ct)).Select(b => b.ToDto()).ToList();

    public async Task<ScoreSheetDto> GetScoreSheetAsync(GameNightId night, CancellationToken ct)
    {
        var tables = (await nights.GetAsync(night, ct))?.Tables ?? int.MaxValue;
        var (sheet, _, _) = await scorer.ScoreAsync(night, tables, ct);
        return new ScoreSheetDto(sheet.Method, sheet.Games.Select(g => new GameScoreDto(g.GameId, g.Score, g.Supporters, g.Elected, g.ElectedInRound)).ToList());
    }

    public async Task<IReadOnlyList<RunningGameDto>> GetGamesThatRunAsync(GameNightId night, CancellationToken ct) =>
        (await repo.GetChosenAsync(night, ct)).OrderBy(c => c.Order).Select(c => c.ToDto()).ToList();
}

/// <summary>Repoint a merged member's ballots and nominations, on every game night, to their account.</summary>
public sealed class RepointMergedSelection(ISelectionRepository repo) : IDomainEventHandler<PeopleMerged>
{
    public async Task HandleAsync(PeopleMerged e, CancellationToken cancellationToken)
    {
        foreach (var b in await repo.GetBallotsOfAsync(e.From, cancellationToken))
        {
            if (b.MergeInto(e.To, await repo.GetBallotAsync(b.GameNightId, e.To, cancellationToken)))
            {
                repo.RemoveBallot(b);
            }
        }

        foreach (var n in await repo.GetNominationsOfAsync(e.From, cancellationToken))
        {
            HostCall.Repoint(n, e.From, e.To);
        }

        await repo.SaveAsync(cancellationToken);
    }
}
