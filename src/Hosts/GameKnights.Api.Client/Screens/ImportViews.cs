namespace GameKnights.Api.Client.Screens;

/// <summary>
/// What an import added, or would add on a dry run, kind by kind, with what it skipped because it was
/// already there and anything it could not bring in. CurrentNight is this week's night, when the file has one.
/// </summary>
public sealed record ImportSummaryView(
    bool DryRun,
    bool ClubSettingsApplied,
    IReadOnlyList<ImportCountView> Counts,
    IReadOnlyList<string> Warnings,
    Guid? CurrentNightId,
    DateOnly? CurrentNightDate);

/// <summary>One kind of thing (members, games, past nights, ...): how many were added and how many were already there.</summary>
public sealed record ImportCountView(string Kind, int Added, int Skipped);

/// <summary>
/// An organiser's last import, as the page shows it after a reload or a dropped connection: State is
/// running, done or failed; Summary is there once done, Error once failed.
/// </summary>
public sealed record ImportRunView(string State, bool DryRun, DateTimeOffset StartedAt, ImportSummaryView? Summary, string? Error);
