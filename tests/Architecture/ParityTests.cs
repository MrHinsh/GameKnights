using System.Reflection;
using GameKnights.Api.Client;

namespace GameKnights.Tests.Architecture;

/// <summary>
/// Parity (constitution, Architecture Rules; docs/archive/design.md, Project layout): every journey moment is an
/// API operation, served by the screens and, for anyone with an account, by the MCP server, unless the
/// journey list marks it otherwise with a reason.
///
/// How to add a journey moment (for every change that adds a screen, an MCP tool or an API operation):
/// 1. Add the operation to IClubApi (GameKnights.Api.Client) and its endpoint in GameKnights.Api.
/// 2. Serve it on the screens (a page in a .Razor project, its route below) and in the MCP server (a
///    [McpServerTool] in the capability's or option's .Mcp project, its name below). See src/README.md.
/// 3. Add one Moment to <see cref="Journeys"/>: capability, what the person does, the IClubApi
///    operation(s), the page route, the tool name(s). Where a front end truly cannot serve it, put null
///    and give the reason (for example: name-only members have no account, so no MCP).
/// The tests fail when a moment names something that does not exist, lacks a front end without a reason,
/// or when a page or tool exists that no moment names.
/// </summary>
public class ParityTests
{
    /// <summary>One thing a person does. Screen is a page route; Tools are MCP tool names.</summary>
    public sealed record Moment(
        string Capability, string What, string[] Api,
        string? Screen, string[] Tools,
        string? NoScreenBecause = null, string? NoToolBecause = null)
    {
        public override string ToString() => $"{Capability}: {What}";
    }

    private const string NightPage = "/n/{Link}/nights/{NightId:guid}";
    private const string LinkPage = "/n/{Link}";
    private const string PicksPage = "/n/{Link}/nights/{NightId:guid}/picks/{PersonId:guid}";
    // Hosting happens on the night's page (T231, FR-012c): "Host games" opens the search and the host's nominations in place.
    private const string HostCall = NightPage;
    private const string TablesPage = "/n/{Link}/nights/{NightId:guid}/tables";
    private const string Members = "/organiser/members";
    private const string BuildTables = "/organiser/build-tables";
    private const string NameOnly = "Name-only members have no account; the MCP server needs one (no MCP through the club link).";

