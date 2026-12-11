using GameKnights.People.Domain;

namespace GameKnights.Tests.Unit.People;

/// <summary>UX-0003 (FR-006a): the claim step suggests names close to the sign-in name and searches with a limit, never the whole list.</summary>
public class ClaimNameMatchingTests
{
    private static IReadOnlyList<string> Suggest(string signIn, params string[] names) => ClaimNameMatching.Suggest(names, n => n, signIn);

    private static IReadOnlyList<string> Search(string query, IEnumerable<string> names) => ClaimNameMatching.Search(names, n => n, query);

    [Fact]
    public void A_matching_first_name_comes_first_then_shared_words_then_close_spellings()
    {
        var found = Suggest("Samuel Brown", "Ann Brown", "Samuel", "Sam B", "Samual", "Zed");

        Assert.Equal(["Samuel", "Ann Brown", "Samual", "Sam B"], found);
    }

    [Fact]
    public void Names_with_nothing_in_common_are_not_suggested()
    {
        Assert.Empty(Suggest("Martin Hinshelwood", "Ann", "Bob", "Zed"));
    }

    [Fact]
    public void No_sign_in_name_suggests_nothing()
    {
        Assert.Empty(ClaimNameMatching.Suggest(["Ann"], n => n, null));
    }

    [Fact]
    public void At_most_five_suggestions()
    {
        var names = Enumerable.Range(1, 20).Select(i => $"Sam {i}").ToArray();

        Assert.Equal(ClaimNameMatching.SuggestionLimit, Suggest("Sam", names).Count);
        Assert.Equal(5, ClaimNameMatching.SuggestionLimit);
    }

    [Fact]
    public void Matching_ignores_case()
    {
        Assert.Equal(["SAM"], Suggest("sam smith", "SAM", "Bob"));
    }

    [Fact]
    public void Search_finds_names_containing_every_typed_word_starting_matches_first()
    {
        var found = Search("an", ["Joanna", "Ann Lee", "Bob", "Dan"]);

        Assert.Equal(["Ann Lee", "Dan", "Joanna"], found);
        Assert.Equal(["Ann Lee"], Search("ann l", ["Ann Lee", "Ann Moss", "Lee Ann"]).Take(1));
    }

    [Fact]
    public void Search_returns_at_most_eight()
    {
        var names = Enumerable.Range(1, 50).Select(i => $"Alex {i}");

        Assert.Equal(8, Search("alex", names).Count);
        Assert.Equal(8, ClaimNameMatching.SearchLimit);
    }

    [Fact]
    public void An_empty_search_returns_nothing_not_the_whole_list()
    {
        Assert.Empty(Search("  ", ["Ann", "Bob"]));
    }

    [Theory]
    [InlineData("sam", "sam", 0)]
    [InlineData("sam", "pam", 1)]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("", "abc", 3)]
    public void Edit_distance(string a, string b, int expected) => Assert.Equal(expected, ClaimNameMatching.EditDistance(a, b));
}
