using GameKnights.GameNights.Contracts;
using GameKnights.Seating.Contracts;

namespace GameKnights.Api.Screens;

/// <summary>
/// A club's history written as past nights (FR-052): each night before today becomes a closed night with its
/// tables published, through GameNights' and Seating's own ports. Shared by the club import and the scenario
/// seed. Running it again adds nothing twice: a date that already has a night keeps it, and that night only
/// gets the file's tables when it has none published (a night opened by its series, or left unpublished), or when
/// every table it has published is one of the file's (same game and host): then it ends up exactly as in the file.
/// </summary>
public sealed class PastNightsHistory(IRecordPastNights pastNights, IRecordPastTables pastTables, ISeatingQueries seating)
{
    /// <summary>One night of the history: its date, its start, its tables as they ran, the series it belongs to, if any, and its own close and venue when they differ from the club's.</summary>
    public sealed record Night(
        DateOnly Date, IReadOnlyList<PastTable> Tables, Guid? SeriesId, string? SeriesName, TimeOnly Start, TimeOnly? Close = null, string? Venue = null);

    /// <summary>What a run added and kept; a dry run counts the same and changes nothing.</summary>
    public sealed record Outcome(int NightsAdded, int NightsSkipped, int TablesAdded, int TablesSkipped, IReadOnlyList<string> Warnings);

    public async Task<Outcome> WriteAsync(
        IEnumerable<Night> history, TimeOnly close, string venue, DateOnly today, PersonId organiser, bool dry, CancellationToken ct)
    {
        int nightsAdded = 0, nightsSkipped = 0, tablesAdded = 0, tablesSkipped = 0;
        var warnings = new List<string>();
        foreach (var night in history.OrderBy(n => n.Date))
        {
            if (night.Date >= today)
            {
                warnings.Add($"{night.Date:yyyy-MM-dd} is not in the past, so it is not history; left out.");
                continue;
            }

            var tables = night.Tables;
            var onDate = await pastNights.GetOnDateAsync(night.Date, ct);
            if (onDate.Count > 0)
            {
                nightsSkipped++;
                var kept = onDate.FirstOrDefault(n => n.Status != GameNightStatusDto.Cancelled);
                if (tables.Count == 0 || kept is null)
                {
                    continue;
                }

                var published = await seating.GetPublishedAsync(kept.Id, ct) ?? [];
                if (published.Count > 0)
                {
                    if (!AllAmong(published, tables))
                    {
                        tablesSkipped += tables.Count;
                        warnings.Add($"{night.Date:yyyy-MM-dd} already has {published.Count} published tables, which are kept, so the file's {tables.Count} tables were not added.");
                        continue;
                    }

                    if (published.Count == tables.Count)
                    {
                        tablesSkipped += tables.Count;
                        continue;
                    }
                }

                if (!dry)
                {
                    var filled = await pastTables.RecordAsync(kept.Id, tables, organiser, ct);
                    if (!filled.IsSuccess)
                    {
                        warnings.Add($"The tables of {night.Date:yyyy-MM-dd} were left out: {filled.Refusal!.Message}");
                        continue;
                    }
                }

                tablesAdded += tables.Count - published.Count;
                tablesSkipped += published.Count;
                if (published.Count > 0)
                {
                    warnings.Add($"{night.Date:yyyy-MM-dd}: added {tables.Count - published.Count} tables beside the {published.Count} already published");
                }

                continue;
            }

            if (dry)
            {
                nightsAdded++;
                tablesAdded += tables.Count;
                continue;
            }

            var attendees = tables.SelectMany(x => x.Seats.Prepend(x.Host)).Distinct().ToList();
            var recorded = await pastNights.RecordAsync(
                new PastNight(night.Date, night.Start, night.Close ?? close, night.Venue ?? venue, tables.Count, attendees, night.SeriesId, night.SeriesName), organiser, ct);
            if (!recorded.IsSuccess)
            {
                warnings.Add($"{night.Date:yyyy-MM-dd} was left out: {recorded.Refusal!.Message}");
                continue;
            }

            nightsAdded++;
            if (tables.Count > 0)
            {
                var seated = await pastTables.RecordAsync(recorded.Value!.Id, tables, organiser, ct);
                if (seated.IsSuccess)
                {
                    tablesAdded += tables.Count;
                }
                else
                {
                    warnings.Add($"The tables of {night.Date:yyyy-MM-dd} were left out: {seated.Refusal!.Message}");
                }
            }
        }

        return new Outcome(nightsAdded, nightsSkipped, tablesAdded, tablesSkipped, warnings);
    }

    /// <summary>Whether every published table is one of the file's, each matched once by game and host.</summary>
    private static bool AllAmong(IReadOnlyList<TableDto> published, IReadOnlyList<PastTable> file)
    {
        var left = file.Select(t => (t.GameId, t.Host)).ToList();
        return published.All(t => left.Remove((t.GameId, t.Host)));
    }
}
