using GameKnights.People.Contracts;
using GameKnights.People.Domain;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// #113: a person's own night presentation (data-model.md Person.NightPresentation). Null means the club's Default view;
/// a merge keeps the account's value if it has one, else takes the name-only member's.
/// </summary>
public class PersonNightPresentationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

    private static Person NameOnly(string name) => Person.CreateNameOnly(name, Now).Value!;

    private static Person Account(string name) =>
        Person.CreateAccount(name, $"{name.ToLowerInvariant().Replace(' ', '.')}@example.com", new SignInIdentity("test", name), Now).Value!;

    [Fact]
    public void A_new_person_has_no_view_of_their_own_so_the_club_default_applies()
    {
        Assert.Null(NameOnly("Sam").NightPresentation);
        Assert.Null(Account("Ann").NightPresentation);
    }

    [Theory]
    [InlineData(NightPresentation.WholeNight)]
    [InlineData(NightPresentation.Guided)]
    public void A_person_sets_their_own_view(NightPresentation view)
    {
        var sam = NameOnly("Sam");

        Assert.Null(sam.SetNightPresentation(view));

        Assert.Equal(view, sam.NightPresentation);
    }

    [Fact]
    public void Clearing_the_view_goes_back_to_the_club_default()
    {
        var sam = NameOnly("Sam");
        sam.SetNightPresentation(NightPresentation.Guided);

        Assert.Null(sam.SetNightPresentation(null));

        Assert.Null(sam.NightPresentation);
    }

    [Fact]
    public void An_unknown_view_is_refused()
    {
        var sam = NameOnly("Sam");

        Assert.Equal("presentation-unknown", sam.SetNightPresentation((NightPresentation)42)!.Code);
        Assert.Null(sam.NightPresentation);
    }

    [Fact]
    public void A_merge_keeps_the_accounts_own_view()
    {
        var sam = NameOnly("Sam");
        var account = Account("Sam B");
        sam.SetNightPresentation(NightPresentation.WholeNight);
        account.SetNightPresentation(NightPresentation.Guided);

        Assert.Null(Person.Merge(sam, account));

        Assert.Equal(NightPresentation.Guided, account.NightPresentation);
    }

    [Fact]
    public void A_merge_takes_the_name_only_members_view_when_the_account_has_none()
    {
        var sam = NameOnly("Sam");
        var account = Account("Sam B");
        sam.SetNightPresentation(NightPresentation.Guided);

        Assert.Null(Person.Merge(sam, account));

        Assert.Equal(NightPresentation.Guided, account.NightPresentation);
    }

    [Fact]
    public void A_refused_merge_changes_no_view()
    {
        var sam = NameOnly("Sam");
        var dan = NameOnly("Dan");
        sam.SetNightPresentation(NightPresentation.Guided);

        Assert.NotNull(Person.Merge(sam, dan));

        Assert.Null(dan.NightPresentation);
    }

    [Fact]
    public void A_claim_carries_the_view_like_a_merge()
    {
        var sam = NameOnly("Sam");
        var account = Account("Sam B");
        sam.SetNightPresentation(NightPresentation.Guided);

        Assert.Null(account.AnswerClaimStep(sam, Now));

        Assert.Equal(NightPresentation.Guided, account.NightPresentation);
    }
}
