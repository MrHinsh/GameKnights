using GameKnights.GameNights.Contracts;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.GameNights.Application;

/// <summary>
/// Series, one-off nights, skip, cancel and move (FR-008 to FR-010).
/// Organisers only; every change is audited through its event.
/// </summary>
public sealed class ScheduleNights(
    IGameNightRepository nights, IMembershipQueries membership, IOpenNextNights openNext, TimeProvider clock, IOfferedNightStrategies? offered = null,
    INightPhaseState? phases = null)
    : IScheduleNights
{
    private DateTimeOffset Now => clock.GetUtcNow();

    public async Task<Result<IReadOnlyList<GameNightSeriesDto>>> ListSeriesAsync(PersonId organiser, CancellationToken ct)
    {
        if (await NotOrganiserAsync(organiser, ct) is { } refused)
        {
            return refused;
        }

        var today = await TodayAsync(ct);
        var next = await nights.GetNextOpenNightDatesAsync(today, ct);
        return Result<IReadOnlyList<GameNightSeriesDto>>.Ok(
            (await nights.GetSeriesAsync(ct)).OrderBy(s => s.Ended).ThenBy(s => s.Name).Select(s => ToDto(s, today, next)).ToList());
    }

    public async Task<Result<GameNightSeriesDto>> CreateSeriesAsync(SeriesRequest request, PersonId organiser, CancellationToken ct)
    {
        if (await NotOrganiserAsync(organiser, ct) is { } refused)
        {
            return refused;
        }

        if (GameNightSeries.Problem(request, await PhasesOfAsync(request, ct)) is { } problem)
        {
            return Refuse.Invalid("series-invalid", problem);
        }

        var chosen = Strategies(request.SelectionMode, request.TableBuilding);
        if (chosen.Refusal is { } unavailable)
        {
            return unavailable;
        }

        var series = GameNightSeries.Create(request);
        series.UseStrategies(chosen.Mode, chosen.TableBuilding);
        nights.AddSeries(series);
        nights.Outbox.Add(new SeriesChanged(series.Id, "Created", series.RRule, organiser) { OccurredAt = Now });
        await nights.SaveAsync(ct);
        // The series' next night opens straight away (FR-009).
        await openNext.OpenDueAsync(ct);
        return Result<GameNightSeriesDto>.Ok(await ToDtoAsync(series, await TodayAsync(ct), ct));
    }

    /// <summary>The phases the series' schedule may name: its own mode's, else the club's; null when it has no schedule to check or no host answers.</summary>
    private async Task<IReadOnlyList<string>?> PhasesOfAsync(SeriesRequest request, CancellationToken ct) =>
        offered is null || request.PhaseSchedule is not { Count: > 0 } ? null : await offered.PhasesOfAsync(request.SelectionMode, ct);

    public Task<Result<GameNightSeriesDto>> EditSeriesAsync(Guid seriesId, SeriesRequest request, PersonId organiser, CancellationToken ct) =>
        ChangeSeriesAsync(seriesId, organiser, "Edited", async s =>
        {
            if (GameNightSeries.Problem(request, await PhasesOfAsync(request, ct)) is { } problem)
            {
                return Refuse.Invalid("series-invalid", problem);
            }

            var chosen = Strategies(request.SelectionMode, request.TableBuilding);
            if (chosen.Refusal is { } unavailable)
            {
                return unavailable;
            }

            s.Edit(request);
            s.UseStrategies(chosen.Mode, chosen.TableBuilding);
            return null;
        }, ct);

    // One turn: whether anyone has joined a night is read as it is when the night is cancelled.
    public Task<Result<GameNightSeriesDto>> EndSeriesAsync(Guid seriesId, PersonId organiser, CancellationToken ct) =>
        nights.InTurnAsync(() => EndSeriesInTurnAsync(seriesId, organiser, ct), ct);

    private async Task<Result<GameNightSeriesDto>> EndSeriesInTurnAsync(Guid seriesId, PersonId organiser, CancellationToken ct)
    {
        var result = await ChangeSeriesAsync(seriesId, organiser, "Ended", s =>
        {
            s.End();
            return Task.FromResult<Refusal?>(null);
        }, ct);
        if (!result.IsSuccess)
        {
            return result;
        }

        // Its nights already created after today are cancelled when nobody has signed up or is waiting for a place; a night
        // with either is kept, so nothing anyone did is lost (NM-38). The organiser can cancel those by hand.
        var today = await TodayAsync(ct);
        var cancelled = false;
        foreach (var night in (await nights.GetOfSeriesAsync(seriesId, ct)).Where(n => n.Date > today && n.Status == GameNightStatus.Open && !n.Active.Any() && n.WaitingList.Count == 0))
        {
            night.Cancel();
            nights.Outbox.Add(new GameNightCancelled(night.Id, organiser) { OccurredAt = Now });
            cancelled = true;
        }

        if (!cancelled)
        {
            return result;
        }

        await nights.SaveAsync(ct);
        var series = await nights.GetSeriesAsync(seriesId, ct);
        return Result<GameNightSeriesDto>.Ok(await ToDtoAsync(series!, today, ct));
    }

    public async Task<Result<GameNightSeriesDto>> SkipAsync(Guid seriesId, DateOnly date, string? reason, PersonId organiser, CancellationToken ct)
    {
        var result = await ChangeSeriesAsync(seriesId, organiser, "Skipped", s =>
            Task.FromResult(s.Occurs(date) ? null : Refuse.Invalid("not-a-series-date", $"The series doesn't meet on {date:dddd d MMMM}.")), ct, date, reason);
        if (!result.IsSuccess)
        {
            return result;
        }

        // A night already open on that date is cancelled, and the series' next date opens.
        foreach (var night in (await nights.GetOfSeriesAsync(seriesId, ct)).Where(n => n.Date == date && n.Status == GameNightStatus.Open))
        {
            night.Cancel();
            nights.Outbox.Add(new GameNightCancelled(night.Id, organiser) { OccurredAt = Now });
        }

        await nights.SaveAsync(ct);
        await openNext.OpenDueAsync(ct);
        var series = await nights.GetSeriesAsync(seriesId, ct);
        return Result<GameNightSeriesDto>.Ok(await ToDtoAsync(series!, await TodayAsync(ct), ct));
    }

    public async Task<Result<GameNightSeriesDto>> UnskipAsync(Guid seriesId, DateOnly date, PersonId organiser, CancellationToken ct)
    {
        var wasSkipped = false;
        var result = await ChangeSeriesAsync(seriesId, organiser, "Unskipped", s =>
        {
            wasSkipped = s.SkippedDates.Contains(date);
            s.Unskip(date);
            return Task.FromResult<Refusal?>(null);
        }, ct, date);
        if (!result.IsSuccess || !wasSkipped)
        {
            return result;
        }

        // The night the skip cancelled is back on, with its registrations (T072).
        if (!await nights.InTurnAsync(() => RestoreAsync(seriesId, date, organiser, ct), ct))
        {
            return result;
        }

        var series = await nights.GetSeriesAsync(seriesId, ct);
        return Result<GameNightSeriesDto>.Ok(await ToDtoAsync(series!, await TodayAsync(ct), ct));
    }

    private async Task<bool> RestoreAsync(Guid seriesId, DateOnly date, PersonId organiser, CancellationToken ct)
    {
        var restored = false;
        foreach (var night in (await nights.GetOfSeriesAsync(seriesId, ct)).Where(n => n.Date == date && n.Status == GameNightStatus.Cancelled))
        {
            night.Restore();
            nights.Outbox.Add(new GameNightRestored(night.Id, organiser) { OccurredAt = Now });
            // Nobody moved up while it was cancelled: with a phase open, the free places go to the first people waiting now (#113, FR-008).
            if (await MayGivePlacesAsync(night.Id, ct))
            {
                RegisterUseCase.GiveFreePlaces(night, nights.Outbox, Now);
            }

            restored = true;
        }

        if (restored)
        {
            await nights.SaveAsync(ct);
        }

        return restored;
    }

    public async Task<Result<GameNightDto>> CreateOneOffAsync(OneOffNightRequest request, PersonId organiser, CancellationToken ct)
    {
        if (await NotOrganiserAsync(organiser, ct) is { } refused)
        {
            return refused;
        }

        if (request.Date < await TodayAsync(ct))
        {
            return Refuse.Invalid("date-in-past", "Choose today or a later date.");
        }

        // The club has no usual start time: each series and one-off night sets its own.
        if (request.StartTime is not { } start)
        {
            return Refuse.Invalid("start-time-required", "Choose when the night starts.");
        }

        if (request.Capacity is < 0)
        {
            return Refuse.Invalid("night-invalid", "A limit can't be below 0; 0 means no limit.");
        }

        // The night's mode and table building strategy are names the club offers; empty takes the club's.
        var (mode, tableBuilding, refusal) = Strategies(request.SelectionMode, request.TableBuilding);
        if (refusal is not null)
        {
            return refusal;
        }

        var settings = await membership.GetClubSettingsAsync(ct);
        var schedule = PhaseSchedule.Parse(await ClubSchedule.TextAsync(nights, ct));
        var venue = string.IsNullOrWhiteSpace(request.Venue) ? settings.Venue : request.Venue.Trim();
        var capacity = request.Capacity is 0 ? null : request.Capacity ?? settings.Capacity;
        var night = NightOpener.Open(nights, settings, schedule, request.Date, start,
            request.ClosingTime ?? settings.ClosingTime, venue, settings.Tables, capacity, null, request.Name, Now, mode, tableBuilding);
        await nights.SaveAsync(ct);
        return Result<GameNightDto>.Ok(night.ToDto());
    }

    public async Task<Result<GameNightDto>> CancelAsync(GameNightId nightId, PersonId organiser, CancellationToken ct)
    {
        var result = await ChangeNightAsync(nightId, organiser, n =>
        {
            if (n.Status != GameNightStatus.Open)
            {
                return Refuse.Conflict("night-not-open", "That game night is already closed or cancelled.");
            }

            n.Cancel();
            nights.Outbox.Add(new GameNightCancelled(n.Id, organiser) { OccurredAt = Now });
            return null;
        }, ct);
        return await WithNoticeAsync(result, null, ct);
    }

    public async Task<Result<GameNightDto>> MoveAsync(GameNightId nightId, DateOnly to, PersonId organiser, CancellationToken ct)
    {
        var today = await TodayAsync(ct);
        DateOnly? movedFrom = null;
        var result = await ChangeNightAsync(nightId, organiser, n =>
        {
            if (to < today)
            {
                return Refuse.Invalid("date-in-past", "Choose today or a later date.");
            }

            if (n.Status != GameNightStatus.Open)
            {
                return Refuse.Conflict("night-not-open", "Only an open game night can move.");
            }

            var from = n.Date;
            movedFrom = from;
            n.Move(to);
            nights.Outbox.Add(new GameNightMoved(n.Id, from, to, organiser) { OccurredAt = Now });
            return null;
        }, ct);
        return await WithNoticeAsync(result, movedFrom, ct);
    }

    public Task<Result<GameNightDto>> ChangeAsync(GameNightId nightId, NightChange change, PersonId organiser, CancellationToken ct) =>
        nights.InTurnAsync(() => ChangeInTurnAsync(nightId, change, organiser, ct), ct);

    private async Task<Result<GameNightDto>> ChangeInTurnAsync(GameNightId nightId, NightChange change, PersonId organiser, CancellationToken ct)
    {
        var phaseOpen = await MayGivePlacesAsync(nightId, ct);
        return await ChangeNightAsync(nightId, organiser, n =>
        {
            if (n.Status != GameNightStatus.Open)
            {
                return Refuse.Conflict("night-not-open", "Only an open game night can change.");
            }

            if (change.Capacity is < 0 || change.Tables is < 0)
            {
                return Refuse.Invalid("night-invalid", "A limit can't be below 0; 0 means no limit.");
            }

            if (change.Venue is { } v && string.IsNullOrWhiteSpace(v))
            {
                return Refuse.Invalid("night-invalid", "Give the venue, or leave it out to keep it.");
            }

            var before = Describe(n);
            n.Edit(null, change.ClosingTime, change.Venue?.Trim(), change.Tables, change.Capacity);
            var after = Describe(n);
            if (after != before)
            {
                nights.Outbox.Add(new GameNightChanged(n.Id, before, after, organiser) { OccurredAt = Now });
            }

            // While the host call or voting is open, a raised or removed limit gives the first people waiting their places at once; a lowered one keeps everyone (#113).
            if (phaseOpen)
            {
                RegisterUseCase.GiveFreePlaces(n, nights.Outbox, Now);
            }

            return null;
        }, ct);
    }

    /// <summary>The first people waiting move up only while the host call or voting is open (#113, FR-008).</summary>
    private async Task<bool> MayGivePlacesAsync(GameNightId nightId, CancellationToken ct) =>
        phases is null || await phases.IsAnyPhaseOpenAsync(nightId, ct);

    private static string Describe(GameNight n) =>
        $"{n.Venue}; until {n.ClosingTime:HH\\:mm}; attendee limit {(n.Capacity is { } c ? c.ToString(System.Globalization.CultureInfo.InvariantCulture) : "none")}; table limit {(n.Tables is { } t ? t.ToString(System.Globalization.CultureInfo.InvariantCulture) : "none")}";

    /// <summary>The text to post in the club's WhatsApp group after a cancel or a move (T072).</summary>
    private async Task<Result<GameNightDto>> WithNoticeAsync(Result<GameNightDto> result, DateOnly? movedFrom, CancellationToken ct)
    {
        if (!result.IsSuccess)
        {
            return result;
        }

        var club = (await membership.GetClubSettingsAsync(ct)).Name;
        return Result<GameNightDto>.Ok(result.Value! with { WhatsAppNotice = NightNotice.WhatsApp(club, result.Value!, movedFrom) });
    }

    private Task<Result<GameNightDto>> ChangeNightAsync(GameNightId nightId, PersonId organiser, Func<GameNight, Refusal?> apply, CancellationToken ct) =>
        nights.InTurnAsync(() => ChangeNightInTurnAsync(nightId, organiser, apply, ct), ct);

    private async Task<Result<GameNightDto>> ChangeNightInTurnAsync(GameNightId nightId, PersonId organiser, Func<GameNight, Refusal?> apply, CancellationToken ct)
    {
        if (await NotOrganiserAsync(organiser, ct) is { } refused)
        {
            return refused;
        }

        var night = await nights.GetAsync(nightId, ct);
        if (night is null)
        {
            return Refuse.NotFound("night-not-found", "That game night doesn't exist.");
        }

        if (apply(night) is { } no)
        {
            return no;
        }

        await nights.SaveAsync(ct);
        return Result<GameNightDto>.Ok(night.ToDto());
    }

    private async Task<Result<GameNightSeriesDto>> ChangeSeriesAsync(
        Guid seriesId, PersonId organiser, string change, Func<GameNightSeries, Task<Refusal?>> apply, CancellationToken ct, DateOnly? date = null, string? reason = null)
    {
        if (await NotOrganiserAsync(organiser, ct) is { } refused)
        {
            return refused;
        }

        var series = await nights.GetSeriesAsync(seriesId, ct);
        if (series is null)
        {
            return Refuse.NotFound("series-not-found", "That series doesn't exist.");
        }

        if (await apply(series) is { } no)
        {
            return no;
        }

        if (change == "Skipped" && date is { } d)
        {
            series.Skip(d, reason);
        }

        nights.Outbox.Add(new SeriesChanged(series.Id, change, date?.ToString("yyyy-MM-dd") ?? series.RRule, organiser) { OccurredAt = Now });
        await nights.SaveAsync(ct);
        if (change is "Edited" or "Unskipped")
        {
            await openNext.OpenDueAsync(ct);
        }

        return Result<GameNightSeriesDto>.Ok(await ToDtoAsync(series, await TodayAsync(ct), ct));
    }

    private async Task<GameNightSeriesDto> ToDtoAsync(GameNightSeries s, DateOnly today, CancellationToken ct) =>
        ToDto(s, today, await nights.GetNextOpenNightDatesAsync(today, ct));

    /// <summary>The series with its next night: its earliest open one, else the next date it meets.</summary>
    private static GameNightSeriesDto ToDto(GameNightSeries s, DateOnly today, IReadOnlyDictionary<Guid, DateOnly> nextOpen)
    {
        var schedule = s.PhaseSchedule is null ? null : PhaseSchedule.Parse(s.PhaseSchedule).Rules;
        return new GameNightSeriesDto(s.Id, s.Name, s.Weekday, s.EveryWeeks, s.StartTime, s.ClosingTime, s.Venue, s.Capacity, s.FirstNight,
            s.LastNight, s.SkippedDates, schedule, s.RRule, nextOpen.TryGetValue(s.Id, out var open) ? open : s.NextDate(today), s.Ended, s.WeekOfMonth,
            s.SkippedDates.Select(d => new SkippedDateDto(d, s.SkipReasonsByDate.GetValueOrDefault(d))).ToList(),
            s.SelectionMode, s.TableBuilding, s.Tables);
    }

    /// <summary>A selection mode and table building strategy as the club offers them (stored names), or the refusal; empty is the club's.</summary>
    private (string? Mode, string? TableBuilding, Refusal? Refusal) Strategies(string? selectionMode, string? tableBuilding)
    {
        string? mode = null;
        if (!string.IsNullOrWhiteSpace(selectionMode))
        {
            mode = offered is null ? selectionMode.Trim() : offered.SelectionMode(selectionMode.Trim());
            if (mode is null or { Length: > 64 })
            {
                return (null, null, Refuse.Invalid("mode-unavailable", $"'{selectionMode}' isn't a selection mode this club offers."));
            }
        }

        string? strategy = null;
        if (!string.IsNullOrWhiteSpace(tableBuilding))
        {
            strategy = offered is null ? tableBuilding.Trim() : offered.TableBuilding(tableBuilding.Trim());
            if (strategy is null or { Length: > 64 })
            {
                return (null, null, Refuse.Invalid("strategy-unavailable", $"'{tableBuilding}' isn't a table building strategy this club offers."));
            }
        }

        return (mode, strategy, null);
    }

    private async Task<Refusal?> NotOrganiserAsync(PersonId person, CancellationToken ct) =>
        await membership.GetRoleAsync(person, ct) == RoleDto.Organiser
            ? null
            : Refuse.Forbidden("organisers-only", "Only organisers can schedule game nights.");

    private async Task<DateOnly> TodayAsync(CancellationToken ct) => ClubClock.Today(await membership.GetClubSettingsAsync(ct), Now);
}

