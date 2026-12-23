using GamesLane.Server.Games;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Rummy;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class RummyGameTests
{
    private static readonly RummyRules Classic = RummyRules.For(RummyStyle.Classic);

    [Fact]
    public void The_cards_are_two_decks_and_the_jokers_each_with_its_copy()
    {
        Assert.Equal(106, RummyCards.Deck(2, 2).Distinct().Count());
        Assert.Equal(52, RummyCards.Deck(1, 0).Length);
        Assert.Equal((new RummyCard(new Card(7, Suit.Hearts), 2), "7♥#2"), (RummyCard.Parse("7♥#2"), C("7H#2").ToString()));
        Assert.Equal(new RummyCard(Card.Joker, 1), RummyCard.Parse("JOKER#1"));
        Assert.All(new[] { "7♥", "Z♥#1", "JX#1", "7♥#0", "" }, text => Assert.Throws<FormatException>(() => RummyCard.Parse(text)));
    }

    [Theory]
    [InlineData("5H 3H 4H", "3H 4H 5H", RummyValues.Tile, 12)]
    [InlineData("3H AH 2H", "AH 2H 3H", RummyValues.Tile, 6)]
    [InlineData("AH QH KH", "QH KH AH", RummyValues.Tile, 39)]
    [InlineData("AH QH KH", "QH KH AH", RummyValues.Classic, 31)]
    [InlineData("3H JOKER 5H", "3H JOKER 5H", RummyValues.Tile, 12)]
    [InlineData("KH JOKER QH", "QH KH JOKER", RummyValues.Tile, 39)]
    [InlineData("7S 7C 7D", "7C 7D 7S", RummyValues.Tile, 21)]
    [InlineData("JOKER 9C 9H#2 9D", "9C 9D 9H#2 JOKER", RummyValues.Tile, 36)]
    [InlineData("JH QH KH", "JH QH KH", RummyValues.Classic, 30)]
    [InlineData("5H JOKER JOKER#2", "5H JOKER JOKER#2", RummyValues.Tile, 18)]
    public void A_valid_set_is_a_run_or_a_group_with_aces_low_or_high_and_jokers_in_place(
        string cards, string arranged, RummyValues values, int value)
    {
        Assert.True(RummyCards.TryArrange(Cards(cards), values, true, out var result, out var points));
        Assert.Equal(Cards(arranged), result);
        Assert.Equal(value, points);
    }

    [Theory]
    [InlineData("10H JH QH", true)]
    [InlineData("10H JOKER QH", true)]
    [InlineData("10C 10D 10S", false)]
    public void A_set_can_be_checked_for_a_run(string cards, bool isRun) =>
        Assert.Equal(isRun, RummyCards.IsRun(Cards(cards), true));

    [Theory]
    [InlineData("KH AH 2H")]
    [InlineData("3H 4H")]
    [InlineData("3H 4H 5S")]
    [InlineData("3H 3H#2 4H")]
    [InlineData("7C 7C#2 7D")]
    [InlineData("7C 7D 7H 7S JOKER")]
    [InlineData("3H JOKER 7H")]
    public void Other_cards_are_not_a_set(string cards) =>
        Assert.False(RummyCards.TryArrange(Cards(cards), RummyValues.Tile, true, out _, out _));

    [Fact]
    public void Tile_Rummy_shows_tiles_unless_chosen_otherwise_and_Classic_Rummy_always_cards()
    {
        var tile = GameOptions.Defaults(GameType.TileRummy);
        Assert.True(RummyOptions.ShowsTiles(RummyStyle.Tile, tile));
        Assert.False(RummyOptions.ShowsTiles(RummyStyle.Tile, new Dictionary<string, string>(tile) { [RummyOptions.Look] = RummyOptions.PlayingCards }));
        Assert.False(RummyOptions.ShowsTiles(RummyStyle.Classic, GameOptions.Defaults(GameType.ClassicRummy)));
        Assert.DoesNotContain(GameOptions.For(GameType.ClassicRummy), o => o.Key == RummyOptions.Look);

        // A game saved before the option was added has no value for it.
        Assert.True(RummyOptions.ShowsTiles(RummyStyle.Tile, new Dictionary<string, string>()));
    }

    [Fact]
    public void Each_game_has_its_own_defaults_for_the_options_not_chosen()
    {
        var tile = GameOptions.Defaults(GameType.TileRummy);
        Assert.Equal(("14", "2", "30", "any", "Tile", "100", "120"),
            (tile[RummyOptions.Cards], tile[RummyOptions.Jokers], tile[RummyOptions.Opening], tile[RummyOptions.OpeningRun],
            tile[RummyOptions.Values], tile[RummyOptions.End], tile[RummyOptions.Timer]));
        Assert.Equal(RummyRules.For(RummyStyle.Tile) with { HandSize = 14 }, RummyOptions.RulesFrom(RummyStyle.Tile, tile));

        var classic = GameOptions.Defaults(GameType.ClassicRummy);
        Assert.Equal((RummyOptions.PerPlayers, "0", "0", "any", "Classic", "100", "0"),
            (classic[RummyOptions.Cards], classic[RummyOptions.Jokers], classic[RummyOptions.Opening], classic[RummyOptions.OpeningRun],
            classic[RummyOptions.Values], classic[RummyOptions.End], classic[RummyOptions.Timer]));
        Assert.Equal(Classic, RummyOptions.RulesFrom(RummyStyle.Classic, classic));
        Assert.Equal((120, 0), (RummyRules.For(RummyStyle.Tile).TurnSeconds, Classic.TurnSeconds));

        // Each game's options: the ones of its style only, and no style option.
        Assert.Equal(["look", "cards", "jokers", "opening", "openingRun", "values", "ace", "tableJokers", "end", "timer"],
            GameOptions.For(GameType.TileRummy).Select(o => o.Key));
        Assert.Equal(["cards", "jokers", "opening", "openingRun", "values", "ace", "melds", "deck", "end", "timer"],
            GameOptions.For(GameType.ClassicRummy).Select(o => o.Key));
        Assert.All(GameOptions.For(GameType.TileRummy).Concat(GameOptions.For(GameType.ClassicRummy)), o => Assert.Null(o.ShownWhen));
        Assert.False(GameOptions.TryValidate(GameType.ClassicRummy, new Dictionary<string, string> { ["style"] = "Tile" }, out _, out _));

        var chosen = new Dictionary<string, string>(classic) { [RummyOptions.Jokers] = "4", [RummyOptions.OpeningRun] = "run" };
        chosen = new Dictionary<string, string>(GameOptions.Normalize(GameType.ClassicRummy, chosen));
        Assert.Equal(("4", "run", "0"), (chosen[RummyOptions.Jokers], chosen[RummyOptions.OpeningRun], chosen[RummyOptions.Timer]));
        Assert.True(RummyOptions.RulesFrom(RummyStyle.Classic, chosen).OpeningRequiresRun);
        Assert.Equal(4, RummyOptions.RulesFrom(RummyStyle.Classic, chosen).Jokers);

        // Saved preferences from before the split keep their values but lose the style.
        var saved = GameOptions.Normalize(GameType.TileRummy, new Dictionary<string, string> { ["style"] = "Classic", [RummyOptions.Jokers] = "4" });
        Assert.Equal(("4", false), (saved[RummyOptions.Jokers], saved.ContainsKey("style")));

        Assert.Equal((10, 7, 6, 6), (Classic.HandSizeFor(2), Classic.HandSizeFor(4), Classic.HandSizeFor(5), Classic.MaxPlayers));
        var tileRules = RummyRules.For(RummyStyle.Tile);
        Assert.Equal((14, 4, 30), (tileRules.HandSizeFor(3), tileRules.MaxPlayers, RummyCards.Penalty(Cards("JOKER"), RummyValues.Tile)));

        var custom = new Dictionary<string, string>(classic)
        {
            [RummyOptions.Jokers] = "2", [RummyOptions.End] = RummyOptions.OneRound, [RummyOptions.Cards] = "14",
        };
        var rules = RummyOptions.RulesFrom(RummyStyle.Classic, custom);
        Assert.Equal((2, (int?)null, (int?)14, RummyValues.Classic, 3), (rules.Jokers, rules.Target, rules.HandSize, rules.Values, rules.MaxPlayers));
    }

    [Fact]
    public void The_first_meld_can_require_a_run_even_when_no_points_are_required()
    {
        var rules = new RummyRules(Opening: 0, OpeningRequiresRun: true);
        var group = Game(rules, "10C 10D 10S", "2C");
        Play(group, 0, "10C 10D 10S");
        AssertRefused(group.TryEndTurn(0, out var error), error, "Your first play must include a run");

        var run = Game(rules, "10H JH QH", "2C");
        Play(run, 0, "10H JH QH");
        Assert.True(run.TryEndTurn(0, out error), error);
        Assert.True(run.HasOpened(0));
    }

    [Fact]
    public void A_card_drawn_stays_marked_until_the_player_acts_after_another_player()
    {
        var game = Game(new(), "2C", "2D");
        var firstHand = game.Hand(0).ToHashSet();

        Assert.True(game.TryDraw(0, false, out var error), error);
        var firstDraw = Assert.Single(game.DrawnCards(0));
        Assert.Contains(firstDraw, game.Hand(0));
        Assert.DoesNotContain(firstDraw, firstHand);

        Assert.True(game.TryDraw(1, false, out error), error);
        Assert.Equal([firstDraw], game.DrawnCards(0));
        Assert.Single(game.DrawnCards(1));

        Assert.True(game.TryDraw(0, false, out error), error);
        Assert.DoesNotContain(firstDraw, game.DrawnCards(0));
        Assert.Single(game.DrawnCards(0));
    }

    [Fact]
    public void In_classic_the_card_taken_from_the_discard_pile_is_marked_with_the_cards_played_on_the_turn()
    {
        var game = Game(Classic, "AC 2C 3C 4C 5C 6C 7C 8C 9C 10C", "2H");

        Assert.True(game.TryDraw(0, fromDiscard: true, out var error), error);
        var taken = Assert.Single(game.DrawnCards(0));
        Play(game, 0, "AC 2C 3C");

        Assert.Equal([taken], game.DrawnCards(0));
    }

    [Fact]
    public void Tile_style_first_play_comes_from_the_players_own_cards_and_reaches_the_opening()
    {
        var game = Game(new(), "10H JH QH 10S", "10C 10D JOKER KH");
        AssertRefused(game.TryMove(1, C("10C"), RummyGame.NewSet, out var error), error, "It is not your turn");
        Play(game, 0, "10H JH");
        AssertRefused(game.TryEndTurn(0, out error), error,
            "Every set needs 3 or more cards: a run of one suit in a row, or a group of one rank in different suits");
        Assert.True(game.TryMove(0, C("QH"), 0, out error), error);
        Assert.Equal((33, 3), (game.DraftValue, game.Played.Count));
        Assert.True(game.TryEndTurn(0, out error), error);
        Assert.Equal((1, true, 11), (game.Turn, game.HasOpened(0), game.Hand(0).Count));

        AssertRefused(game.TryMove(1, C("KH"), 0, out error), error, "Make your first play with your own cards, in new sets");
        AssertRefused(game.TryMove(1, C("10H"), RummyGame.NewSet, out error), error, "Make your first play with your own cards, in new sets");
        Play(game, 1, "10C 10D JOKER");
        Assert.True(game.TryEndTurn(1, out error), error);
        AssertTable(game, "10H JH QH", "10C 10D JOKER");

        var strict = Game(new(Opening: 50), "10H JH QH", "2C");
        Play(strict, 0, "10H JH QH");
        AssertRefused(strict.TryEndTurn(0, out error), error, "Your first play must add up to at least 50 points");
    }

    [Fact]
    public void Tile_style_cards_move_between_sets_after_the_first_play_but_stay_on_the_table()
    {
        var game = Game(new(), "10H JH QH 10S", "10C 10D JOKER KH");
        Play(game, 0, "10H JH QH");
        Assert.True(game.TryEndTurn(0, out var error), error);
        Play(game, 1, "10C 10D JOKER");
        Assert.True(game.TryEndTurn(1, out error), error);

        Assert.True(game.TryMove(0, C("10S"), 1, out error), error);
        AssertRefused(game.TryMove(0, C("JOKER"), RummyGame.ToHand, out error), error, "The cards on the table stay where they are");
        Assert.True(game.TryMove(0, C("JOKER"), RummyGame.NewSet, out error), error);
        Assert.True(game.TryMove(0, C("JOKER"), 0, out error), error);
        AssertTable(game, "10H JH QH JOKER", "10C 10D 10S");

        Assert.True(game.TryUndo(0, out error), error);
        AssertTable(game, "10H JH QH", "10C 10D 10S", "JOKER");
        Assert.True(game.TryReset(0, out error), error);
        Assert.Equal((false, false), (game.HasChanges, game.CanUndo));
        AssertRefused(game.TryUndo(0, out error), error, "Nothing to undo");
        AssertRefused(game.TryDraw(0, fromDiscard: true, out error), error, "There is no discard pile in Tile Rummy");
    }

    [Fact]
    public void Tile_style_drawing_needs_an_unchanged_table_and_the_timer_takes_one_card_without_a_valid_play()
    {
        var game = Game(new(), "10H JH QH", "2C");
        var deck = game.DeckCount;
        Assert.True(game.TryMove(0, C("10H"), RummyGame.NewSet, out var error), error);
        AssertRefused(game.TryDraw(0, false, out error), error, "Undo your changes before drawing a card");
        Assert.True(game.TryReset(0, out error), error);
        Assert.True(game.TryDraw(0, false, out error), error);
        Assert.Equal((15, deck - 1, new RummyAction(0, RummyActionKind.Drew, 1)), (game.Hand(0).Count, game.DeckCount, game.LastAction));

        Assert.True(game.TryMove(1, C("2C"), RummyGame.NewSet, out error), error);
        game.TimeOut();
        Assert.Equal((0, 15, 0, deck - 2), (game.Turn, game.Hand(1).Count, game.Table.Count, game.DeckCount));
        Assert.Equal(new RummyAction(1, RummyActionKind.TimedOut, Drawn: 1), game.LastAction);
        Assert.Single(game.DrawnCards(1));
    }

    [Fact]
    public void Tile_style_timer_keeps_the_last_valid_play_of_the_turn()
    {
        var game = Game(new(), "10H JH QH 5S 6S", "2C");
        var deck = game.DeckCount;
        Play(game, 0, "10H JH QH");
        Assert.True(game.TryMove(0, C("5S"), RummyGame.NewSet, out var error), error);
        Assert.True(game.TryMove(0, C("6S"), 1, out error), error);
        game.TimeOut();
        AssertTable(game, "10H JH QH");
        Assert.Equal((1, 11, true, deck), (game.Turn, game.Hand(0).Count, game.HasOpened(0), game.DeckCount));
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, 3), game.LastAction);
        Assert.Equal(Cards("10H JH QH"), game.LastPlayed);

        var valid = Game(new(), "10H JH QH KH", "2C");
        Play(valid, 0, "10H JH QH KH");
        valid.TimeOut();
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, 4), valid.LastAction);

        var tooLow = Game(new(Opening: 50), "10H JH QH 5S", "2C");
        Play(tooLow, 0, "10H JH QH");
        tooLow.TimeOut();
        Assert.Equal((0, 15, false), (tooLow.Table.Count, tooLow.Hand(0).Count, tooLow.HasOpened(0)));
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, Drawn: 1), tooLow.LastAction);
    }

    [Fact]
    public void In_tile_style_going_out_wins_the_round_and_the_others_lose_what_their_cards_count_for()
    {
        const string hand = "AC 2C 3C 4C 5C 6C 7C AD 2D 3D 4D 5D 6D 7D";
        var game = Game(new(Target: 500), hand, "JOKER");
        Play(game, 0, "AC 2C 3C 4C 5C 6C 7C", "AD 2D 3D 4D 5D 6D 7D");
        Assert.True(game.TryEndTurn(0, out var error), error);

        var penalty = RummyCards.Penalty(game.Hand(1), RummyValues.Tile);
        Assert.Equal((RummyPhase.RoundOver, 0, false), (game.Phase, game.LastResult!.Winner, game.LastResult.Blocked));
        Assert.Equal([penalty, -penalty], game.Scores);
        Assert.True(game.TryNextRound(1, out error), error);
        Assert.Equal((2, 1, false, 0), (game.RoundNumber, game.Turn, game.HasOpened(0), game.Table.Count));

        game = Game(new(Target: null), hand, "2S");
        Play(game, 0, "AC 2C 3C 4C 5C 6C 7C", "AD 2D 3D 4D 5D 6D 7D");
        Assert.True(game.TryEndTurn(0, out error), error);
        Assert.Equal(RummyPhase.GameOver, game.Phase);
        Assert.Equal([0], game.Winners);
    }

    [Fact]
    public void In_tile_style_once_the_deck_is_empty_and_everyone_passes_the_lowest_hand_wins()
    {
        var game = Game(new(), "2C", "2D");
        while (game.DeckCount > 0)
        {
            Assert.True(game.TryDraw(game.Turn, false, out var drew), drew);
        }

        var penalties = new[] { RummyCards.Penalty(game.Hand(0), RummyValues.Tile), RummyCards.Penalty(game.Hand(1), RummyValues.Tile) };
        Assert.True(game.TryDraw(game.Turn, false, out var error), error);
        Assert.Equal(RummyActionKind.Passed, game.LastAction!.Kind);
        Assert.True(game.TryDraw(game.Turn, false, out error), error);

        var result = game.LastResult!;
        Assert.True(result.Blocked);
        Assert.Equal(penalties, result.Penalties);
        Assert.Equal(0, result.Points.Sum());
        Assert.Equal(Math.Abs(penalties[0] - penalties[1]), result.Points.Max());
    }

    [Fact]
    public void Classic_draws_lays_down_and_discards_and_going_out_scores_the_others_cards()
    {
        var game = Game(Classic, "AC 2C 3C 4C 5C 6C 7C 8C 9C 10C", "2H");
        Assert.Equal([C("JC")], game.Discards);
        AssertRefused(game.TryMove(0, C("AC"), RummyGame.NewSet, out var error), error, "Draw a card first");
        AssertRefused(game.TryDiscard(0, C("AC"), out error), error, "Draw a card first");
        Assert.True(game.TryDraw(0, fromDiscard: true, out error), error);
        Assert.Equal((C("JC"), 11), (game.TookDiscard, game.Hand(0).Count));
        AssertRefused(game.TryDraw(0, false, out error), error, "You have already drawn this turn");
        AssertRefused(game.TryDiscard(0, C("JC"), out error), error, "You cannot discard the card you took from the discard pile");
        Play(game, 0, "AC 2C 3C");
        AssertRefused(game.TryEndTurn(0, out error), error, "Discard a card to end your turn");
        Assert.True(game.TryDiscard(0, C("4C"), out error), error);
        Assert.Equal(new RummyAction(0, RummyActionKind.Discarded, 3, C("4C")), game.LastAction);
        Assert.Equal((C("4C"), 1, 7, true), (game.Discards[^1], game.Turn, game.Hand(0).Count, game.HasOpened(0)));

        Assert.True(game.TryDraw(1, false, out error), error);
        AssertRefused(game.TryMove(1, C("AC"), RummyGame.NewSet, out error), error, "The cards on the table stay where they are");
        Assert.True(game.TryDiscard(1, C("QC"), out error), error);

        Assert.True(game.TryDraw(0, false, out error), error);
        Play(game, 0, "5C 6C 7C 8C 9C 10C JC");
        Assert.True(game.TryDiscard(0, C("KC"), out error), error);
        var penalty = RummyCards.Penalty(game.Hand(1), RummyValues.Classic);
        Assert.Equal((RummyPhase.RoundOver, 0), (game.Phase, game.LastResult!.Winner));
        Assert.Equal([penalty, 0], game.Scores);
    }

    [Fact]
    public void In_classic_the_timer_keeps_the_hand_size_by_discarding_the_card_drawn()
    {
        var game = Game(Classic, "2C", "2D");
        var (deck, discards) = (game.DeckCount, game.Discards.Count);
        game.TimeOut();
        Assert.Equal((1, 10, deck - 1, discards + 1), (game.Turn, game.Hand(0).Count, game.DeckCount, game.Discards.Count));
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, Discard: game.Discards[^1]), game.LastAction);
        Assert.DoesNotContain(game.Discards[^1], game.Hand(0));
        Assert.Empty(game.DrawnCards(0));

        Assert.True(game.TryDraw(1, false, out var error), error);
        var drawn = Assert.Single(game.DrawnCards(1));
        Assert.True(game.TryMove(1, C("2D"), RummyGame.NewSet, out error), error);
        game.TimeOut();
        Assert.Equal((0, 10, 0, drawn), (game.Turn, game.Hand(1).Count, game.Table.Count, game.Discards[^1]));
        Assert.Equal(new RummyAction(1, RummyActionKind.TimedOut, 0, drawn), game.LastAction);
        Assert.Empty(game.DrawnCards(1));
    }

    [Fact]
    public void In_classic_the_timer_keeps_the_last_valid_play_and_discards_the_card_drawn_or_the_highest()
    {
        var game = Game(Classic, "AC 2C 3C 4C 5C 6C 7C 8C 9C 10C", "2H");
        Assert.True(game.TryDraw(0, fromDiscard: true, out var error), error);
        Play(game, 0, "9C 10C JC");
        Assert.True(game.TryMove(0, C("AC"), RummyGame.NewSet, out error), error);
        game.TimeOut();
        AssertTable(game, "9C 10C JC");
        Assert.Equal((1, 7, true, C("8C")), (game.Turn, game.Hand(0).Count, game.HasOpened(0), game.Discards[^1]));
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, 3, C("8C")), game.LastAction);

        var kept = Game(Classic, "AC 2C 3C 4C 5C 6C 7C 8C 9C 10C", "2H");
        Assert.True(kept.TryDraw(0, false, out error), error);
        var drawn = Assert.Single(kept.DrawnCards(0));
        Play(kept, 0, "AC 2C 3C");
        kept.TimeOut();
        Assert.Equal((7, drawn), (kept.Hand(0).Count, kept.Discards[^1]));
        Assert.Equal(new RummyAction(0, RummyActionKind.TimedOut, 3, drawn), kept.LastAction);
    }

    [Fact]
    public void The_options_default_to_a_low_ace_one_meld_a_turn_an_unshuffled_deck_and_jokers_that_stay_in_their_set()
    {
        var rules = RummyOptions.RulesFrom(RummyStyle.Classic, GameOptions.Defaults(GameType.ClassicRummy));
        Assert.Equal((false, true, false, true), (rules.AceHigh, rules.OneMeldPerTurn, rules.ShuffleDiscards, rules.FixedJokers));
        rules = RummyOptions.RulesFrom(RummyStyle.Tile, GameOptions.Defaults(GameType.TileRummy));
        Assert.Equal((false, true, false, true), (rules.AceHigh, rules.OneMeldPerTurn, rules.ShuffleDiscards, rules.FixedJokers));
        var chosen = new Dictionary<string, string>(GameOptions.Defaults(GameType.ClassicRummy))
        {
            [RummyOptions.Ace] = "High", [RummyOptions.Melds] = "Any", [RummyOptions.Deck] = "Shuffle", [RummyOptions.TableJokers] = "Free",
        };
        rules = RummyOptions.RulesFrom(RummyStyle.Classic, chosen);
        Assert.Equal((true, false, true, false), (rules.AceHigh, rules.OneMeldPerTurn, rules.ShuffleDiscards, rules.FixedJokers));
    }

    [Fact]
    public void A_run_with_a_high_ace_needs_the_option()
    {
        var low = Game(new(), "QH KH AH", "2C");
        Play(low, 0, "QH KH AH");
        AssertRefused(low.TryEndTurn(0, out var error), error, "Every set needs 3 or more cards: a run of one suit in a row, or a group of one rank in different suits");

        var high = Game(new RummyRules(AceHigh: true), "QH KH AH", "2C");
        Play(high, 0, "QH KH AH");
        Assert.True(high.TryEndTurn(0, out error), error);
        Assert.False(RummyCards.TryArrange(Cards("QH KH AH"), RummyValues.Tile, false, out _, out _));
        Assert.False(RummyCards.IsRun(Cards("QH KH AH"), false));
        Assert.True(RummyCards.TryArrange(Cards("AH 2H 3H"), RummyValues.Tile, false, out _, out _));
    }

    [Fact]
    public void In_classic_a_turn_lays_down_one_new_set_unless_the_option_is_any_number_but_adding_to_sets_is_free()
    {
        var game = Game(Classic, "3C 4C 5C 6C 7D 8D 9D 2S", "2D");
        Assert.True(game.TryDraw(0, false, out var error), error);
        Play(game, 0, "3C 4C 5C", "7D 8D 9D");
        AssertRefused(game.TryDiscard(0, C("2S"), out error), error, "You can lay down only one new set a turn");
        Assert.True(game.TryReset(0, out error), error);

        Play(game, 0, "3C 4C 5C");
        Assert.True(game.TryDiscard(0, C("2S"), out error), error);
        Assert.True(game.TryDraw(1, false, out error), error);
        Assert.True(game.TryDiscard(1, game.Hand(1)[0], out error), error);

        Assert.True(game.TryDraw(0, false, out error), error);
        Assert.True(game.TryMove(0, C("6C"), 0, out error), error);
        Play(game, 0, "7D 8D 9D");
        Assert.True(game.TryDiscard(0, game.Hand(0)[0], out error), error);

        var any = Game(Classic with { OneMeldPerTurn = false }, "3C 4C 5C 7D 8D 9D 2S", "2D");
        Assert.True(any.TryDraw(0, false, out error), error);
        Play(any, 0, "3C 4C 5C", "7D 8D 9D");
        Assert.True(any.TryDiscard(0, C("2S"), out error), error);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void In_classic_the_discard_pile_but_its_top_card_is_turned_over_or_shuffled_into_the_deck(bool shuffle, int drawnFromDiscards)
    {
        var dealt = false;
        var game = new RummyGame(2, Classic with { HandSize = 24, ShuffleDiscards = shuffle }, cards =>
        {
            if (dealt)
            {
                Array.Reverse(cards);
            }

            dealt = true;
        });
        Assert.Equal(3, game.DeckCount);
        for (var turn = 0; turn < 3; turn++)
        {
            Assert.True(game.TryDraw(game.Turn, false, out var error), error);
            Assert.True(game.TryDiscard(game.Turn, game.Hand(game.Turn)[0], out error), error);
        }

        Assert.Equal(0, game.DeckCount);
        var discards = game.Discards.ToArray();
        Assert.Equal(4, discards.Length);
        Assert.True(game.TryDraw(game.Turn, false, out var drawError), drawError);
        Assert.Equal(discards[drawnFromDiscards], game.DrawnCards(game.Turn).Single());
        Assert.Equal(2, game.DeckCount);
        Assert.Equal(discards[3], game.Discards.Single());
    }

    [Fact]
    public void In_tile_style_a_set_with_a_joker_takes_tiles_but_gives_none_and_a_joker_leaves_only_for_a_tile_from_the_hand()
    {
        var rules = new RummyRules(Opening: 0);
        var swap = TableWithJoker(rules, "7H 7S 7C JOKER", "7D 5C 6C");
        Play(swap, 1, "JOKER 5C 6C");
        Assert.True(swap.TryMove(1, C("7D"), 0, out var error), error);
        Assert.True(swap.TryEndTurn(1, out error), error);

        var withoutTile = TableWithJoker(rules, "7H 7S 7C JOKER", "5C 6C");
        Play(withoutTile, 1, "JOKER 5C 6C");
        AssertRefused(withoutTile.TryEndTurn(1, out error), error, JokerSetError);

        var split = TableWithJoker(rules, "5H 6H 7H JOKER", "5C 5S");
        Assert.True(split.TryMove(1, C("5H"), RummyGame.NewSet, out error), error);
        Assert.True(split.TryMove(1, C("5C"), 1, out error), error);
        Assert.True(split.TryMove(1, C("5S"), 1, out error), error);
        AssertRefused(split.TryEndTurn(1, out error), error, JokerSetError);

        var add = TableWithJoker(rules, "5H 6H 7H JOKER", "8H");
        Assert.True(add.TryMove(1, C("8H"), 0, out error), error);
        Assert.True(add.TryEndTurn(1, out error), error);

        var freeRules = rules with { FixedJokers = false };
        var freeWithout = TableWithJoker(freeRules, "7H 7S 7C JOKER", "5C 6C");
        Play(freeWithout, 1, "JOKER 5C 6C");
        Assert.True(freeWithout.TryEndTurn(1, out error), error);

        var freeSplit = TableWithJoker(freeRules, "5H 6H 7H JOKER", "5C 5S");
        Assert.True(freeSplit.TryMove(1, C("5H"), RummyGame.NewSet, out error), error);
        Assert.True(freeSplit.TryMove(1, C("5C"), 1, out error), error);
        Assert.True(freeSplit.TryMove(1, C("5S"), 1, out error), error);
        Assert.True(freeSplit.TryEndTurn(1, out error), error);
    }

    [Fact]
    public void The_timer_keeps_only_a_play_that_follows_the_joker_and_new_set_rules()
    {
        var joker = TableWithJoker(new RummyRules(Opening: 0), "7H 7S 7C JOKER", "5C 6C");
        Play(joker, 1, "JOKER 5C 6C");
        joker.TimeOut();
        Assert.Equal(new RummyAction(1, RummyActionKind.TimedOut, Drawn: 1), joker.LastAction);
        Assert.Contains(C("JOKER"), joker.Table[0]);
        Assert.Equal(15, joker.Hand(1).Count);

        var classic = Game(Classic, "3C 4C 5C 7D 8D 9D 2S", "2D");
        Assert.True(classic.TryDraw(0, false, out var error), error);
        Play(classic, 0, "3C 4C 5C", "7D 8D 9D");
        classic.TimeOut();
        AssertTable(classic, "3C 4C 5C");
        Assert.Equal((RummyActionKind.TimedOut, 3), (classic.LastAction!.Kind, classic.LastAction.Cards));
    }

    private const string JokerSetError = "A set with a joker keeps its cards: add to it, or swap the joker for the card it stands for";

    // Player 0 has laid the set with the joker on the table, and player 1 is to play with the given cards.
    private static RummyGame TableWithJoker(RummyRules rules, string set, string hand)
    {
        var game = Game(rules, set, hand);
        Play(game, 0, set);
        Assert.True(game.TryEndTurn(0, out var error), error);
        return game;
    }

    private static RummyCard C(string text) => RummyCard.Parse(text.Contains('#') ? text : $"{text}#1");

    private static RummyCard[] Cards(string text) => [.. text.Split(' ').Select(C)];

    private static void AssertTable(RummyGame game, params string[] sets) =>
        Assert.Equal(sets.Select(set => string.Join(' ', Cards(set).Select(c => c.ToString()))), game.Table.Select(set => string.Join(' ', set)));

    private static void AssertRefused(bool done, string? error, string expected)
    {
        Assert.False(done);
        Assert.Equal(expected, error);
    }

    // The player makes each set as a new set on the table.
    private static void Play(RummyGame game, int player, params string[] sets)
    {
        foreach (var set in sets)
        {
            var cards = Cards(set);
            Assert.True(game.TryMove(player, cards[0], RummyGame.NewSet, out var error), error);
            foreach (var card in cards.Skip(1))
            {
                Assert.True(game.TryMove(player, card, game.Table.Count - 1, out error), error);
            }
        }
    }

    // A game for as many players as hands, whose first deal gives each player the given cards, then the highest cards
    // of the decks that are not jokers, down to the hand size; the rest stays in order (in Classic, its first card is the
    // discard pile, then the deck).
    private static RummyGame Game(RummyRules rules, params string[] hands)
    {
        var dealt = false;
        return new RummyGame(hands.Length, rules, cards =>
        {
            if (dealt)
            {
                return;
            }

            dealt = true;
            var rest = cards.ToList();
            var given = hands.Select(h => Cards(h).ToList()).ToList();
            Assert.All(given.SelectMany(h => h), card => Assert.True(rest.Remove(card), $"The cards have no {card}."));
            foreach (var hand in given)
            {
                var filler = rest.Where(c => !c.IsJoker).TakeLast(rules.HandSizeFor(hands.Length) - hand.Count).Reverse().ToList();
                filler.ForEach(c => rest.Remove(c));
                hand.AddRange(filler);
            }

            given.SelectMany(h => h).Concat(rest).ToArray().CopyTo(cards, 0);
        });
    }
}
