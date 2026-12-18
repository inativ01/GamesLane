using GamesLane.Server.Games;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Speed;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class SpeedGameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static Card C(string text) => Card.Parse(text);

    // Unshuffled: clubs 2 to A, diamonds, hearts, spades.
    private static SpeedGame Unshuffled() => new(_ => { });

    private static void Start(SpeedGame game)
    {
        Assert.True(game.TryCall(0, Now, out var error), error);
        Assert.True(game.TryCall(1, Now, out error), error);
        Assert.True(game.Update(Now + SpeedRules.Countdown));
    }

    [Fact]
    public void Speed_deals_a_hand_of_five_a_draw_pile_and_two_side_piles_and_refills_the_hand()
    {
        var game = Unshuffled();
        Assert.Equal(SpeedPhase.Ready, game.Phase);
        Assert.Equal(["2♣", "3♣", "4♣", "5♣", "6♣"], game.Hand(0).Select(c => c.ToString()));
        Assert.Equal((15, 6, 6, 20), (game.DrawCount(0), game.SideCount(0), game.SideCount(1), game.CardCount(1)));
        Assert.False(game.TryPlay(0, C("2♣"), 0, out var error));
        Assert.Equal("Call Flip to start", error);

        Start(game);
        Assert.Equal(("8♠", "A♠"), (game.Centre(0)[^1].ToString(), game.Centre(1)[^1].ToString()));
        Assert.Equal((5, 5), (game.SideCount(0), game.SideCount(1)));
        Assert.False(game.TryPlay(0, C("9♦"), 0, out error));
        Assert.Equal("You do not have that card", error);
        Assert.False(game.TryPlay(0, C("2♣"), 0, out error));
        Assert.Equal("Play a card one rank above or below the top card", error);
        Assert.True(game.TryPlay(0, C("2♣"), 1, out error), error);
        Assert.Equal(new SpeedPlay(0, C("2♣"), 1), game.LastPlay);
        Assert.Equal(["3♣", "4♣", "5♣", "6♣", "8♦"], game.Hand(0).Select(c => c.ToString()));
        Assert.Equal((14, 19, 1), (game.DrawCount(0), game.CardCount(0), game.Actions));
        Assert.True(game.TryPlay(1, C("9♦"), 0, out error), error);
    }

    [Fact]
    public void Flip_can_be_called_while_playing_only_when_nobody_can_play()
    {
        var game = Unshuffled();
        Assert.True(game.TryCall(0, Now, out _));
        Assert.False(game.TryCall(0, Now, out var error));
        Assert.Equal("Waiting for the other player", error);
        Assert.True(game.TryCall(1, Now.AddSeconds(1), out _));
        Assert.Equal((SpeedPhase.Countdown, Now.AddSeconds(4)), (game.Phase, game.FlipAt));
        Assert.False(game.TryPlay(0, C("2♣"), 1, out error));
        Assert.Equal("Wait for the cards to turn up", error);
        Assert.False(game.Update(Now.AddSeconds(3.9)));
        Assert.True(game.Update(Now.AddSeconds(4)));
        Assert.Equal((SpeedPhase.Playing, 1), (game.Phase, game.Countdowns));

        Assert.False(game.IsStuck);
        Assert.False(game.TryCall(0, Now, out error));
        Assert.Equal("A card can still be played", error);
        Assert.False(game.HasCalled(0));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_game_is_played_to_its_end_and_no_card_is_lost(int seed)
    {
        var random = new Random(seed);
        var game = new SpeedGame(random.Shuffle);
        var time = Now;
        for (var step = 0; !game.IsOver && step < 100_000; step++)
        {
            Assert.Equal(52, CardsInPlay(game));
            if (game.Phase == SpeedPhase.Playing && Enumerable.Range(0, 2).FirstOrDefault(p => TryAnything(game, p), -1) >= 0)
            {
                continue;
            }

            Assert.Equal(game.Phase == SpeedPhase.Playing, game.IsStuck);
            game.TryCall(0, time, out _);
            game.TryCall(1, time, out _);
            time += SpeedRules.Countdown;
            Assert.True(game.Update(time));
        }

        Assert.True(game.IsOver);
        Assert.Equal(0, game.CardCount(game.Winner!.Value));
        Assert.Equal(52, CardsInPlay(game));
        Assert.False(game.TryCall(0, time, out var error));
        Assert.Equal("The game is over", error);
    }

    // Plays the first card of the hand that fits.
    private static bool TryAnything(SpeedGame game, int player)
    {
        foreach (var card in game.Hand(player).ToArray())
        {
            for (var pile = 0; pile < 2; pile++)
            {
                if (game.TryPlay(player, card, pile, out _))
                {
                    return true;
                }
            }
        }

        Assert.False(game.CanPlay(player));
        return false;
    }

    private static int CardsInPlay(SpeedGame game) =>
        game.Centre(0).Count + game.Centre(1).Count + game.CardCount(0) + game.CardCount(1) + game.SideCount(0) + game.SideCount(1);

    [Fact]
    public void The_session_waits_for_the_seats_that_have_not_called_and_ends_the_countdown_on_time()
    {
        var session = new SpeedSession("ABC123", _ => { });
        session.TryTakeSeat("user:alice", new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        Assert.True(session.TryNewGame("user:alice", 0, out var error), error);
        Assert.Equal(MatchOptions.OneGame, GameOptions.Defaults(GameType.Speed)[MatchOptions.GameEnd]);

        var hand = Assert.IsType<SpeedPrivateState>(session.GetPrivateState("user:bob")).Hands.Single();
        Assert.Equal((1, 5), (hand.Seat, hand.Cards.Count));
        Assert.False(session.TryCall("user:bob", 0, Now, out error));
        Assert.True(session.TryCall("user:alice", 0, Now, out error), error);
        Assert.Equal(["user:bob"], session.GetAwaitedPlayers().Select(p => p.UserKey));
        Assert.Null(session.CountdownEndsAt);
        Assert.True(session.TryCall("user:bob", 1, Now, out error), error);
        Assert.Equal(Now + SpeedRules.Countdown, session.CountdownEndsAt);

        Assert.False(session.UpdateTimers(Now.AddSeconds(2)));
        Assert.True(session.UpdateTimers(Now.AddSeconds(3)));
        var state = Assert.IsType<SpeedState>(session.GetPublicState().Game);
        Assert.Equal(SpeedPhase.Playing, state.Phase);
        Assert.Equal(["8♠", "A♠"], state.Piles.Select(p => p.Top));
        Assert.Equal([5, 5], state.SidePiles);
        Assert.Equal(new SpeedPlayerState(0, false, 5, 15), state.Players[0]);
        Assert.True(session.TryPlay("user:alice", 0, "2♣", 1, out error), error);
        Assert.Equal(new SpeedPlayerState(0, false, 5, 14), Assert.IsType<SpeedState>(session.GetPublicState().Game).Players[0]);
        Assert.False(session.TryPlay("user:alice", 0, "JOKER", 1, out error));
        Assert.Equal("Unknown card", error);
    }
}
