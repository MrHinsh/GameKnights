using GameKnights.Host.Links;
using GameKnights.Membership.Contracts;
using GameKnights.SharedKernel;
using Microsoft.Extensions.Configuration;

namespace GameKnights.Tests.Integration;

/// <summary>The addresses the host puts into messages.</summary>
public class MessageLinksTests
{
    /// <summary>The "You have a place" message opens the night on its Night page, where the person can withdraw (#113).</summary>
    [Fact]
    public async Task The_place_on_a_night_link_opens_the_night_page_through_the_club_link()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Site:BaseUrl"] = "https://club.test/" })
            .Build();
        var night = GameNightId.New();

        var link = await new MessageLinks(config, new OneToken()).PlaceOnNightLinkAsync(night, TestContext.Current.CancellationToken);

        Assert.Equal($"https://club.test/n/club%2Btoken/nights/{night.Value}?view=guided", link);
    }

    private sealed class OneToken : IClubLink
    {
        public Task<string> GetTokenAsync(CancellationToken ct) => Task.FromResult("club+token");
        public Task<Result<string>> GetAsync(PersonId organiser, CancellationToken ct) => throw new NotSupportedException();
        public Task<Result<string>> ResetAsync(PersonId organiser, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsCurrentAsync(string token, CancellationToken ct) => throw new NotSupportedException();
        public Task<Result<RoleDto>> JoinAsync(string token, PersonId person, CancellationToken ct) => throw new NotSupportedException();
    }
}
