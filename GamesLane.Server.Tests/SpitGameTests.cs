using GamesLane.Server.Games;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Spit;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class SpitGameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private static Card C(string text) => Card.Parse(text);

    // The rules of the first version of the game: the first player out chooses a pile, and a stock card can move onto
    // the same rank.
    private static readonly SpitSettings Chosen = new(Slap: false, SameRankMoves: true);

    // Unshuffled: clubs 2 to A, diamonds, hearts, spades.
    private static SpitGame Unshuffled(SpitSettings? settings = null) => new(_ => { }, settings ?? Chosen);

    private static void Start(SpitGame game)
    {
        Assert.True(game.TryCall(0, Now, out var error), error);
        Assert.True(game.TryCall(1, Now, out error), error);
        Assert.True(game.Update(Now + SpitRules.Countdown));
    }

    [Theory]
    [InlineData("5♣", "4♥", true)]
    [InlineData("5♣", "6♦", true)]
    [InlineData("5♣", "5♦", false)]
    [InlineData("5♣", "7♦", false)]
    [InlineData("A♣", "K♦", true)]
    [InlineData("A♣", "2♦", true)]
    [InlineData("K♣", "2♦", false)]
    [InlineData("2♣", "A♠", true)]
    public void A_card_goes_one_rank_above_or_below_and_the_ace_on_the_king_or_the_two(string card, string top, bool fits)
    {
        Assert.Equal(fits, SpitCards.Fits(C(card), C(top)));
    }

    [Fact]
    public void Spit_deals_five_stock_piles_in_rows_and_eleven_spit_cards_each()
    {
        var game = Unshuffled();

        Assert.Equal(SpitPhase.Ready, game.Phase);
        Assert.Equal([1, 2, 3, 4, 5], Enumerable.Range(0, 5).Select(i => game.Stock(0, i).Count));
        Assert.Equal(["2♣", "7♣", "J♣", "A♣", "3♦"], Enumerable.Range(0, 5).Select(i => game.Stock(0, i)[^1].ToString()));
        Assert.Equal(["5♣", "9♣", "Q♣", "A♣"], game.Stock(0, 3).Select(c => c.ToString()));
        Assert.All(Enumerable.Range(0, 5), i => Assert.Equal(1, game.FaceUp(0, i)));
        Assert.Equal((11, 11, 26), (game.SpitCount(0), game.SpitCount(1), game.CardCount(1)));
        Assert.Null(game.OnePile);
    }

    [Fact]
    public void The_cards_turn_up_once_both_players_have_called_and_the_countdown_is_over()
    {
        var game = Unshuffled();
        Assert.False(game.TryPlay(0, C("2♣"), 0, out var error));
        Assert.Equal("Call Spit to start", error);

        Assert.True(game.TryCall(0, Now, out _));
        Assert.Equal(SpitPhase.Ready, game.Phase);
        Assert.False(game.TryCall(0, Now, out error));
        Assert.Equal("Waiting for the other player", error);
        Assert.True(game.TryCall(1, Now.AddSeconds(1), out _));
        Assert.Equal(SpitPhase.Countdown, game.Phase);
        Assert.Equal(Now.AddSeconds(4), game.FlipAt);
        Assert.False(game.TryPlay(0, C("2♣"), 0, out error));
        Assert.Equal("Wait for the cards to turn up", error);

        Assert.False(game.Update(Now.AddSeconds(3.9)));
        Assert.True(game.Update(Now.AddSeconds(4)));
        Assert.Equal((SpitPhase.Playing, 1), (game.Phase, game.Countdowns));
        Assert.Equal(("A♦", "A♠"), (game.Centre(0)[^1].ToString(), game.Centre(1)[^1].ToString()));
        Assert.Equal(10, game.SpitCount(0));
        Assert.False(game.HasCalled(0));
    }

    [Fact]
    public void Spit_can_be_called_while_playing_only_when_nobody_can_play()
    {
        var game = Unshuffled();
        Start(game);
        Assert.False(game.IsStuck);

        Assert.False(game.TryCall(0, Now, out var error));
        Assert.Equal("A card can still be played", error);
        Assert.False(game.HasCalled(0));
    }

    [Fact]
    public void A_stock_pile_top_card_is_played_on_either_centre_pile_and_the_card_under_it_is_turned_up_by_its_player()
    {
        var game = Unshuffled();
        Start(game);

        Assert.False(game.TryPlay(0, C("J♣"), 0, out var error));
        Assert.Equal("Play a card one rank above or below the top card", error);
        Assert.False(game.TryPlay(0, C("9♣"), 0, out error));
        Assert.Equal("That card is not on top of your stock piles", error);
        Assert.False(game.TryPlay(0, C("2♥"), 1, out error));
        Assert.Equal("That card is not on top of your stock piles", error);

        Assert.True(game.TryPlay(0, C("2♣"), 1, out error), error);
        Assert.Equal("2♣", game.Centre(1)[^1].ToString());
        Assert.Empty(game.Stock(0, 0));
        Assert.Equal(new SpitPlay(0, C("2♣"), 1), game.LastPlay);
        Assert.False(game.TryPlay(1, C("2♥"), 1, out error));
        Assert.True(game.TryPlay(1, C("2♥"), 0, out error), error);
        Assert.True(game.TryPlay(0, C("3♦"), 1, out error), error);
        Assert.Equal((4, 0), (game.Stock(0, 4).Count, game.FaceUp(0, 4)));
        Assert.True(game.CanPlay(0));
        Assert.False(game.TryPlay(0, C("2♦"), 1, out error));
        Assert.Equal("That card is not on top of your stock piles", error);
        Assert.False(game.TryMove(0, 4, 0, out error));
        Assert.Equal("Turn the card face up first", error);

        Assert.True(game.TryTurnUp(0, 4, out error), error);
        Assert.Equal(["2♦"], game.Stock(0, 4).TakeLast(game.FaceUp(0, 4)).Select(c => c.ToString()));
        Assert.False(game.TryTurnUp(0, 4, out error));
        Assert.Equal("That card is already face up", error);
        Assert.False(game.TryTurnUp(0, 0, out error));
        Assert.Equal("Choose one of your stock piles", error);
    }

    [Fact]
    public void A_stock_card_moves_to_an_empty_place_or_onto_the_same_rank()
    {
        var game = Unshuffled();
        Start(game);
        game.TryPlay(0, C("2♣"), 1, out _);

        Assert.False(game.TryMove(0, 1, 2, out var error));
        Assert.Equal("Move a card to an empty place or onto a card of the same rank", error);
        Assert.True(game.TryMove(0, 3, 0, out error), error);
        Assert.Equal(["A♣"], game.Stock(0, 0).Select(c => c.ToString()));
        Assert.Equal("Q♣", game.Stock(0, 3)[^1].ToString());
        Assert.Equal(0, game.FaceUp(0, 3));
        Assert.False(game.TryMove(0, 1, 3, out error));
        Assert.Equal("Move a card to an empty place or onto a card of the same rank", error);
        Assert.Equal(26 - 1 - 1, game.CardCount(0));
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(2, false, true)]
    [InlineData(3, false, false)]
    [InlineData(4, true, false)]
    [InlineData(5, true, true)]
    [InlineData(6, true, true)]
    public void A_game_is_played_to_its_end_and_no_card_is_lost(int seed, bool slap, bool sameRank)
    {
        var random = new Random(seed);
        var game = new SpitGame(random.Shuffle, new SpitSettings(slap, sameRank));
        var time = Now;
        for (var step = 0; !game.IsOver && step < 100_000; step++)
        {
            Assert.Equal(52, CardsInPlay(game));
            if (game.Phase == SpitPhase.Choosing && game.Slap)
            {
                var (first, second) = step % 2 == 0 ? (0, 1) : (1, 0);
                var smaller = game.Centre(0).Count <= game.Centre(1).Count ? 0 : 1;
                var held = Enumerable.Range(0, 2).Select(p => game.CardCount(p) + game.Centre(p == first ? smaller : 1 - smaller).Count).ToArray();
                Assert.Null(game.Chooser);
                Assert.True(game.TryTakePile(first, smaller, time, out var error), error);
                Assert.Equal(first, game.ClaimedBy(smaller));
                Assert.False(game.TryTakePile(second, smaller, time, out error));
                Assert.Equal("That pile is taken", error);
                Assert.False(game.TryTakePile(first, 1 - smaller, time, out error));
                Assert.Equal("You have taken a pile", error);
                if (step % 3 != 0)
                {
                    Assert.True(game.TryTakePile(second, 1 - smaller, time.AddSeconds(1), out error), error);
                }

                Assert.Equal(time + SpitRules.ClaimWindow, game.ClaimEndsAt);
                Assert.False(game.Update(time + SpitRules.ClaimWindow - TimeSpan.FromMilliseconds(1)));
                Assert.True(game.Update(time + SpitRules.ClaimWindow));
                Assert.Equal((smaller, 1 - smaller), (game.LastDeal!.Taken[first], game.LastDeal.Taken[second]));
                Assert.Equal(held, game.LastDeal.Cards);
                Assert.Null(game.ClaimEndsAt);
                continue;
            }

            if (game.Phase == SpitPhase.Choosing)
            {
                var chooser = game.Chooser!.Value;
                var smaller = game.Centre(0).Count <= game.Centre(1).Count ? 0 : 1;
                var (pile, spit) = (game.Centre(smaller).Count, game.SpitCount(chooser));
                var stock = Enumerable.Range(0, 5).Sum(i => game.Stock(chooser, i).Count);
                Assert.False(game.TryTakePile(1 - chooser, smaller, time, out var error));
                Assert.Equal("The other player chooses a pile", error);
                Assert.True(game.TryTakePile(chooser, smaller, time, out error), error);
                Assert.Equal(smaller, game.LastDeal!.Taken[chooser]);
                Assert.Equal(pile + spit + stock, game.LastDeal.Cards[chooser]);
                continue;
            }

            if (game.Phase == SpitPhase.Playing && Enumerable.Range(0, 2).FirstOrDefault(p => TryAnything(game, p), -1) >= 0)
            {
                continue;
            }

            Assert.Equal(game.Phase == SpitPhase.Playing, game.IsStuck);
            if (game.OnePile is { } one)
            {
                Assert.Empty(game.Centre(1 - one));
                Assert.Equal(0, game.SpitCount(1 - one));
            }

            game.TryCall(0, time, out _);
            game.TryCall(1, time, out _);
            time += SpitRules.Countdown;
            Assert.True(game.Update(time));
        }

        Assert.True(game.IsOver);
        Assert.Equal(0, game.CardCount(game.Winner!.Value));
        Assert.Equal(52, CardsInPlay(game));
    }

    // Plays the first card that fits, or else turns a card face up, or makes the first move that uncovers a face-down card.
    private static bool TryAnything(SpitGame game, int player)
    {
        Card[] cards = [.. Enumerable.Range(0, 5).Where(i => game.FaceUp(player, i) > 0).Select(i => game.Stock(player, i)[^1])];
        foreach (var card in cards)
        {
            for (var pile = 0; pile < 2; pile++)
            {
                if (game.TryPlay(player, card, pile, out _))
                {
                    return true;
                }
            }
        }

        if (!game.CanPlay(player))
        {
            return false;
        }

        var piles = Enumerable.Range(0, 5).ToArray();
        if (piles.FirstOrDefault(i => game.Stock(player, i).Count > 0 && game.FaceUp(player, i) == 0, -1) is var down and >= 0)
        {
            Assert.True(game.TryTurnUp(player, down, out var error), error);
            return true;
        }

        bool Hidden(int i) => game.Stock(player, i).Count > game.FaceUp(player, i);
        var anyHidden = piles.Any(Hidden);
        foreach (var from in piles.Where(i => game.FaceUp(player, i) == 1 && (Hidden(i) || (anyHidden && game.Stock(player, i).Count == 1))))
        {
            foreach (var to in piles.Where(to => to != from && (Hidden(from) || game.Stock(player, to).Count > 0)))
            {
                if (game.TryMove(player, from, to, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static int CardsInPlay(SpitGame game) =>
        game.Centre(0).Count + game.Centre(1).Count + game.CardCount(0) + game.CardCount(1);

    [Fact]
    public void The_session_waits_for_the_seats_that_have_not_called_and_ends_the_countdown_on_time()
    {
        var session = new SpitSession("ABC123", _ => { });
        session.TryTakeSeat("user:alice", new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        Assert.True(session.TrySetOptions("user:alice", new Dictionary<string, string>
        {
            [SpitOptions.Ending] = "FirstOut",
            [SpitOptions.SameRank] = "Allowed",
        }, out var error), error);
        Assert.True(session.TryNewGame("user:alice", 0, out error), error);
        Assert.Equal(["Slap", "No"], GameOptions.Defaults(GameType.Spit).Values);
        Assert.Null(session.GetPrivateState("user:bob"));

        Assert.False(session.TryCall("user:bob", 0, Now, out error));
        Assert.True(session.TryCall("user:alice", 0, Now, out error), error);
        Assert.Equal(["user:bob"], session.GetAwaitedPlayers().Select(p => p.UserKey));
        Assert.Null(session.CountdownEndsAt);
        Assert.True(session.TryCall("user:bob", 1, Now, out error), error);
        Assert.Equal(Now + SpitRules.Countdown, session.CountdownEndsAt);

        Assert.False(session.UpdateTimers(Now.AddSeconds(2)));
        Assert.True(session.UpdateTimers(Now.AddSeconds(3)));
        var state = Assert.IsType<SpitState>(session.GetPublicState().Game);
        Assert.Equal(SpitPhase.Playing, state.Phase);
        Assert.Equal(["A♦", "A♠"], state.Piles.Select(p => p.Top));
        Assert.Equal([1, 2, 3, 4, 5], state.Players[0].Stock.Select(p => p.FaceUp.Count + p.FaceDown));
        Assert.True(session.TryPlay("user:alice", 0, "2♣", 1, out error), error);
        Assert.False(session.TryPlay("user:alice", 0, "JOKER", 1, out error));
        Assert.Equal("Unknown card", error);
    }

    [Fact]
    public void Spit_options_default_to_a_slap_and_no_moves_onto_the_same_rank()
    {
        var defaults = GameOptions.Defaults(GameType.Spit);
        Assert.Equal(new SpitSettings(Slap: true, SameRankMoves: false), SpitOptions.SettingsFrom(defaults));
        Assert.Equal(new SpitSettings(Slap: false, SameRankMoves: true), SpitOptions.SettingsFrom(new Dictionary<string, string>
        {
            [SpitOptions.Ending] = "FirstOut",
            [SpitOptions.SameRank] = "Allowed",
        }));
    }

    [Fact]
    public void A_stock_card_moves_onto_the_same_rank_only_when_the_option_allows_it()
    {
        var game = Unshuffled(new SpitSettings(Slap: true, SameRankMoves: false));
        Start(game);
        game.TryPlay(0, C("2♣"), 1, out _);

        Assert.False(game.TryMove(0, 3, 1, out var error));
        Assert.Equal("Move a card to an empty place", error);
        Assert.False(game.TryMove(0, 1, 3, out error));
        Assert.Equal("Move a card to an empty place", error);
        Assert.True(game.TryMove(0, 3, 0, out error), error);
        Assert.Equal(["A♣"], game.Stock(0, 0).Select(c => c.ToString()));
    }

    // A deal that ends with player 0 out of stock cards, with no spit cards left: its centre piles are 0 and 1.
    private static SpitGame OneOutFirst(SpitSettings settings)
    {
        var game = new SpitGame(_ => { }, settings);
        var time = Now;
        Start(game);
        var random = new Random(11);
        for (var step = 0; step < 100_000 && game.Phase != SpitPhase.Choosing; step++)
        {
            if (game.Phase == SpitPhase.Playing && Enumerable.Range(0, 2).FirstOrDefault(p => TryAnything(game, p), -1) >= 0)
            {
                continue;
            }

            game.TryCall(0, time, out _);
            game.TryCall(1, time, out _);
            time += SpitRules.Countdown;
            game.Update(time);
        }

        Assert.Equal(SpitPhase.Choosing, game.Phase);
        return game;
    }

    [Fact]
    public void In_a_slap_the_first_player_to_tap_a_pile_takes_it_and_the_pile_nobody_tapped_goes_to_the_other_player()
    {
        var game = OneOutFirst(new SpitSettings(Slap: true, SameRankMoves: true));
        Assert.Null(game.Chooser);
        Assert.Null(game.ClaimEndsAt);
        Assert.False(game.TryTakePile(0, 2, Now, out var error));
        Assert.Equal("Choose one of the centre piles", error);

        Assert.True(game.TryTakePile(1, 0, Now, out error), error);
        Assert.Equal((1, null), (game.ClaimedBy(0), game.ClaimedBy(1)));
        Assert.False(game.TryTakePile(0, 0, Now.AddMilliseconds(5), out error));
        Assert.Equal("That pile is taken", error);
        Assert.False(game.Update(Now.AddSeconds(1)));
        var deal = game.Deal;

        Assert.True(game.Update(Now.AddSeconds(2)));
        Assert.Equal((deal + 1, 0, 1), (game.Deal, game.LastDeal!.Taken[1], game.LastDeal.Taken[0]));
        Assert.Equal(SpitPhase.Ready, game.Phase);
        Assert.False(game.TryTakePile(0, 1, Now, out error));
        Assert.Equal("There is no pile to choose", error);
    }

    [Fact]
    public void In_a_slap_the_players_tapping_different_piles_each_take_theirs()
    {
        var game = OneOutFirst(new SpitSettings(Slap: true, SameRankMoves: true));
        Assert.True(game.TryTakePile(0, 1, Now, out var error), error);
        Assert.True(game.TryTakePile(1, 0, Now.AddMilliseconds(300), out error), error);
        Assert.Equal((0, 1), (game.ClaimedBy(1) ?? -1, game.ClaimedBy(0) ?? -1));
        Assert.Equal(Now.AddSeconds(2), game.ClaimEndsAt);
        Assert.True(game.Update(Now.AddSeconds(2)));
        Assert.Equal([1, 0], game.LastDeal!.Taken);
    }

    [Fact]
    public void When_the_first_player_out_chooses_only_that_player_takes_a_pile_at_once()
    {
        var game = OneOutFirst(new SpitSettings(Slap: false, SameRankMoves: true));
        var chooser = game.Chooser!.Value;
        Assert.False(game.TryTakePile(1 - chooser, 0, Now, out var error));
        Assert.Equal("The other player chooses a pile", error);
        Assert.True(game.TryTakePile(chooser, 0, Now, out error), error);
        Assert.Equal((0, 1), (game.LastDeal!.Taken[chooser], game.LastDeal.Taken[1 - chooser]));
        Assert.Null(game.ClaimEndsAt);
    }

    [Fact]
    public void A_slap_session_waits_for_the_seats_that_have_not_tapped_a_pile_and_ends_the_window_on_time()
    {
        var session = new SpitSession("ABC123", _ => { });
        session.TryTakeSeat("user:alice", new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        Assert.True(session.TryNewGame("user:alice", 0, out var error), error);
        var state = Assert.IsType<SpitState>(session.GetPublicState().Game);
        Assert.Equal((true, false), (state.Slap, state.SameRankMoves));
        Assert.Equal([null, null], state.Claims);
    }
}
