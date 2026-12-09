using GameKnights.GameNights.Application;
using GameKnights.GameNights.Domain;
using GameKnights.Membership.Contracts;
using GameKnights.People.Domain;
using GameKnights.SharedKernel;
using GameKnights.SharedKernel.Events;
using GameKnights.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace GameKnights.Tests.Unit.GameNights;

/// <summary>Registering through the club link (channel OpenLink): name-only members only.</summary>
public class OpenLinkTests
{
    private readonly InMemoryPeople _people = new();
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    private readonly GameNight _night = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(18, 30), new TimeOnly(23, 0), "Hall", 4, 20);
    private readonly RegisterUseCase _register;
    private readonly PersonId _organiser;

    public OpenLinkTests()
    {
        _nights.Add(_night);
        _register = new RegisterUseCase(_nights, _people, _membership, _clock);
        var organiser = Person.CreateAccount("Alex", "alex@example.test", new SignInIdentity("dev", "alex"), _clock.GetUtcNow()).Value!;
        _people.Add(organiser);
        _organiser = organiser.Id;
        _membership.Roles[_organiser] = RoleDto.Organiser;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private PersonId NameOnly(string name)
    {
        var p = Person.CreateNameOnly(name, _clock.GetUtcNow()).Value!;
        _people.Add(p);
        return p.Id;
    }

    [Fact]
    public async Task A_name_only_member_registers_through_the_club_link()
    {
        var frankie = NameOnly("Frankie");

        var result = await _register.RegisterAsync(_night.Id, frankie, null, Channel.OpenLink, Ct);

        Assert.True(result.IsSuccess);
        Assert.True(_night.IsRegistered(frankie));
    }

    [Fact]
    public async Task An_account_holder_is_refused_on_the_club_link()
    {
        var result = await _register.RegisterAsync(_night.Id, _organiser, null, Channel.OpenLink, Ct);

        Assert.Equal("account-holder", result.Refusal!.Code);
        Assert.Contains("sign in", result.Refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_withdrawn_name_only_member_can_come_back()
    {
        var frankie = NameOnly("Frankie");
        await _register.RegisterAsync(_night.Id, frankie, null, Channel.OpenLink, Ct);

        Assert.True((await _register.WithdrawAsync(_night.Id, frankie, null, Channel.OpenLink, Ct)).IsSuccess);
        Assert.False(_night.IsRegistered(frankie));
        Assert.True((await _register.RegisterAsync(_night.Id, frankie, null, Channel.OpenLink, Ct)).IsSuccess);
    }
}
