using GameKnights.Api.Auth;
using GameKnights.Membership.Contracts;
using GameKnights.People.Contracts;
using GameKnights.SharedKernel;

namespace GameKnights.Api.Screens;

/// <summary>
/// Who is looking at a night, and how it is presented to them (#113): the signed-in person, else the name-only
/// member the current club-link cookie remembers, whether the browser called directly or the web host sealed the name for
/// a screen's call (<see cref="MemberAsking"/>). Their own choice comes first, else the club's.
/// No unsealed person id is ever taken from the request.
/// </summary>
public sealed class NightViewer(ICurrentMember current, MemberAsking asking, IClubLink clubLink, IPeopleQueries people, INightPresentations presentations, IMembershipQueries membership)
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

    /// <summary>How a Democracy night is presented to this person: as they chose, else as the club does.</summary>
    public async Task<NightPresentation> PresentationForAsync(PersonId? person, ClubSettingsDto settings, CancellationToken ct) =>
        person is { } p && await presentations.GetAsync(p, ct) is { } own ? own : settings.NightPresentation;

    /// <summary>How Democracy nights are presented to the caller, by the check <see cref="SetMineAsync"/> makes. With no known person: sign-in-or-name-required.</summary>
    public async Task<ApiResult<NightPresentationRequest>> GetMineAsync(CancellationToken ct) =>
        await CallerAsync(ct) is { } me
            ? ApiResult<NightPresentationRequest>.Success(new NightPresentationRequest(await PresentationForAsync(me, await membership.GetClubSettingsAsync(ct), ct)))
            : ApiResult<NightPresentationRequest>.Fail(SignInOrNameRequired, "Give your name through the club link, or sign in, to keep your view.");

    /// <summary>Set how Democracy nights are presented to the caller. With no known person: sign-in-or-name-required.</summary>
    public async Task<ApiResult<bool>> SetMineAsync(string? name, CancellationToken ct)
    {
        if (await CallerAsync(ct) is not { } me)
        {
            return ApiResult<bool>.Fail(SignInOrNameRequired, "Give your name through the club link, or sign in, to keep your view.");
        }

        if (NightPresentationName.Parse(name) is not { } chosen)
        {
            return ApiResult<bool>.Fail(Refuse.Invalid("presentation-unknown", "Choose Sheet view or Night page."));
        }

        var saved = await presentations.SetAsync(me, chosen, ct);
        return saved.IsSuccess ? ApiResult<bool>.Success(true) : ApiResult<bool>.Fail(saved.Refusal!);
    }
}
