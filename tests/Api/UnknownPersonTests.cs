using System.Net;
using GameKnights.Selection.Contracts;

namespace GameKnights.Tests.Api;

/// <summary>
/// An organiser can sign up or vote for anyone the club knows, never for a person id it doesn't: that answered 200
/// and counted a ghost among the night's sign-ups.
/// </summary>
public sealed class UnknownPersonTests(ApiApp app) : IClassFixture<ApiApp>
{
    private string N => $"/api/game-nights/{app.Night.Value}";

    [Fact]
    public async Task An_organiser_cannot_sign_up_or_vote_for_someone_the_club_does_not_know()
    {
        var nobody = Guid.NewGuid();
        await app.Organiser.Put($"{N}/registrations/{nobody}", new { registered = true }).Refused(HttpStatusCode.NotFound, "person-not-found");
        // So they cannot vote either: only someone coming has a ballot.
        await app.Organiser.Put($"{N}/ballots/{nobody}", new BallotInput([], [], [])).Refused(HttpStatusCode.Conflict, "not-registered");
    }
}
