namespace GameKnights.Api.Client.Screens;

/// <summary>What the club export would hold (board 28, T194), and the file it is saved as.</summary>
public sealed record ClubExportSummaryView(string FileName, int People, int Nights, int Series, int Games);
