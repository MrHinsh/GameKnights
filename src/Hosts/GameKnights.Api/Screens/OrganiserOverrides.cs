using GameKnights.Api.Auth;
using GameKnights.GameNights.Contracts;
using GameKnights.Selection.Contracts;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Api.Client;

namespace GameKnights.Api.Screens;

/// <summary>
/// Organisers change anyone's registration or votes at any time, after deadlines and publishing too
/// (FR-027). Each change goes through the same use case as the member's own, on the Proxy channel,
/// so it is marked as proxy and written to the audit trail (FR-031).
/// </summary>
public sealed class OrganiserOverrides(IRegister register, WithdrawFromNightScreen withdraw, IRankOfferedGames rank, CurrentMember current)
{
    public async Task<ApiResult<bool>> SetRegistrationAsync(GameNightId night, PersonId person, bool registered, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return ApiResult<bool>.Fail("organisers-only", "Sign in as an organiser to change registrations.");
        }

        if (registered)
        {
            var r = await register.RegisterAsync(night, person, organiser, Channel.Proxy, ct);
            return r.IsSuccess || r.Refusal!.Code == "already-registered" ? ApiResult<bool>.Success(true) : OpenLinkScreen.Fail<bool>(r.Refusal!);
        }

        // An organiser can withdraw a host, but not themself while hosting (FR-009, 409 hosting).
        var w = await withdraw.WithdrawAsync(night, person, organiser, Channel.Proxy, ct);
        return w.IsSuccess ? ApiResult<bool>.Success(false) : OpenLinkScreen.Fail<bool>(w.Refusal!);
    }

    public async Task<ApiResult<BallotView>> SetBallotAsync(GameNightId night, PersonId person, BallotInput input, CancellationToken ct)
    {
        if (await current.GetPersonIdAsync() is not { } organiser)
        {
            return ApiResult<BallotView>.Fail("organisers-only", "Sign in as an organiser to change votes.");
        }

        var result = await rank.CastAsync(
            night, person,
            input.Ranks.Select(g => new GameId(g)).ToList(),
            input.Ok.Select(g => new GameId(g)).ToList(),
            input.No.Select(g => new GameId(g)).ToList(),
            organiser, Channel.Proxy, ct, TeachAnswers.Parse(input.Teach));
        if (!result.IsSuccess)
        {
            return OpenLinkScreen.Fail<BallotView>(result.Refusal!);
        }

        var b = result.Value!;
        return ApiResult<BallotView>.Success(new BallotView(
            b.PersonId.Value, b.Ranks.Select(g => g.Value).ToList(), b.Ok.Select(g => g.Value).ToList(), b.No.Select(g => g.Value).ToList(), b.UpdatedAt, TeachAnswers.ToText(b.Teach), Places: b.Places?.Select(g => g.Value).ToList()));
    }
}
