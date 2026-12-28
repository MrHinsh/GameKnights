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
