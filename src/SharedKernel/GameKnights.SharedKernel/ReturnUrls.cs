namespace GameKnights.SharedKernel;

/// <summary>Where to go after signing in: only a path on this site, never another site.</summary>
public static class ReturnUrls
{
    public static string LocalOrHome(string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) || !returnUrl.StartsWith('/') || returnUrl.StartsWith("//", StringComparison.Ordinal) || returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            ? "/"
            : returnUrl;
}
