namespace GameKnights.Api.Auth;

/// <summary>
/// Sends a browser to the screens' notice page (/notice/{code}), which says what happened in the club's
/// layout and theme. Only the code travels in the address; the page holds the wording.
/// </summary>
public static class Notice
{
    public static IResult Show(string code) => Results.Redirect($"/notice/{Uri.EscapeDataString(code)}");
}
