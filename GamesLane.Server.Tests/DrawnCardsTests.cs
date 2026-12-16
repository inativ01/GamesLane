using GamesLane.Server.Games;

namespace GamesLane.Server.Tests;

public class DrawnCardsTests
{
    [Fact]
    public void Cards_stay_marked_until_the_player_acts_after_another_player()
    {
        var drawn = new DrawnCards<string>();
        drawn.Acting(0);
        drawn.Add(0, "7♥");
        drawn.Acting(0);
        drawn.Add(0, "8♥");
        Assert.Equal(["7♥", "8♥"], drawn.Of(0));

        drawn.Acting(1);
        Assert.Equal(["7♥", "8♥"], drawn.Of(0));
        drawn.Acting(0);
        Assert.Empty(drawn.Of(0));
    }

    [Fact]
    public void Cards_got_after_another_player_acted_replace_the_earlier_ones()
    {
        var drawn = new DrawnCards<string>();
        drawn.Add(2, "7♥");
        drawn.Acting(1);
        drawn.Add(2, "9♣");

        Assert.Equal(["9♣"], drawn.Of(2));
        Assert.Empty(drawn.Of(5));
    }

    [Fact]
    public void Cards_given_by_another_player_go_at_the_player_s_next_action()
    {
        var drawn = new DrawnCards<string>();
        drawn.Add(1, "2♣");
        drawn.Acting(0);
        drawn.Give(1, ["7♥", "8♥"]);
        Assert.Equal(["7♥", "8♥"], drawn.Of(1));

        drawn.Acting(1);
        Assert.Empty(drawn.Of(1));
    }

    [Fact]
    public void Only_the_cards_still_in_hand_count_each_copy_once_and_a_new_deal_clears_them()
    {
        var drawn = new DrawnCards<string>();
        drawn.Add(0, "R7");
        drawn.Add(0, "R7");
        drawn.Add(0, "B2");

        Assert.Equal(["R7", "B2"], drawn.In(0, ["B2", "R7", "G1"]));
        drawn.Remove(0, "R7");
        Assert.Equal(["R7", "B2"], drawn.Of(0));
        drawn.Add(1, "Q♠");
        drawn.Clear(0);
        Assert.Empty(drawn.Of(0));
        Assert.Equal(["Q♠"], drawn.Of(1));
        drawn.Clear();
        Assert.Empty(drawn.Of(0));
    }
}
