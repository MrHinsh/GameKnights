using GameKnights.Screens;

namespace GameKnights.Tests.Integration;

/// <summary>#45: a change heard while a page is reading is put into the answer, which may be from before it.</summary>
public class ChangesWhileReadingTests
{
    private readonly NewestAnswer _reads = new();
    private readonly ChangesWhileReading<string> _changes;

    public ChangesWhileReadingTests() => _changes = new(_reads);

    private static string Put(string read, string change) => read + change;

    [Fact]
    public void A_change_heard_while_reading_goes_into_the_answer_once()
    {
        var asked = _reads.Ask();
        _changes.Heard("+1");
        _changes.Heard("+2");
        Assert.True(_reads.Take(asked));
        Assert.Equal("night+1+2", _changes.Into("night", Put));
        Assert.Equal("night", _changes.Into("night", Put));
    }

    [Fact]
    public void A_change_heard_with_nothing_being_read_is_not_kept()
    {
        _changes.Heard("+1");
        _reads.Take(_reads.Ask());
        Assert.Equal("night", _changes.Into("night", Put));
    }

    [Fact]
    public void A_change_is_kept_until_the_last_answer_on_its_way_has_come()
    {
        var (first, second) = (_reads.Ask(), _reads.Ask());
        _changes.Heard("+1");
        Assert.True(_reads.Take(first));
        Assert.Equal("first+1", _changes.Into("first", Put));
        Assert.True(_reads.Take(second));
        Assert.Equal("second+1", _changes.Into("second", Put));
    }

    [Fact]
    public void Until_something_is_read_a_failure_leaves_the_place_of_an_earlier_answer_and_the_changes_heard_go_into_it()
    {
        var (first, second) = (_reads.Ask(), _reads.Ask());
        _changes.Heard("+1");
        Assert.True(_reads.Take(second, read: false));
        Assert.True(_reads.Take(first));
        Assert.Equal("first+1", _changes.Into("first", Put));
        Assert.False(_reads.Waiting);
    }

    [Fact]
    public void Once_something_is_read_a_later_failure_is_the_newest_answer()
    {
        _reads.Take(_reads.Ask());
        var (late, refused) = (_reads.Ask(), _reads.Ask());
        Assert.True(_reads.Take(refused, read: false));
        Assert.False(_reads.Take(late));
    }

    [Fact]
    public void One_the_answer_has_no_place_for_is_left_out_and_those_before_a_new_reading_are_forgotten()
    {
        var asked = _reads.Ask();
        _changes.Heard("+gone");
        _changes.Forget();
        _changes.Heard("+nobody");
        _changes.Heard("+1");
        _reads.Take(asked);
        Assert.Equal("night+1", _changes.Into("night", (read, change) => change == "+nobody" ? null : read + change));
    }
}
