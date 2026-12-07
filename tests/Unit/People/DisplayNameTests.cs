using BoardGameClub.People.Application;
using BoardGameClub.People.Contracts;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;
using BoardGameClub.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace BoardGameClub.Tests.Unit.People;

public class DisplayNameTests
{
    private readonly InMemoryPeople _people = new();
    private readonly AddNameOnlyMember _add;

    public DisplayNameTests() => _add = new AddNameOnlyMember(_people, new FakeTimeProvider());

    private Task<Result<PersonSummary>> Add(string name) => _add.AddAsync(name, null, Channel.OpenLink, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_new_name_is_added_and_announced()
    {
        var added = await Add("  Sam   Smith ");

        Assert.True(added.IsSuccess);
        Assert.Equal("Sam Smith", added.Value!.DisplayName);
        Assert.IsType<NameOnlyMemberAdded>(Assert.Single(_people.Events.Events));
    }

    [Theory]
    [InlineData("Sam")]
    [InlineData("sam")]
    [InlineData(" SAM ")]
    public async Task A_name_already_used_is_refused_and_asks_for_an_initial(string again)
    {
        await Add("Sam");

        var second = await Add(again);

        Assert.False(second.IsSuccess);
        Assert.Equal("name-taken", second.Refusal!.Code);
        Assert.Contains("initial", second.Refusal.Message, StringComparison.Ordinal);
        Assert.Single(_people.All);
    }

    [Fact]
    public async Task Adding_an_initial_makes_the_name_distinct()
    {
        await Add("Sam");

        Assert.True((await Add("Sam B")).IsSuccess);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task An_empty_name_is_refused(string name) =>
        Assert.Equal("name-required", (await Add(name)).Refusal!.Code);

    [Fact]
    public async Task A_name_over_40_characters_is_refused() =>
        Assert.Equal("name-too-long", (await Add(new string('a', 41))).Refusal!.Code);
}
