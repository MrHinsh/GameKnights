namespace GameKnights.GameNights.Contracts;

/// <summary>
/// The browser behind a screen's API call (FR-101-4). The screens call the API from the server, so without this every
/// browser would look like the server itself. The web host seals a key for the browser with the app's Data Protection
/// keys under <see cref="Purpose"/> and sends it in <see cref="Header"/>; the API trusts the header only when it opens
/// with those keys, so a direct caller cannot make one up. Used only to count calls against limits: it grants nothing.
/// </summary>
public static class ForwardedCaller
{
    public const string Header = "X-GameKnights-Caller";
    public const string Purpose = "GameKnights.ForwardedCaller.v1";

    /// <summary>How long a sealed key is accepted; each call seals a fresh one.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
}
