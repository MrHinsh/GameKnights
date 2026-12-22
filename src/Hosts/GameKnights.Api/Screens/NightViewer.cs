using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Who is looking at a night, and which view it opens in (#113, research R3): the signed-in person, else the name-only
/// member the current club-link cookie remembers, whether the browser called directly or the web host sealed the name for
/// a screen's call (<see cref="MemberAsking"/>). Their own Democracy view comes first, else the club's Default view.
/// No unsealed person id is ever taken from the request.
/// </summary>
public sealed class NightViewer(ICurrentMember current, MemberAsking asking, IClubLink clubLink, IPeopleQueries people, IDemocracyViews views)
{
    public const string SignInOrNameRequired = "sign-in-or-name-required";

    /// <summary>The signed-in person, else the name-only member the current club-link cookie remembers.</summary>
    public async Task<PersonId?> CallerAsync(CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is { } signedIn)
        {
            return signedIn;
        }

        if (asking.Remembered() is var (remembered, link) && await clubLink.IsCurrentAsync(link, ct)
            && await people.GetAsync(new PersonId(remembered), ct) is { Kind: PersonKindDto.NameOnly })
        {
            return new PersonId(remembered);
        }

        return null;
    }

    /// <summary>The view a Democracy night opens in for this person: their own, else the club's Default view.</summary>
    public async Task<DemocracyView> EffectiveViewAsync(PersonId? person, ClubSettingsDto settings, CancellationToken ct) =>
        person is { } p && await views.GetAsync(p, ct) is { } own ? own : settings.DemocracyDefaultView;

    /// <summary>Set the caller's own view (My account, or the view line). With no known person: sign-in-or-name-required.</summary>
    public async Task<ApiResult<bool>> SetMyViewAsync(string? view, CancellationToken ct)
    {
        if (await CallerAsync(ct) is not { } me)
        {
            return ApiResult<bool>.Fail(SignInOrNameRequired, "Give your name through the club link, or sign in, to keep your view.");
        }

        if (view is null || !Enum.GetNames<DemocracyView>().Contains(view) || !Enum.TryParse<DemocracyView>(view, out var chosen))
        {
            return ApiResult<bool>.Fail(Refuse.Invalid("view-invalid", "Choose Sheet view or Night page."));
        }

        var saved = await views.SetAsync(me, chosen, ct);
        return saved.IsSuccess ? ApiResult<bool>.Success(true) : ApiResult<bool>.Fail(saved.Refusal!);
    }
}
