using GamesLane.Server.Games.Mancala;

namespace GamesLane.Server.Tests;

public class MancalaGameTests
{
    [Fact]
    public void Sowing_into_own_store_grants_another_turn()
    {
        var game = new MancalaGame();

        Assert.True(game.TrySow(0, 2, out var error), error);

        Assert.Equal([4, 4, 0, 5, 5, 5], game.Bowls.Take(6));
        Assert.Equal(1, game.Bowls[6]);
        Assert.Equal(0, game.CurrentTurn);
    }

    [Fact]
    public void Skips_the_opponents_store_and_passes_the_turn()
    {
        var game = new MancalaGame();

        Assert.True(game.TrySow(0, 5, out var error), error);

        Assert.Equal([4, 4, 4, 4, 4, 0], game.Bowls.Take(6));
        Assert.Equal([5, 5, 5, 4, 4, 4], game.Bowls.Skip(7).Take(6));
        Assert.Equal(0, game.Bowls[13]);
        Assert.Equal(1, game.CurrentTurn);
    }

    [Fact]
    public void Rejects_empty_pits_and_out_of_turn_moves()
    {
        var game = new MancalaGame();

        Assert.False(game.TrySow(1, 0, out _));
        Assert.True(game.TrySow(0, 2, out _));
        Assert.False(game.TrySow(0, 2, out _));
        Assert.False(game.TrySow(0, 6, out _));
    }

    [Fact]
    public void Captures_seeds_from_the_opposite_pit()
    {
        var game = new MancalaGame();
        foreach (var (seat, pit) in new[] { (0, 0), (1, 0), (0, 1), (0, 2), (1, 0), (0, 3), (1, 0), (0, 4), (1, 0) })
        {
            Assert.True(game.TrySow(seat, pit, out var error), error);
        }

        var storeBeforeCapture = game.Bowls[6];
        var oppositeSeeds = game.Bowls[12];
        var seedsSown = game.Bowls[5];
        var ownStoreSeeds = (seedsSown + 12) / 13;
        Assert.True(game.TrySow(0, 5, out var captureError), captureError);

        Assert.True(game.Bowls[6] >= storeBeforeCapture + oppositeSeeds + 1 + ownStoreSeeds);
        Assert.Equal(0, game.Bowls[0]);
        Assert.Equal(0, game.Bowls[12]);
    }

    [Fact]
    public void A_full_game_sweeps_the_remaining_seeds()
    {
        var game = new MancalaGame();
        var moves = 0;

        while (!game.IsOver && moves++ < 500)
        {
            var start = game.CurrentTurn == 0 ? 0 : 7;
            var pit = Enumerable.Range(start, 6).First(index => game.Bowls[index] > 0) - start;
            Assert.True(game.TrySow(game.CurrentTurn, pit, out var error), error);
        }

        Assert.True(game.IsOver);
        Assert.Equal(48, game.Bowls[6] + game.Bowls[13]);
        Assert.All(game.Bowls.Where((_, index) => index != 6 && index != 13), seeds => Assert.Equal(0, seeds));
    }
}
