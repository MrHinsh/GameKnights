using GameKnights.Api.Client.Screens;

namespace GameKnights.Tests.Unit.People;

/// <summary>
/// How typed letters match club names for joining with one name field (FR-314-1, FR-101-4; data-model.md,
/// NameSuggestion): starts like a word of the name, ignoring case and accents; at least 2 letters; at most 8, best first.
/// </summary>
public class NameSuggestionTests
{
    private static readonly string[] Club = ["Sam Pike", "Samira Ode", "Pam Samson", "Zoë Ångström", "Alex Walker", "Tom"];

    private static List<string> Match(string typed) => NameSuggestions.Match(Club, n => n, typed).ToList();

    [Fact]
    public void A_name_matches_when_its_first_name_or_surname_starts_like_the_typed_letters()
    {
        Assert.Equal(["Sam Pike", "Samira Ode", "Pam Samson"], Match("sam"));
        Assert.Equal(["Sam Pike"], Match("pik"));
    }

    [Fact]
    public void Case_and_accents_are_ignored()
    {
        Assert.Equal(["Zoë Ångström"], Match("ZOE"));
        Assert.Equal(["Zoë Ångström"], Match("angs"));
    }

    [Fact]
    public void The_whole_name_typed_matches_and_a_name_starting_with_it_comes_first()
    {
        Assert.Equal(["Sam Pike"], Match("sam p"));
        Assert.Equal("Sam Pike", Match("Sa")[0]);
    }

    [Fact]
    public void Letters_in_the_middle_of_a_word_do_not_match()
    {
        Assert.Empty(Match("ike"));
        Assert.Empty(Match("om "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("s")]
    [InlineData(" s ")]
    public void Fewer_than_two_letters_is_too_short(string typed)
    {
        Assert.True(NameSuggestions.TooShort(typed));
    }

    [Fact]
    public void No_more_than_eight_come_back()
    {
        var many = Enumerable.Range(0, 20).Select(i => $"Sam {i:D2}").ToList();

        Assert.Equal(NameSuggestions.Max, NameSuggestions.Match(many, n => n, "sa").Count());
        Assert.Equal(8, NameSuggestions.Max);
    }

    [Fact]
    public void A_suggestion_holds_the_id_the_name_and_whether_they_came_before_only()
    {
        var properties = typeof(NameSuggestion).GetProperties().Select(p => p.Name).Order(StringComparer.Ordinal);

        Assert.Equal(["CameBefore", "Id", "Name"], properties);
    }
}