/// <summary>The WhatsApp text for a cancelled or moved night, for the organiser to paste into the group.</summary>
public static class NightNotice
{
    private static readonly System.Globalization.CultureInfo En = System.Globalization.CultureInfo.GetCultureInfo("en-GB");

    public static string WhatsApp(string club, GameNightDto night, DateOnly? movedFrom)
    {
        var day = night.Date.ToString("ddd d MMM", En);
        return movedFrom is { } from
            ? $"{club}: the game night on {from.ToString("ddd d MMM", En)} has moved to {day}, {night.StartTime.ToString("HH:mm", En)} at {night.Venue}. If you'd registered, you're still registered."
            : $"{club}: the game night on {day} is cancelled. Sorry for the change; see the club link for the next one.";
    }
}

/// <summary>The club's today, in its time zone.</summary>
internal static class ClubClock
{
    public static DateOnly Today(ClubSettingsDto settings, DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZone)).DateTime);
}

/// <summary>
/// The next night of each active series opens by itself (FR-009): once a series has no open night from
/// today on, its next date (skipped dates left out) opens with the series' settings, falling back to the
/// club's. A date that already has a night (cancelled ones too) is never opened twice: what is due is read and saved in one
/// turn, so two runs at the same moment open one night.
/// </summary>
public sealed class OpenNextNights(IGameNightRepository nights, IMembershipQueries membership, TimeProvider clock) : IOpenNextNights
{
    public Task<int> OpenDueAsync(CancellationToken ct) => nights.InTurnAsync(() => OpenDueInTurnAsync(ct), ct);

