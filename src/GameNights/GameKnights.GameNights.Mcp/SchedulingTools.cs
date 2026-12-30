using System.ComponentModel;
using GameKnights.Api.Client;
using GameKnights.Api.Client.Screens;
using GameKnights.GameNights.Contracts;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace GameKnights.GameNights.Mcp;

/// <summary>
/// The organiser's scheduling for an AI assistant (FR-008 to FR-010): series, skipped dates, one-off
/// nights, moving and cancelling, and each phase of a night. The API refuses these for anyone who is not
/// an organiser. A phase is named by the kind get_night_control gives it; times carry their UTC offset.
/// </summary>
[McpServerToolType]
public sealed class SchedulingTools
{
    [McpServerTool(Name = "list_series", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the club's game night series (nights that repeat), with how each repeats, its skipped dates, phase schedule and next night. With no search, filter, page or pageSize, every series as a list; with any of them, one page: items, total, page and pageSize (25 or 50; a page past the end gives the last).")]
    public static async Task<object> ListSeries(
        IClubApi api,
        [Description("Part of a series' name or venue; empty for all.")] string? search = null,
        [Description("all, running or ended.")] string? filter = null,
        [Description("The page, from 1.")] int? page = null,
        [Description("Series per page, 25 or 50; anything else is refused.")] int? pageSize = null,
        CancellationToken ct = default) =>
        search is null && filter is null && page is null && pageSize is null
            ? Answer.From(await api.GetSeriesAsync(ct))
            : Answer.From(await api.GetSeriesPageAsync(search, filter, page, pageSize, ct));

    [McpServerTool(Name = "create_series")]
    [Description("Organisers: set up nights that repeat every N weeks on a weekday, or monthly on a weekday (weekOfMonth 1 to 4, or -1 for the last, e.g. the 2nd Monday of each month). Its next night opens at once. Empty venue, attendee limit or phase schedule use the club's defaults; a phase with no close time closes when the organiser closes it. A phase with a close time may have up to 3 \"closes soon\" reminders (remindMinutesBefore, minutes before the close, sent by email); none unless set.")]
    public static async Task<GameNightSeriesDto> CreateSeries(IClubApi api, [Description("The series: name, weekday, every how many weeks (1 to 8; 1 when monthly), start and end time, venue, attendee limit, first night (on that weekday), last night, phase schedule (each phase, by its kind in the mode's modePhases from get_club_defaults: its opens, closes and up to 3 remindMinutesBefore before a scheduled close), weekOfMonth (empty for weekly; 1 to 4 or -1 for monthly, and the first night must be that weekday of its month), selectionMode and tableBuilding (names from the lists get_club_defaults gives), tables (the table limit; 0 or empty: the club's). Empty settings use the club's.")] SeriesRequest series, CancellationToken ct) =>
        Answer.From(await api.CreateSeriesAsync(series, ct));

    [McpServerTool(Name = "edit_series", Idempotent = true)]
    [Description("Organisers: change a series: the same fields as create_series, its selection mode, table building strategy, table limit and phase schedule with its reminders included. Read it with list_series first and send every field. Nights already open keep their settings; the change applies from its next night.")]
    public static async Task<GameNightSeriesDto> EditSeries(IClubApi api, [Description("The series id, from list_series.")] Guid seriesId, SeriesRequest series, CancellationToken ct) =>
        Answer.From(await api.EditSeriesAsync(seriesId, series, ct));

    [McpServerTool(Name = "end_series", Destructive = true)]
    [Description("Organisers: end a series, so no more of its nights open (a night already open stays if anyone has signed up or is waiting for a place; later ones with nobody are cancelled). Ask the person to confirm, then call with confirm=true.")]
    public static async Task<GameNightSeriesDto> EndSeries(IClubApi api, Guid seriesId, [Description("True only once the person has confirmed.")] bool confirm, CancellationToken ct) =>
        confirm ? Answer.From(await api.EndSeriesAsync(seriesId, ct)) : throw new McpException("Not ended: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "skip_date")]
    [Description("Organisers: no night on this date of a series, with an optional reason shown beside the date (\"Christmas week\"). If that night is already open it is cancelled and the series' next date opens.")]
    public static async Task<GameNightSeriesDto> SkipDate(IClubApi api, Guid seriesId, [Description("A date the series meets on, yyyy-MM-dd.")] DateOnly date,
        [Description("Why there is no night then, e.g. \"Christmas week\"; optional.")] string? reason, CancellationToken ct) =>
        Answer.From(await api.SkipDateAsync(seriesId, date, reason, ct));

    [McpServerTool(Name = "unskip_date", Idempotent = true)]
    [Description("Organisers: put a skipped date of a series back.")]
    public static async Task<GameNightSeriesDto> UnskipDate(IClubApi api, Guid seriesId, DateOnly date, CancellationToken ct) =>
        Answer.From(await api.UnskipDateAsync(seriesId, date, ct));

    [McpServerTool(Name = "create_one_off_night")]
    [Description("Organisers: a single night outside any series. Empty times, venue and attendee limit (capacity) use the club's, and a capacity of 0 is no limit; its phases follow the club's phase schedule. selectionMode and tableBuilding are the night's selection mode and the table building strategy Build tables opens with, names from the lists get_club_defaults gives; empty uses the club's.")]
    public static async Task<GameNightDto> CreateOneOffNight(IClubApi api, OneOffNightRequest night, CancellationToken ct) =>
        Answer.From(await api.CreateOneOffNightAsync(night, ct));

    [McpServerTool(Name = "move_night")]
    [Description("Organisers: move a night to another date. Sign-ups and votes stay.")]
    public static async Task<GameNightDto> MoveNight(IClubApi api, Guid nightId, [Description("The new date, yyyy-MM-dd.")] DateOnly date, CancellationToken ct) =>
        Answer.From(await api.MoveNightAsync(nightId, date, ct));

    [McpServerTool(Name = "change_night", Idempotent = true)]
    [Description("Organisers: change an open night's venue, closing time, attendee limit or table limit. Leave out what stays; 0 clears a limit (no limit). To change its date use move_night.")]
    public static async Task<GameNightDto> ChangeNight(IClubApi api, Guid nightId, NightChange change, CancellationToken ct) =>
        Answer.From(await api.ChangeNightAsync(nightId, change, ct));

    [McpServerTool(Name = "cancel_night", Destructive = true)]
    [Description("Organisers: cancel a night; it leaves the club link. Ask the person to confirm, then call with confirm=true.")]
    public static async Task<GameNightDto> CancelNight(IClubApi api, Guid nightId, [Description("True only once the person has confirmed.")] bool confirm, CancellationToken ct) =>
        confirm ? Answer.From(await api.CancelNightAsync(nightId, ct)) : throw new McpException("Not cancelled: ask the person to confirm, then call again with confirm=true.");

    [McpServerTool(Name = "get_night_control", ReadOnly = true, Idempotent = true)]
    [Description("Organisers: the upcoming nights (skipped dates too) and, for one night (the next when empty), each phase, with its kind and its purpose (HostCall or Voting): open, closed or not open yet, when, and its counts; how many are coming (registered) and have picked (picked), and whether its tables are published.")]
    public static async Task<NightControlView> GetNightControl(IClubApi api, [Description("A night id, or empty for the next night.")] Guid? nightId, CancellationToken ct) =>
        Answer.From(await api.GetNightControlAsync(nightId, includeTablesPublished: true, ct));

    [McpServerTool(Name = "close_phase")]
    [Description("Organisers: close a phase of a night now. Closing a phase opens the one after it.")]
    public static async Task<NightControlView> ClosePhase(IClubApi api, Guid nightId, [Description("The phase's kind, from the night's phases in get_night_control.")] string phase, CancellationToken ct) =>
        Answer.From(await api.ClosePhaseAsync(nightId, phase, includeTablesPublished: true, ct));

    [McpServerTool(Name = "open_phase")]
    [Description("Organisers: open a phase that has not opened yet, now.")]
    public static async Task<NightControlView> OpenPhase(IClubApi api, Guid nightId, [Description("The phase's kind, from the night's phases in get_night_control.")] string phase, CancellationToken ct) =>
        Answer.From(await api.OpenPhaseAsync(nightId, phase, includeTablesPublished: true, ct));

    [McpServerTool(Name = "reopen_phase")]
    [Description("Organisers: reopen a closed phase, until a time or (empty) until the organiser closes it again. Not after tables are published.")]
    public static async Task<NightControlView> ReopenPhase(IClubApi api, Guid nightId, [Description("The phase's kind, from the night's phases in get_night_control.")] string phase,
        [Description("When it closes again, with its offset; empty to close it by hand.")] DateTimeOffset? until, CancellationToken ct) =>
        Answer.From(await api.ReopenPhaseAsync(nightId, phase, until, includeTablesPublished: true, ct));

    [McpServerTool(Name = "extend_phase")]
    [Description("Organisers: give an open phase a new closing time, or (empty) keep it open until the organiser closes it.")]
    public static async Task<NightControlView> ExtendPhase(IClubApi api, Guid nightId, [Description("The phase's kind, from the night's phases in get_night_control.")] string phase,
        [Description("The new close, with its offset; empty to close it by hand.")] DateTimeOffset? until, CancellationToken ct) =>
        Answer.From(await api.ExtendPhaseAsync(nightId, phase, until, includeTablesPublished: true, ct));
}
