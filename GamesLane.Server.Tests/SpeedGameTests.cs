using GamesLane.Server.Games;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Speed;
using GamesLane.Server.Games.Spit;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class SpeedGameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static Card C(string text) => Card.Parse(text);

    // The deal and the automatic drawing of the first version of the game.
    private static readonly SpeedSettings Quick = new(20, DrawByHand: false);

    // Unshuffled: clubs 2 to A, diamonds, hearts, spades.
    private static SpeedGame Unshuffled(SpeedSettings? settings = null) => new(_ => { }, settings ?? Quick);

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
    public void The_default_deal_is_fifteen_cards_each_with_side_piles_of_eleven()
    {
        var game = Unshuffled(new SpeedSettings());
        Assert.Equal(["2♣", "3♣", "4♣", "5♣", "6♣"], game.Hand(0).Select(c => c.ToString()));
        Assert.Equal((10, 15, 11, 11), (game.DrawCount(0), game.CardCount(1), game.SideCount(0), game.SideCount(1)));
        Assert.Equal(52, CardsInPlay(game));
        Start(game);
        Assert.Equal((10, 10), (game.SideCount(0), game.SideCount(1)));
        Assert.Equal(("3♠", "A♠"), (game.Centre(0)[^1].ToString(), game.Centre(1)[^1].ToString()));
    }

    [Fact]
    public void A_player_draws_by_hand_one_card_at_a_time_while_the_hand_has_fewer_than_five()
    {
        var game = Unshuffled(new SpeedSettings());
        Assert.False(game.TryDraw(0, out var error));
        Assert.Equal("Call Flip to start", error);
        Start(game);
        Assert.False(game.TryDraw(0, out error));
        Assert.Equal("Your hand is full", error);

        Assert.True(game.TryPlay(0, C("2♣"), PileFor(game, C("2♣")), out error), error);
        Assert.Equal((4, 10, 14), (game.Hand(0).Count, game.DrawCount(0), game.CardCount(0)));
        Assert.True(game.CanDraw(0));
        Assert.False(game.CanDraw(1));
        Assert.True(game.TryDraw(0, out error), error);
        Assert.Equal((5, 9, 1), (game.Hand(0).Count, game.DrawCount(0), game.Actions - 1));
        Assert.False(game.TryDraw(0, out error));
        Assert.Equal("Your hand is full", error);
    }

    // The centre pile the card fits on (the test cards are chosen to fit exactly one).
    private static int PileFor(SpeedGame game, Card card) =>
        Enumerable.Range(0, 2).First(i => SpitCards.Fits(card, game.Centre(i)[^1]));

    [Fact]
    public void Drawing_by_hand_is_refused_when_cards_are_drawn_for_the_players()
    {
        var game = Unshuffled(Quick);
        Start(game);
        Assert.False(game.TryDraw(0, out var error));
        Assert.Equal("Cards are drawn for you", error);
        Assert.False(game.CanDraw(0));
    }

    [Fact]
    public void Nobody_is_stuck_while_a_player_can_still_draw()
    {
        var game = Unshuffled(new SpeedSettings(PlayerCards: 20));
        Start(game);
        Assert.True(game.TryPlay(0, C("2♣"), 1, out var error), error);
        // Whatever the hands now hold, a player with fewer than five cards and a draw pile can draw, so Flip is refused.
        Assert.True(game.CanDraw(0));
        Assert.False(game.IsStuck);
        Assert.False(game.TryCall(1, Now, out error));
        Assert.NotNull(error);
    }

    [Fact]
    public void The_winner_scores_the_cards_the_other_player_has_left()
    {
        var random = new Random(5);
        var game = new SpeedGame(random.Shuffle, Quick);
        Assert.Equal(0, game.Points);
        PlayToTheEnd(game, random);
        var winner = game.Winner!.Value;
        Assert.Equal(game.CardCount(1 - winner), game.Points);
        Assert.InRange(game.Points, 1, 52);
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
    [InlineData(1, 15, true)]
    [InlineData(2, 15, true)]
    [InlineData(3, 20, true)]
    [InlineData(4, 15, false)]
    [InlineData(5, 20, false)]
    public void A_game_is_played_to_its_end_and_no_card_is_lost(int seed, int cards, bool byHand)
    {
        var random = new Random(seed);
        var game = new SpeedGame(random.Shuffle, new SpeedSettings(cards, byHand));
        PlayToTheEnd(game, random);

        Assert.True(game.IsOver);
        Assert.Equal(0, game.CardCount(game.Winner!.Value));
        Assert.Equal(52, CardsInPlay(game));
        Assert.False(game.TryCall(0, Now, out var error));
        Assert.Equal("The game is over", error);
    }

    private static void PlayToTheEnd(SpeedGame game, Random random)
    {
        var time = Now;
        for (var step = 0; !game.IsOver && step < 100_000; step++)
        {
            Assert.Equal(52, CardsInPlay(game));
            if (game.Phase == SpeedPhase.Playing && Enumerable.Range(0, 2).OrderBy(_ => random.Next()).FirstOrDefault(p => TryAnything(game, p), -1) >= 0)
            {
                continue;
            }

            Assert.Equal(game.Phase == SpeedPhase.Playing, game.IsStuck);
            game.TryCall(0, time, out _);
            game.TryCall(1, time, out _);
            time += SpeedRules.Countdown;
            Assert.True(game.Update(time));
        }
    }

    // Plays the first card of the hand that fits, or else draws a card.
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
        return game.CanDraw(player) && game.TryDraw(player, out _);
    }

    private static int CardsInPlay(SpeedGame game) =>
        game.Centre(0).Count + game.Centre(1).Count + game.CardCount(0) + game.CardCount(1) + game.SideCount(0) + game.SideCount(1);

    [Fact]
    public void The_session_waits_for_the_seats_that_have_not_called_and_ends_the_countdown_on_time()
    {
        var session = new SpeedSession("ABC123", _ => { });
        session.TryTakeSeat("user:alice", new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        Assert.True(session.TrySetOptions("user:alice", new Dictionary<string, string>
        {
            [SpeedOptions.Deal] = "20",
            [SpeedOptions.Drawing] = "Automatic",
        }, out var error), error);
        Assert.True(session.TryNewGame("user:alice", 0, out error), error);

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

    [Fact]
    public void Speed_options_default_to_one_game_fifteen_cards_each_and_drawing_by_hand()
    {
        var defaults = GameOptions.Defaults(GameType.Speed);
        Assert.Equal((MatchOptions.OneGame, "15", "ByHand"), (defaults[MatchOptions.GameEnd], defaults[SpeedOptions.Deal], defaults[SpeedOptions.Drawing]));
        Assert.Equal(["One", "Points15", "Points25", "Points50", "3", "5", "10"],
            GameOptions.For(GameType.Speed).First().Choices.Select(c => c.Value));
        Assert.Equal(new SpeedSettings(15, true), SpeedOptions.SettingsFrom(defaults));
        Assert.Equal(new SpeedSettings(20, false), SpeedOptions.SettingsFrom(new Dictionary<string, string>
        {
            [SpeedOptions.Deal] = "20",
            [SpeedOptions.Drawing] = "Automatic",
        }));
        Assert.Equal((11, 6), (new SpeedSettings(15).SidePile, new SpeedSettings(20).SidePile));
    }

    [Fact]
    public void A_session_with_default_options_deals_fifteen_cards_and_lets_a_player_draw()
    {
        var session = new SpeedSession("ABC123", _ => { });
        session.TryTakeSeat("user:alice", new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        Assert.True(session.TryNewGame("user:alice", 0, out var error), error);
        session.TryCall("user:alice", 0, Now, out _);
        session.TryCall("user:bob", 1, Now, out _);
        session.UpdateTimers(Now.AddSeconds(3));

        var state = Assert.IsType<SpeedState>(session.GetPublicState().Game);
        Assert.Equal((10, true, false, 15), (state.Players[0].Draw, state.DrawByHand, state.ByPoints, state.DealSize));
        Assert.False(session.TryDraw("user:alice", 0, out error));
        Assert.Equal("Your hand is full", error);
        Assert.True(session.TryPlay("user:alice", 0, "2♣", 1, out error), error);
        var hand = Assert.IsType<SpeedPrivateState>(session.GetPrivateState("user:alice")).Hands.Single();
        Assert.Equal((4, true), (hand.Cards.Count, hand.CanDraw));
        Assert.True(session.TryDraw("user:alice", 0, out error), error);
        Assert.Equal(new SpeedPlayerState(0, false, 5, 9), Assert.IsType<SpeedState>(session.GetPublicState().Game).Players[0]);
    }
}
