namespace GameKnights.Api.Client.Screens;

/// <summary>The result of a test email: where it went, whether the mail server took it, and what to do next.</summary>
public sealed record EmailTestView(string To, bool Sent, string Message);