    /// <summary>The journey list: every moment live today.</summary>
    public static readonly Moment[] Journeys =
    [
        // People
        new("People", "See who I am signed in as", ["GetMeAsync"], null, ["who_am_i"],
            NoScreenBecause: "Every page shows the signed-in name in the shared layout's top bar."),
        new("People", "See and change my account: my name and my BGG username", ["GetMyAccountAsync", "SaveMyAccountAsync"], "/me", ["get_my_account", "set_my_account"]),
        new("People", "See my sign-in (read only) and set, change or clear my notifications email (M120, FR-027b)", ["GetMyAccountAsync", "SetNotificationsEmailAsync"], "/me", ["who_am_i", "set_notifications_email"]),
        new("People", "Join with one name field: club names starting like what I type, each with the date they last came (FR-314-1, FR-101-4, board 17d)", ["SuggestNamesAsync"], LinkPage, ["suggest_names"]),
        new("People", "Say which name on the list is me, or that I'm new, once (M108)", ["GetClaimStepAsync", "ClaimNameAsync"], NightPage, ["claim_name"]),
        new("People", "Organiser: see members' claims of names and dismiss them (M108)", ["GetClaimNoticesAsync", "DismissClaimNoticeAsync"], "/organiser", ["list_name_claims", "dismiss_name_claim"]),
        new("People", "Organiser: undo a member's claim, putting everything back as it was (M109)", ["UndoMemberMergeAsync"], Members, ["undo_member_merge"]),

        // GameNights
        new("GameNights", "See the upcoming nights", ["GetAttendeeNightsAsync", "GetMyNameAsync", "GetMyNightsAsync"], LinkPage, ["list_upcoming_nights"]),
        new("GameNights", "See past nights, newest first, searched by game, host or player and by year, older nights a page at a time", ["GetPastNightsAsync"], "/past-nights", ["list_past_nights"]),
        new("GameNights", "Search, filter and page past nights: 25 or 50 a page, with the total (T035, FR-309-2)", ["GetPastNightsAsync"], "/past-nights", ["list_past_nights"]),
        new("GameNights", "Open a past night: its tables, the games offered (ran or no table), who came, and the nights either side", ["GetPastNightAsync"], "/past-nights/{Date}", ["get_past_night"]),

        // Library
        new("Library", "Browse the club's Collection, filtered, with each game's owners and want-to-play (board 21 v2)", ["GetCollectionAsync", "GetCollectionCountAsync"], "/collection", ["get_collection"]),
        new("Library", "See every game members want to play, most wanted first, with who wants each (#113)", ["GetClubWantToPlayAsync"], NightPage, ["get_club_want_to_play"]),
        new("Library", "See my own BGG want-to-play list (board 22 v2)", ["GetMyWantToPlayAsync"], "/me", ["get_my_want_to_play"]),
        new("Library", "Ask for my BGG collection to be read again", ["SyncMyBggCollectionAsync"], null, ["sync_my_bgg_collection"],
            NoScreenBecause: "No approved board has a refresh button: on the screens a member's BGG collection is read when they save their BGG username on My account, and again about a day after the last read."),
        new("GameNights", "Open one night", ["GetNightAsync", "GetMyNameAsync", "GetMyNightAsync"], NightPage, ["get_night"]),
        new("GameNights", "Register for a night", ["RegisterExistingAsync", "RegisterMeAsync"], NightPage, ["register_for_night"]),
        new("GameNights", "Withdraw from a night", ["WithdrawAsync", "WithdrawMeAsync"], NightPage, ["withdraw_from_night"]),
        // #113: the waiting list on a full night (both presentations and Nights), and the 409 hosting refusal.
        new("GameNights", "Wait for a place on a full night", ["WaitForPlaceAsync"], NightPage, ["wait_for_place"]),
        new("GameNights", "Withdraw a host as an organiser; refused for oneself while hosting (409 hosting)", ["WithdrawAsync", "WithdrawMeAsync"], NightPage, ["withdraw_from_night"]),
        new("GameNights", "Join by name through the club link", ["JoinByNameAsync", "RegisterNewNameAsync"], LinkPage, [], NoToolBecause: NameOnly),
        new("GameNights", "Organiser: the night at a glance", ["GetDashboardAsync"], "/organiser", ["get_organiser_dashboard"]),
        new("GameNights", "Organiser: see the series", ["GetSeriesAsync"], "/organiser/series", ["list_series"]),
        new("GameNights", "Organiser: search, filter and page the series, with the total (T036, FR-309-2)", ["GetSeriesPageAsync"], null, ["list_series"],
            NoScreenBecause: "The paged series list serves the API and the MCP tool; the Series page shows every series and has no paging on its board."),
        new("GameNights", "Search, filter and page the nights list, with the total (T036, FR-309-2)", ["GetMyNightsAsync"], null, ["list_upcoming_nights"],
            NoScreenBecause: "The paged nights list serves the API and the MCP tool; no board pages the nights list on a screen."),
        new("GameNights", "Organiser: create or edit a series", ["CreateSeriesAsync", "EditSeriesAsync"], "/organiser/series", ["create_series", "edit_series"]),
        new("GameNights", "Organiser: end a series", ["EndSeriesAsync"], "/organiser/series", ["end_series"]),
        new("GameNights", "Organiser: skip or unskip a series date", ["SkipDateAsync", "UnskipDateAsync"], "/organiser/series", ["skip_date", "unskip_date"]),
        new("GameNights", "Organiser: create a one-off night", ["CreateOneOffNightAsync"], "/organiser/nights/new", ["create_one_off_night"]),
        new("GameNights", "Organiser: see each phase of a night", ["GetNightControlAsync"], "/organiser/nights", ["get_night_control"]),
        new("GameNights", "Organiser: close a phase now", ["ClosePhaseAsync"], "/organiser/nights", ["close_phase"]),
        new("GameNights", "Organiser: open a phase now", ["OpenPhaseAsync"], "/organiser/nights", ["open_phase"]),
        new("GameNights", "Organiser: reopen a phase", ["ReopenPhaseAsync"], "/organiser/nights", ["reopen_phase"]),
        new("GameNights", "Organiser: extend a phase", ["ExtendPhaseAsync"], "/organiser/nights", ["extend_phase"]),
        new("GameNights", "Organiser: move a night", ["MoveNightAsync"], "/organiser/nights", ["move_night"]),
        new("GameNights", "Organiser: change an open night's venue, closing time, attendee limit or table limit (M50)", ["ChangeNightAsync"], null, ["change_night"],
            NoScreenBecause: "Changing one night on /organiser/nights needs a design board Martin has approved (no board shows it); the operation and tool come first (NM-17, T223)."),
        new("GameNights", "Organiser: cancel a night", ["CancelNightAsync"], "/organiser/nights", ["cancel_night"]),

        // Selection
        new("Selection", "See the games offered", ["GetOfferedGamesAsync", "GetNightAsync"], NightPage, ["list_offered_games"]),
        new("Selection", "See my picks", ["GetBallotAsync", "GetMyBallotAsync", "GetOfferedGamesToPickAsync"], NightPage, ["get_my_picks"]),
        new("Selection", "Set my picks, and only mine: nobody changes anyone else's (FR-305-9)", ["SaveBallotAsync", "SaveMyBallotAsync", "GetOfferedGamesToPickAsync"], PicksPage, ["set_my_picks"]),
        new("Selection", "Rank on a Democracy night: Pick, OK and Not for me on each game, order or free my places (FR-101-11, board 1d)", ["GetMyNameAsync", "GetBallotAsync", "SaveBallotAsync", "GetMyBallotAsync", "SaveMyBallotAsync"], PicksPage, ["get_my_picks", "set_my_picks"]),
        new("Selection", "See my last OK or Not for me on a game carried to a later night, \"OK from last time\" (FR-101-12, board 1d D)", ["GetBallotAsync", "GetMyBallotAsync"], PicksPage, ["get_my_picks"]),
        new("Selection", "Say which games on my picks I need taught or already know", ["GetBallotAsync", "GetMyBallotAsync", "SaveBallotAsync", "SaveMyBallotAsync"], PicksPage, ["set_teach_answers"]),
        new("Selection", "Search, filter and sort the games offered", ["GetNightAsync", "GetOfferedGamesAsync"], NightPage, ["list_offered_games"]),
        new("Selection", "Search, filter and sort the games while picking", ["GetNightAsync", "GetOfferedGamesAsync"], PicksPage, ["list_offered_games"]),
        // Game type (T248, boards 32 and 32b): each game's type chips, and the shared finder's "Game type" filter.
        new("Selection", "See each game's types, or Unclassified (T248)", ["GetNightAsync", "GetOfferedGamesAsync"], PicksPage, ["list_offered_games"]),
        new("Selection", "Filter the games offered by game type (T248)", ["GetNightAsync", "GetOfferedGamesAsync"], NightPage, ["list_offered_games"]),
        new("Selection", "Filter the games by game type while picking (T248)", ["GetNightAsync", "GetOfferedGamesAsync"], PicksPage, ["list_offered_games"]),
        // FR-312-2 (T038): players, playing time, teaching and "hide what I've picked" on the offered games.
        new("Selection", "Filter the games offered by players and playing time (FR-312-2)", ["GetNightAsync", "GetOfferedGamesAsync"], NightPage, ["list_offered_games"]),
        new("Selection", "Filter the games while picking by players, playing time and teaching, and hide what I've picked (FR-312-2)", ["GetNightAsync", "GetOfferedGamesAsync"], PicksPage, ["list_offered_games"]),
        new("Selection", "When hosting, filter the games found by game type (T248)", ["SearchGamesAsync"], HostCall, ["search_games"]),
        new("Selection", "Give a game not on BGG its game types when adding or changing it (T248)", ["NominateAsync", "EditGameAsync"], HostCall, ["nominate_game", "edit_game"]),
        new("Library", "Filter the club's Collection by game type (T248)", ["GetCollectionAsync", "GetCollectionCountAsync"], "/collection", ["get_collection"]),
        new("Library", "Search the club's Collection, filter it by players and playing time and page it 25 or 50 at a time (T037, FR-312-2)", ["GetCollectionAsync", "GetCollectionCountAsync"], "/collection", ["get_collection"]),
        new("GameNights", "Find a person or game in who's coming, me first and hosts marked", ["GetNightAsync", "GetMyNightAsync"], NightPage, ["get_night"]),
        new("Selection", "Find a game on BoardGameGeek", ["SearchGamesAsync"], HostCall, ["search_games"]),
        new("Selection", "When hosting, see for each game found how many members want to play it, which, and how many own it (board 7 v2)", ["SearchGamesAsync"], HostCall, ["search_games"]),
        new("Selection", "See my nominations", ["GetHostCallAsync"], HostCall, ["get_my_nominations"]),
        new("Selection", "Nominate a game to host", ["NominateAsync"], HostCall, ["nominate_game"]),
        new("Selection", "Nominate a game that is not on BGG, or a club game added before", ["NominateAsync"], HostCall, ["nominate_game"]),
        new("Selection", "Change a game I added that is not on BGG", ["EditGameAsync"], HostCall, ["edit_game"]),
        new("Selection", "Withdraw a nomination", ["WithdrawNominationAsync"], HostCall, ["withdraw_nomination"]),
        new("Selection", "Mark a nomination preferred", ["MarkPreferredAsync"], HostCall, ["mark_preferred_nomination"]),
        new("Selection", "Set a nomination's players", ["SetPlayersAsync"], HostCall, ["set_nomination_players"]),
        new("Selection", "Add or remove an expansion", ["AddExpansionAsync", "RemoveExpansionAsync"], HostCall, ["add_expansion", "remove_expansion"]),
        new("Selection", "Say how players learn a nominated game", ["SetTeachingAsync"], HostCall, ["set_nomination_teaching"]),
        new("Selection", "Give a nominated game a tutorial link", ["SetTutorialLinkAsync"], HostCall, ["set_tutorial_link"]),
        // #113: the whole-night presentation of a Democracy night, chosen inside the Night page (no route of its own).
        new("Selection", "See the whole of a Democracy night at once", ["GetDemocracyNightAsync"], NightPage, ["get_democracy_night"]),
        new("Selection", "Say I will play any game, in place of picks", ["SaveBallotAsync", "SaveMyBallotAsync"], NightPage, ["set_my_picks"]),
        new("Selection", "Put a game at Game 1, 2 or 3, in place of the one there", ["NominateAsync"], NightPage, ["nominate_game"]),
        new("People", "Choose how Democracy nights are presented to me", ["GetMyNightPresentationAsync", "SetMyNightPresentationAsync"], "/me", ["set_my_night_presentation"]),
        // #113: the question is asked on the Night page (and its Host games part) and on My picks, by the view line.
        new("People", "Give feedback about the app when choosing the whole night again", ["GiveAppFeedbackAsync", "SetMyNightPresentationAsync"], NightPage, ["give_app_feedback"]),
        new("People", "System admin: read the feedback about the app", ["ListAppFeedbackAsync"], null, ["list_app_feedback"],
            NoScreenBecause: "No approved board shows the feedback: system administrators read it through the API and list_app_feedback."),
        new("Membership", "Organiser: set the club's Default view and the view switch", ["GetClubDefaultsAsync", "SaveClubDefaultsAsync"], "/organiser/club", ["get_club_defaults", "set_club_defaults"]),
        new("Selection", "Turn table teach on or off for my own table (M107)", ["SetTableTeachAsync"], HostCall, ["set_table_teach"]),
        new("Selection", "See how many voters need a teach for my nominated games, with no names", ["GetHostCallAsync"], HostCall, ["get_my_nominations"]),
        new("Selection", "Organiser: nominate or withdraw a game for a chosen member, at any time", ["NominateForMemberAsync", "WithdrawNominationForMemberAsync"], null, ["nominate_for_member"],
            NoScreenBecause: "Acting for a chosen member on /host-call (T149) needs a design board Martin has approved; the operations and tool come first (NM-17)."),
        new("GameNights", "Organiser: sign a member up, or set their picks, for them, at any time", ["SetRegistrationForMemberAsync", "SetBallotForMemberAsync"], null, ["sign_up_for_member"],
            NoScreenBecause: "Build tables' Not seated yet list is where it goes (T201), once Martin has approved its design; the operations and tool come first (NM-17)."),
        new("Selection", "Nominate as a name-only member through the club link", ["GetHostCallAsync", "NominateAsync"],
            NightPage, [], NoToolBecause: NameOnly),

        // Seating
        new("Seating", "See where I am sitting", ["GetMyNextNightAsync", "GetMyTableAsync", "GetNightTablesAsync"], TablesPage, ["where_am_i_sitting"]),
        new("Seating", "Organiser: turn the club's policies on or off and order them", ["GetPoliciesAsync", "SetPoliciesAsync"], "/organiser/policies", ["get_policies", "set_policies"]),
        new("Seating", "Organiser: change a policy's settings", ["SetPlacementRuleSettingsAsync"], "/organiser/policies", ["set_placement_rule_settings"]),
        new("Seating", "Organiser: keep two people apart", ["AddKeepApartPairAsync", "RemoveKeepApartPairAsync"], "/organiser/policies", ["add_keep_apart_pair", "remove_keep_apart_pair"]),
        new("Seating", "Organiser: a series' policies differ from the club's", ["GetPoliciesAsync", "SetPoliciesAsync"], "/organiser/series/{SeriesId:guid}/policies", ["get_policies", "set_policies"]),
        new("Seating", "Organiser: a night's policies differ, before or after it opens", ["GetPoliciesAsync", "SetPoliciesAsync"], "/organiser/nights/{NightId:guid}/policies", ["get_policies", "set_policies"]),
        new("Seating", "Organiser: change one night's placement rules", ["GetPlacementRulesAsync", "SetPlacementRulesAsync", "ClearNightPlacementRulesAsync"], BuildTables, ["get_placement_rules", "set_placement_rules", "clear_night_placement_rules"]),
        new("Seating", "Organiser: see points and voters by game", ["GetSeatingAsync", "GetVotersAsync"], BuildTables, ["get_build_tables"]),
        new("Seating", "Organiser: choose the table building strategy", ["GetCurrentNightAsync", "BuildTablesAsync"], BuildTables, ["choose_table_building_strategy"]),
        new("Seating", "Organiser: choose the games that run", ["GetCurrentNightAsync", "SetGamesThatRunAsync"], BuildTables, ["set_games_that_run"]),
        new("Seating", "Organiser: pick any built method and preview it, or keep drafts to compare (M125, T254)", ["GetCurrentNightAsync", "ProposeTablesAsync"], BuildTables, ["propose_tables"]),
        new("Seating", "Organiser: compare drafts by Demand vs seats and Forecast tables", ["GetCurrentNightAsync", "GetTableAnalysesAsync"], null, ["get_table_analyses"],
            NoScreenBecause: "Held: no design board for the analyses on Build tables is approved yet (FR-041, T109); the API and the MCP tool serve them."),
        new("Seating", "Organiser: use a method's seating (adopt a kept draft), noted in the club log when the night doesn't offer it (M125, T254)", ["GetCurrentNightAsync", "AdoptProposalAsync"], BuildTables, ["adopt_tables_proposal"]),
        new("Seating", "Organiser: set the number of games to run", ["GetCurrentNightAsync", "SetGamesToRunAsync"], BuildTables, ["set_games_to_run"]),
        new("Seating", "Organiser: customise the night's points per rank", ["GetCurrentNightAsync", "SetNightPointsAsync"], BuildTables, ["set_night_points"]),
        new("Seating", "Organiser: add, drop or change the game of a table", ["GetCurrentNightAsync", "AddTableAsync", "RemoveTableAsync", "SwapTableGameAsync"], BuildTables,
            ["add_table", "remove_table", "swap_table_game"]),
        new("Seating", "Organiser: seat, move or unseat a person", ["GetCurrentNightAsync", "SeatAsync", "UnseatAsync"], BuildTables, ["seat_person"]),
        new("Seating", "Organiser: seat all of a table's 1st choices up to its most players", ["GetCurrentNightAsync", "SeatFirstChoicesAsync"], BuildTables, ["seat_first_choices"]),
        new("Seating", "Organiser: change a draft table's host and its fewest and most players", ["GetCurrentNightAsync", "SetTableAsync"], null, ["set_table", "set_table_players"],
            NoScreenBecause: "The Build tables design board has no control for it; a screen waits for Martin to approve one."),
        new("Seating", "Organiser: publish the tables", ["GetCurrentNightAsync", "PublishTablesAsync"], BuildTables, ["publish_tables"]),
        // M138 (T280, boards 16 v3 and 16b v3): Build tables as one workspace, phone first.
        new("Seating", "Organiser: swap a table's game, seat from Who wants this, and set a table's teaching and tutorial link (M138)",
            ["GetCurrentNightAsync", "SwapTableGameAsync", "SeatAsync", "SetTableTeachAsync", "SetTutorialLinkAsync"], BuildTables,
            ["swap_table_game", "seat_person", "set_table_teach", "set_tutorial_link"]),
        new("Seating", "Organiser: see Build tables' History and restore an earlier build (M138)", ["GetCurrentNightAsync", "GetTablesBuildsAsync", "RestoreTablesBuildAsync"], BuildTables,
            ["list_tables_builds", "restore_tables_build"]),
        new("Seating", "Organiser: switch Build tables to another open night (M138)", ["GetSeatingAsync"], BuildTables, [],
            NoToolBecause: "The assistant's Build tables tools work on the current night, the one the page opens on; the switcher only chooses which night the page shows."),

        // The night on paper (FR-030): the CSV downloads are links on Build tables and Night control.
        new("GameNights", "Organiser: export registrations with votes as CSV", ["ExportRegistrationsCsvAsync"], "/organiser/nights", ["export_registrations_csv"]),
        new("Seating", "Organiser: export the tables as CSV", ["ExportTablesCsvAsync"], BuildTables, ["export_tables_csv"]),
        new("Seating", "Organiser: print the night's tables and registrations", ["GetNightSheetAsync"], "/organiser/nights/{NightId:guid}/print", [],
            NoToolBecause: "A print stylesheet is web-only; an assistant gets the same lists as CSV text (export_registrations_csv, export_tables_csv)."),

        // Membership
        new("Membership", "See the club's name and look, my own name and the way to Nights around every page", ["GetMyClubAsync"], "/", [],
            NoToolBecause: "An assistant has the club's name from get_welcome_content, the link from get_my_club_link and the person's name from who_am_i; the look is only how web pages are drawn."),
        new("Membership", "Organiser: see and copy the club link", ["GetClubLinkAsync"], Members, ["get_club_link"]),
        new("Membership", "Open Nights: the club's current link, current night first", ["GetMyClubLinkAsync", "GetAttendeeNightsAsync"], LinkPage, ["get_my_club_link", "list_upcoming_nights"]),
        new("Membership", "Organiser: reset the club link", ["ResetClubLinkAsync"], Members, ["reset_club_link"]),
        new("Membership", "Organiser: see the members", ["GetMembersAsync"], Members, ["list_members"]),
        new("Membership", "Organiser: see who is new to the club and mark or unmark them", ["GetMembersAsync", "SetNewcomerAsync"], Members, ["list_members", "mark_newcomer"]),
        new("Membership", "Organiser: set how many first nights someone counts as new", ["GetClubDefaultsAsync", "SaveClubDefaultsAsync"], "/organiser/club", ["get_club_defaults", "set_club_defaults"]),
        new("Membership", "Organiser: add a name-only member", ["AddNameOnlyMemberAsync"], Members, ["add_name_only_member"]),
        new("Membership", "Organiser: merge a name-only member into an account", ["MergeAsync"], Members, ["merge_name_only_member"]),
        new("Membership", "Organiser: make someone an organiser", ["MakeOrganiserAsync"], Members, ["make_organiser"]),
        new("Membership", "Organiser: step down", ["StepDownAsync"], Members, ["step_down_organiser"]),
        new("Membership", "System admin: choose the club's theme", ["GetThemeSettingsAsync", "SetThemeAsync"], "/admin/theme", ["get_club_themes", "set_club_theme"]),
        new("Membership", "Organiser: see the audit trail, filtered by night, person, kind and dates", ["GetAuditLogAsync"], "/organiser/audit", ["get_audit_log"]),
        new("Membership", "Organiser: search, filter by kind and page the audit trail, 25 or 50 a page, with the total (T034, FR-309-2)", ["GetAuditLogAsync"], "/organiser/audit", ["get_audit_log"]),
        new("Membership", "System admin: import club data (a dry run first), adding only what is missing: members and their BGG usernames, games, series, past nights with their tables, nominations and ballots, one-off nights and this week", ["ImportClubDataAsync", "GetLastImportAsync"], "/admin/import", ["import_club_data", "get_last_club_import"]),
        new("Membership", "System admin: see, add and remove system admins (the last one stays)", ["GetSystemAdminsAsync", "AddSystemAdminAsync", "RemoveSystemAdminAsync"], "/admin/people", ["list_system_admins", "add_system_admin", "remove_system_admin"]),
        new("Membership", "System admin: export the whole club's data as one JSON file, past nights' nominations and ballots included", ["GetClubExportSummaryAsync", "ExportClubDataAsync"], "/admin/export", ["export_club_data"]),
        new("Membership", "System admin: see the backups, take one now, and restore one (the club's name typed; a backup taken first)", ["ListBackupsAsync", "TakeBackupAsync", "RestoreBackupAsync"], "/admin/backups", ["list_backups", "take_backup", "restore_backup"]),
        new("Membership", "System admin: follow a restore by its restoreId (Ready, or Failed with the site put back)", ["GetRestoreStatusAsync"], "/admin/backups", ["get_restore_status"]),
        new("Membership", "System admin: set how often backups are taken and how long they are kept", ["GetBackupScheduleAsync", "SetBackupScheduleAsync"], "/admin/backups", ["get_backup_schedule", "set_backup_schedule"]),
        new("Membership", "Organiser: see and change the club's defaults", ["GetClubDefaultsAsync", "SaveClubDefaultsAsync"], "/organiser/club", ["get_club_defaults", "set_club_defaults"]),
        new("Membership", "Organiser: set the club's usual night and start time, the starting day and time for a new series or one-off night", ["GetClubDefaultsAsync", "SaveClubDefaultsAsync"], "/organiser/club", ["get_club_defaults", "set_club_defaults"]),
        new("Membership", "Organiser: edit the public welcome page's text (markdown), its links, the cost and the map link in Club settings", ["GetWelcomeAsync", "SaveWelcomeAsync"], "/organiser/club", ["get_welcome_content", "set_welcome_content"]),
        new("Membership", "Visitor: read the club's text and links, its cost and map link and the current night's date, on Home", ["GetHomeAsync", "GetWelcomeAsync"], "/", ["get_welcome_content"]),
        new("Membership", "See on Home how the current night, my account and, for an organiser or a system admin, the club stand", ["GetHomeAsync"], "/", [],
            NoToolBecause: "Each fact is in a tool of its own: list_upcoming_nights, get_my_picks, get_my_nominations, where_am_i_sitting, list_past_nights and get_my_account for a member; get_organiser_dashboard and list_members for an organiser; get_email_setup, list_system_admins and get_backup_schedule for a system admin."),
        new("Membership", "Organiser: see, copy and reset the club link on Club defaults", ["GetClubLinkAsync", "ResetClubLinkAsync"], "/organiser/club", ["get_club_link", "reset_club_link"]),
        new("Membership", "Organiser: choose the club's selection mode, table building strategy and points per rank", ["GetClubDefaultsAsync", "SaveClubDefaultsAsync"], "/organiser/club", ["get_club_defaults", "set_club_defaults"]),
        new("Selection", "Organiser: see every selection strategy by stage, its settings and whether it is built", ["ListStrategiesAsync"], null, ["list_strategies"],
            NoScreenBecause: "M49's screens (choosing a strategy and its settings for the club, a series or a night) wait for T100 and an approved design; Club settings already lists the modes."),
        new("Seating", "Organiser: turn the club's placement rules on or off and order them on its defaults", ["GetPlacementRulesAsync", "SetPlacementRulesAsync"], "/organiser/club", ["get_placement_rules", "set_placement_rules"]),

        // Notifications
        new("Notifications", "System admin: see the club's email setup", ["GetEmailSetupAsync"], "/admin/email", ["get_email_setup"]),
        new("Notifications", "System admin: set up the club's mail account and switch email on or off", ["SaveEmailSetupAsync"], "/admin/email", ["set_email_setup"]),
        new("Notifications", "System admin: send a test email", ["SendTestEmailAsync"], "/admin/email", ["send_test_email"]),
        new("Notifications", "Choose which notifications I get, by email and in the browser", ["GetMyChannelsAsync", "SetMyChannelAsync", "SetMyBrowserNotificationAsync"], "/me/notifications", ["get_my_emails", "set_my_email", "set_my_browser_notification"]),
        new("Notifications", "Turn browser notifications on or off in this browser", ["GetMyBrowserPushAsync", "SubscribeMyBrowserAsync", "UnsubscribeMyBrowserAsync"], "/me/notifications", [],
            NoToolBecause: "A push subscription belongs to a browser, which only the browser can make; an AI assistant has none to give."),

        // Stats (board 34, T249)
        new("Stats", "See the club's stats for a year or all time, as last computed", ["GetClubStatsAsync"], "/stats", ["get_club_stats"]),
        new("Stats", "See my own stats for a year or all time: only mine, played with most included", ["GetMyStatsAsync"], "/stats", ["get_my_stats"]),
        // Stats: the My collection tab (board 34, T253, M124)
        new("Stats", "See my own My collection stats for a year or all time: only mine", ["GetMyCollectionStatsAsync"], "/stats", ["get_my_collection_stats"]),

        // The AI front end's own setup (T155)
        new("People", "Set up an AI assistant", [], "/me/ai-assistant", [],
            NoToolBecause: "MCP setup instructions are only meaningful on the web: an assistant needs them before it can connect."),
    ];

