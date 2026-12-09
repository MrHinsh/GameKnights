namespace GameKnights.GameNights.Contracts;

/// <summary>A night's open link as organisers control it.</summary>
public sealed record OpenLinkControlView(Guid GameNightId, DateOnly Date, string Link, bool Closed);
