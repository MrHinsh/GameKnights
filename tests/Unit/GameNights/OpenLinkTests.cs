using BoardGameClub.GameNights.Application;
using BoardGameClub.GameNights.Domain;
using BoardGameClub.Membership.Contracts;
using BoardGameClub.People.Domain;
using BoardGameClub.SharedKernel;
using BoardGameClub.SharedKernel.Events;
using BoardGameClub.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace BoardGameClub.Tests.Unit.GameNights;

public class OpenLinkTests
{
    private readonly InMemoryPeople _people = new();
    private readonly InMemoryGameNights _nights = new();
    private readonly FakeMembership _membership = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero));
    private readonly PlainLinks _links = new();
    private readonly GameNight _night = GameNight.Schedule(new DateOnly(2026, 12, 14), new TimeOnly(18, 30), new TimeOnly(23, 0), "Hall", 4, 20);
    private readonly RegisterUseCase _register;
    private readonly ManageOpenLink _manage;
    private readonly GameNightQueries _queries;
    private readonly PersonId _organiser;

    public OpenLinkTests()
    {
        _nights.Add(_night);
        _register = new RegisterUseCase(_nights, _people, _membership, _clock);
        _manage = new ManageOpenLink(_nights, _membership, _links, _clock);
        _queries = new GameNightQueries(_nights, _links, _membership, _clock);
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
    public async Task A_name_only_member_registers_through_the_open_link()
    {
        var frankie = NameOnly("Frankie");

        var result = await _register.RegisterAsync(_night.Id, frankie, null, Channel.OpenLink, Ct);

        Assert.True(result.IsSuccess);
        Assert.True(_night.IsRegistered(frankie));
    }

    [Fact]
    public async Task An_account_holder_is_refused_on_the_open_link()
    {
        var result = await _register.RegisterAsync(_night.Id, _organiser, null, Channel.OpenLink, Ct);

        Assert.Equal("account-holder", result.Refusal!.Code);
        Assert.Contains("sign in", result.Refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_closed_link_refuses_registration_and_withdrawal()
    {
        var frankie = NameOnly("Frankie");
        await _register.RegisterAsync(_night.Id, frankie, null, Channel.OpenLink, Ct);
        await _manage.CloseAsync(_night.Id, _organiser, Ct);

        Assert.Equal("open-link-closed", (await _register.RegisterAsync(_night.Id, NameOnly("Gus"), null, Channel.OpenLink, Ct)).Refusal!.Code);
        Assert.Equal("open-link-closed", (await _register.WithdrawAsync(_night.Id, frankie, null, Channel.OpenLink, Ct)).Refusal!.Code);
    }

    [Fact]
    public async Task A_replaced_link_stops_working_and_the_new_one_works()
    {
        var old = await _queries.GetOpenLinkTokenAsync(_night.Id, Ct);

        var fresh = await _manage.ReplaceAsync(_night.Id, _organiser, Ct);

        Assert.Equal("link-replaced", (await _queries.ResolveOpenLinkAsync(old, Ct)).Refusal!.Code);
        Assert.True((await _queries.ResolveOpenLinkAsync(fresh.Value!, Ct)).IsSuccess);
    }

    [Fact]
    public async Task A_tampered_link_is_refused() =>
        Assert.Equal("link-invalid", (await _queries.ResolveOpenLinkAsync("not-a-link", Ct)).Refusal!.Code);

    [Fact]
    public async Task Only_organisers_change_the_link()
    {
        var frankie = NameOnly("Frankie");

        Assert.Equal("organisers-only", (await _manage.CloseAsync(_night.Id, frankie, Ct)).Refusal!.Code);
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