    /// <summary>Pages that are not a journey moment, each with its reason.</summary>
    private static readonly Dictionary<string, string> PagesWithoutAMoment = new()
    {
        ["/"] = "The home page: links into the journeys.",
        ["/error"] = "The error page.",
        ["/not-found"] = "The not-found page.",
        ["/{*path:nonfile}"] = "The not-found page for any unknown path.",
        ["/notice/{Code}"] = "Plain notices (link reset, sign-in failed) that end a journey.",
        ["/organiser/seating"] = "The old seating address: redirects to Build tables.",
        ["/me/channels"] = "The old Notifications address: redirects to /me/notifications.",
        ["/me/emails"] = "The old Notifications address: redirects to /me/notifications.",
        ["/host-call"] = "The old hosting address: goes to the current night's page with hosting open (T231).",
        ["/n/{Link}/nights/{NightId:guid}/host"] = "The old hosting address through the club link: goes to the night's page with hosting open (T231).",
    };

    private static IEnumerable<Assembly> ScreenAssemblies() => GameKnights.Web.ScreenAssemblies.All.Append(typeof(GameKnights.Web.ScreenAssemblies).Assembly);

    private static HashSet<string> Routes() =>
        ScreenAssemblies().SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetCustomAttributesData())
            .Where(a => a.AttributeType.FullName == "Microsoft.AspNetCore.Components.RouteAttribute")
            .Select(a => (string)a.ConstructorArguments[0].Value!)
            .ToHashSet();

    private static HashSet<string> Tools() =>
        GameKnights.Mcp.McpAssemblies.All.SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
            .SelectMany(m => m.GetCustomAttributesData())
            .Where(a => a.AttributeType.FullName == "ModelContextProtocol.Server.McpServerToolAttribute")
            .Select(a => a.NamedArguments.FirstOrDefault(n => n.MemberName == "Name").TypedValue.Value as string)
            .OfType<string>()
            .ToHashSet();

    public static TheoryData<string> MomentNames() => [.. Journeys.Select(j => j.ToString())];

    private static Moment Find(string name) => Journeys.Single(j => j.ToString() == name);

    [Theory]
    [MemberData(nameof(MomentNames))]
    public void Every_moment_is_an_API_operation(string moment)
    {
        var m = Find(moment);
        var operations = typeof(IClubApi).GetMethods().Select(x => x.Name).ToHashSet();
        Assert.True(m.Api.Length > 0 || m.NoToolBecause is not null, $"{m} names no API operation.");
        Assert.All(m.Api, op => Assert.True(operations.Contains(op), $"{m}: IClubApi has no {op}."));
    }

    [Theory]
    [MemberData(nameof(MomentNames))]
    public void Every_moment_is_on_the_screens_or_says_why_not(string moment)
    {
        var m = Find(moment);
        if (m.Screen is null)
        {
            Assert.False(string.IsNullOrWhiteSpace(m.NoScreenBecause), $"{m} has no screen and no reason.");
            return;
        }

        Assert.True(Routes().Contains(m.Screen), $"{m}: no page has the route {m.Screen}.");
    }

    [Theory]
    [MemberData(nameof(MomentNames))]
    public void Every_moment_is_in_the_MCP_server_or_says_why_not(string moment)
    {
        var m = Find(moment);
        if (m.Tools.Length == 0)
        {
            Assert.False(string.IsNullOrWhiteSpace(m.NoToolBecause), $"{m} has no MCP tool and no reason.");
            return;
        }

        var tools = Tools();
        Assert.All(m.Tools, t => Assert.True(tools.Contains(t), $"{m}: no .Mcp project has the tool {t}."));
    }

    [Fact]
    public void Every_page_is_a_journey_moment()
    {
        var named = Journeys.Select(j => j.Screen).OfType<string>().Concat(PagesWithoutAMoment.Keys).ToHashSet();
        var stray = Routes().Where(r => !named.Contains(r)).ToList();
        Assert.True(stray.Count == 0, $"Pages no journey moment names: {string.Join(", ", stray)}. Add each to ParityTests.Journeys with its MCP tool.");
    }

    [Fact]
    public void Every_MCP_tool_is_a_journey_moment()
    {
        var named = Journeys.SelectMany(j => j.Tools).ToHashSet();
        var stray = Tools().Where(t => !named.Contains(t)).ToList();
        Assert.True(stray.Count == 0, $"MCP tools no journey moment names: {string.Join(", ", stray)}. Add each to ParityTests.Journeys.");
    }
}