    private async Task<int> OpenDueInTurnAsync(CancellationToken ct)
    {
        var settings = await membership.GetClubSettingsAsync(ct);
        var clubSchedule = await ClubSchedule.TextAsync(nights, ct);
        var now = clock.GetUtcNow();
        var today = ClubClock.Today(settings, now);
        var opened = 0;
        // Only a series with no open night has its nights read, so a run with nothing to open reads the same however many there are.
        var nextOpen = await nights.GetNextOpenNightDatesAsync(today, ct);
        foreach (var series in (await nights.GetSeriesAsync(ct)).Where(s => !s.Ended && !nextOpen.ContainsKey(s.Id)))
        {
            var taken = (await nights.GetOfSeriesAsync(series.Id, ct)).Select(n => n.Date).ToHashSet();
            var date = series.NextDate(today);
            while (date is { } d && taken.Contains(d))
            {
                date = series.NextDate(d.AddDays(1));
            }

            if (date is not { } next)
            {
                continue;
            }

            var schedule = PhaseSchedule.Parse(series.PhaseSchedule ?? clubSchedule);
            NightOpener.Open(nights, settings, schedule, next, series.StartTime, series.ClosingTime, series.Venue ?? settings.Venue,
                series.Tables ?? settings.Tables, series.Capacity ?? settings.Capacity, series.Id, series.Name, now, series.SelectionMode, series.TableBuilding);
            opened++;
        }

        if (opened > 0)
        {
            await nights.SaveAsync(ct);
        }

        return opened;
    }
}
