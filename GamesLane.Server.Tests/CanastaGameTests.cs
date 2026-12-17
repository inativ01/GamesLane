using GamesLane.Server.Games.Canasta;
using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Tests;

public class CanastaGameTests
{
    [Fact]
    public void The_deck_has_108_distinct_cards_and_classic_values_and_opening_requirements()
    {
        var deck = CanastaCard.Deck();

        Assert.Equal(108, deck.Count);
        Assert.Equal(108, deck.Distinct().Count());
        Assert.Equal(4, deck.Count(card => card.IsJoker));
        Assert.Equal([50, 20, 20, 10, 5], Cards("JOKER A♠ 2♣ 8♥ 4♦").Select(CanastaGame.CardValue));
        Assert.Equal([15, 50, 90, 120], new[] { -1, 0, 1500, 3000 }.Select(CanastaGame.InitialMeldRequirement));
    }

    [Theory]
    [InlineData(2, 15)]
    [InlineData(4, 11)]
    public void The_deal_and_draw_size_follow_the_player_mode(int players, int handSize)
    {
        var game = new CanastaGame(players, shuffle: _ => { });

        Assert.All(Enumerable.Range(0, players), player => Assert.Equal(handSize, game.Hand(player).Count));
        Assert.True(game.DiscardCount > 0);
        Assert.Equal(108, game.DeckCount + game.DiscardCount
            + Enumerable.Range(0, players).Sum(player => game.Hand(player).Count)
            + game.RedThrees(0).Count + game.RedThrees(1).Count);
        while (game.CanPlayRedThree(game.Turn))
        {
            var redThree = game.Hand(game.Turn).First(card => card.IsRedThree);
            Assert.True(game.TryPlayRedThree(game.Turn, redThree, out var playError), playError);
        }

        Assert.True(game.TryDraw(game.Turn, out var error), error);

        Assert.Equal(handSize + (players == 2 ? 2 : 1), game.Hand(game.Turn).Count);
    }

    [Fact]
    public void The_cards_drawn_are_marked_until_the_player_acts_after_the_other_player()
    {
        var game = new CanastaGame(2, shuffle: _ => { });
        var first = game.Turn;
        var dealt = game.Hand(first).ToList();
        DrawWithRedThrees(game);
        var drawn = game.Hand(first).Except(dealt).ToList();
        Assert.NotEmpty(drawn);
        Assert.Equal(drawn.OrderBy(c => c.ToString()), game.DrawnCards(first).OrderBy(c => c.ToString()));
        Assert.True(game.TryDiscard(first, game.Hand(first).First(dealt.Contains), out var error), error);

        var second = game.Turn;
        var secondDealt = game.Hand(second).ToList();
        DrawWithRedThrees(game);
        Assert.True(game.TryDiscard(second, game.Hand(second).First(secondDealt.Contains), out error), error);
        Assert.Equal(drawn.OrderBy(c => c.ToString()), game.DrawnCards(first).OrderBy(c => c.ToString()));

        DrawWithRedThrees(game);
        Assert.Empty(drawn.Intersect(game.DrawnCards(first)));
        Assert.NotEmpty(game.DrawnCards(first));
    }

    private static void DrawWithRedThrees(CanastaGame game)
    {
        var player = game.Turn;
        while (game.CanPlayRedThree(player))
        {
            Assert.True(game.TryPlayRedThree(player, game.Hand(player).First(card => card.IsRedThree), out var playError), playError);
        }

        Assert.True(game.TryDraw(player, out var error), error);
    }

    [Fact]
    public void A_red_three_in_the_initial_hand_must_be_played_before_drawing()
    {
        var game = PreparedGame(
            ["3♦#1", "A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "Q♣#1", "Q♦#1", "J♣#1", "J♦#1"],
            "A♥#2");
        var redThree = game.Hand(0).Single(card => card.IsRedThree);

        Assert.Empty(game.RedThrees(0));
        Assert.True(game.CanPlayRedThree(0));
        Assert.False(game.TryDraw(0, out var error));
        Assert.Equal("Play your red threes before continuing", error);
        Assert.True(game.TryPlayRedThree(0, redThree, out error), error);

        Assert.Equal([redThree], game.RedThrees(0));
        Assert.DoesNotContain(redThree, game.Hand(0));
        Assert.Equal(11, game.Hand(0).Count);
        Assert.True(game.TryDraw(0, out error), error);
    }

    [Fact]
    public void A_red_three_drawn_from_the_stock_must_be_played_before_other_actions()
    {
        var game = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "Q♣#1", "Q♦#1", "Q♥#1", "J♣#1", "J♦#1"],
            "3♦#1");
        Assert.True(game.TryDraw(0, out var error), error);
        var redThree = game.Hand(0).Single(card => card.IsRedThree);
        var stockAfterDraw = game.DeckCount;

        Assert.Empty(game.RedThrees(0));
        Assert.True(game.CanPlayRedThree(0));
        Assert.False(game.TryDiscard(0, redThree, out error));
        Assert.Equal("Play your red threes before continuing", error);
        Assert.True(game.TryPlayRedThree(0, redThree, out error), error);

        Assert.Equal([redThree], game.RedThrees(0));
        Assert.Equal(stockAfterDraw - 1, game.DeckCount);
        Assert.DoesNotContain(redThree, game.Hand(0));
        Assert.Equal(12, game.Hand(0).Count);
    }

    [Fact]
    public void Replacing_red_threes_plays_the_entire_chain_and_keeps_replacements()
    {
        var game = PreparedGame(
            ["3♦#1", "3♥#1", "A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "Q♣#1", "Q♦#1", "J♣#1"],
            "3♦#2", "7♥#1", "8♥#1", "9♥#1");
        var stock = game.DeckCount;

        Assert.False(game.TryPlayRedThrees(1, out var error));
        Assert.Equal("It is not your turn", error);
        Assert.True(game.TryPlayRedThrees(0, out error), error);

        Assert.Equal(3, game.RedThrees(0).Count);
        Assert.All(game.RedThrees(0), card => Assert.True(card.IsRedThree));
        Assert.Equal(stock - 3, game.DeckCount);
        Assert.DoesNotContain(game.Hand(0), card => card.IsRedThree);
        Assert.Contains(CanastaCard.Parse("7♥#1"), game.Hand(0));
        Assert.Contains(CanastaCard.Parse("8♥#1"), game.Hand(0));
        Assert.False(game.TryPlayRedThrees(0, out error));
        Assert.Equal("Choose a red three from your hand", error);
    }

    [Fact]
    public void Multiple_opening_melds_count_together_and_fail_atomically()
    {
        var game = PreparedGame(
            ["J♣#1", "J♦#1", "J♠#1", "6♣#1", "6♦#1", "6♥#1", "2♦#1",
                "K♣#1", "Q♣#1", "9♣#1", "8♣#1"], "5♣#2");
        Assert.True(game.TryDraw(0, out var error), error);
        var cards = game.Hand(0).Where(card => card.Card.Rank is 11 or 6).ToArray();

        Assert.Equal(45, cards.Sum(CanastaGame.CardValue));
        Assert.False(game.TryMeldMultiple(0, cards, null, out error));
        Assert.Equal("Your first meld does not meet the minimum points", error);
        Assert.Empty(game.TeamMelds(0));
        Assert.All(cards, card => Assert.Contains(card, game.Hand(0)));

        var withWild = cards.Append(game.Hand(0).Single(card => card.Card.Rank == 2)).ToArray();
        Assert.False(game.TryMeldMultiple(0, withWild, [7], out error));
        Assert.Empty(game.TeamMelds(0));
        Assert.All(withWild, card => Assert.Contains(card, game.Hand(0)));
        var incompleteSixes = withWild.Where(card => card.Card != CanastaCard.Parse("6♥#1").Card).ToArray();
        Assert.False(game.TryMeldMultiple(0, incompleteSixes, [11], out error));
        Assert.Empty(game.TeamMelds(0));
        Assert.True(game.TryMeldMultiple(0, incompleteSixes, [6], out error), error);
        Assert.Equal(2, game.TeamMelds(0).Count);
        Assert.Contains(game.TeamMelds(0).Single(meld => meld.Rank == 6).Cards, card => card.Card.Rank == 2);
        Assert.All(incompleteSixes, card => Assert.DoesNotContain(card, game.Hand(0)));
    }

    [Fact]
    public void Multi_meld_can_assign_wildcards_to_an_existing_meld()
    {
        var game = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "2♦#1",
                "Q♣#1", "J♣#1", "9♣#1", "8♣#1"], "5♣#2");
        Assert.True(game.TryDraw(0, out var error), error);
        var aces = game.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray();
        Assert.True(game.TryMeld(0, Card.Ace, aces, out error), error);
        var cards = game.Hand(0).Where(card => card.Card.Rank is 13 or 2).ToArray();

        Assert.True(game.TryMeldMultiple(0, cards, [Card.Ace], out error), error);
        Assert.Contains(game.TeamMelds(0).Single(meld => meld.Rank == Card.Ace).Cards, card => card.Card.Rank == 2);
        Assert.Equal(3, game.TeamMelds(0).Single(meld => meld.Rank == 13).Cards.Count);
    }

    [Fact]
    public void Wild_cards_can_be_split_between_melds_with_one_rank_for_each()
    {
        var game = PreparedGame(
            ["6♣#1", "6♦#1", "2♦#1", "K♣#1", "K♦#1", "JOKER#1",
                "Q♣#1", "J♣#1", "9♣#1", "8♣#1", "7♣#1"], "5♣#2");
        Assert.True(game.TryDraw(0, out var error), error);
        var cards = Cards("6♣ 6♦ 2♦ K♣ K♦ JOKER");

        Assert.False(game.TryMeldMultiple(0, cards, [6], out error));
        Assert.Equal("Choose cards from your hand for a valid meld", error);
        Assert.False(game.TryMeldMultiple(0, cards, [6, 6], out error));
        Assert.Empty(game.TeamMelds(0));
        Assert.True(game.TryMeldMultiple(0, cards, [6, 13], out error), error);

        Assert.Equal(["6♣#1", "6♦#1", "2♦#1"], game.TeamMelds(0).Single(meld => meld.Rank == 6).Cards.Select(card => card.ToString()));
        Assert.Equal(["K♣#1", "K♦#1", "JOKER#1"], game.TeamMelds(0).Single(meld => meld.Rank == 13).Cards.Select(card => card.ToString()));
    }

    [Fact]
    public void Multiple_initial_melds_can_meet_the_minimum_exactly_without_wildcards()
    {
        var game = PreparedGame(
            ["J♣#1", "J♦#1", "J♠#1", "6♣#1", "6♣#2", "6♦#1", "6♥#1",
                "K♣#1", "Q♣#1", "9♣#1", "8♣#1"], "5♣#2");
        Assert.True(game.TryDraw(0, out var error), error);
        var cards = game.Hand(0).Where(card => card.Card.Rank is 11 or 6).ToArray();

        Assert.Equal(50, cards.Sum(CanastaGame.CardValue));
        Assert.True(game.TryMeldMultiple(0, cards, null, out error), error);
        Assert.Equal(2, game.TeamMelds(0).Count);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(11)]
    public void Three_jacks_three_sixes_and_a_wildcard_open_for_65_points(int wildRank)
    {
        var game = PreparedGame(
            ["J♣#1", "J♦#1", "J♠#1", "6♣#1", "6♦#1", "6♥#1", "2♦#1",
                "K♣#1", "Q♣#1", "9♣#1", "8♣#1"], "5♣#2");
        Assert.True(game.TryDraw(0, out var error), error);
        var cards = game.Hand(0).Where(card => card.Card.Rank is 11 or 6 or 2).ToArray();

        Assert.Equal(65, cards.Sum(CanastaGame.CardValue));
        Assert.True(game.TryMeldMultiple(0, cards, [wildRank], out error), error);
        Assert.Contains(game.TeamMelds(0).Single(meld => meld.Rank == wildRank).Cards, card => card.Card.Rank == 2);
    }

    [Fact]
    public void Multiple_melds_cannot_go_out_without_a_canasta()
    {
        var game = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1",
                "Q♣#1", "Q♦#1", "Q♥#1", "J♣#1", "J♦#1"], "J♥#1");
        Assert.True(game.TryDraw(0, out var error), error);
        var cards = game.Hand(0).ToArray();

        Assert.False(game.TryMeldMultiple(0, cards, null, out error));
        Assert.Equal("You need a canasta before going out", error);
        Assert.Empty(game.TeamMelds(0));
        Assert.Equal(cards, game.Hand(0));
    }

    [Fact]
    public void A_frozen_discard_pile_requires_two_natural_matches_even_when_the_team_has_that_meld()
    {
        var game = PreparedAceMeldGame(acesInFirstHand: 3);
        OpenAceMeldAndFreezePile(game);
        DiscardAnAceForEachOpponent(game);

        Assert.True(game.DiscardFrozen);
        Assert.Equal(0, game.Hand(0).Count(card => card.Card.Rank == Card.Ace));
        Assert.True(game.TryTakeDiscard(0, out var error), error);
        var top = game.TakingDiscardCard!;

        Assert.False(game.TryMeld(0, Card.Ace, [top], out error));
        Assert.Equal("Meld the top card of the discard pile with a natural pair of its rank from your hand", error);
        Assert.True(game.TryUndoTakingDiscard(0, out error), error);
        Assert.True(game.DiscardFrozen);
        Assert.Equal(top, game.Discard);
    }

    [Fact]
    public void Taking_a_frozen_discard_pile_adds_its_natural_pair_to_the_existing_meld()
    {
        var game = PreparedAceMeldGame(acesInFirstHand: 5);
        OpenAceMeldAndFreezePile(game);
        DiscardAnAceForEachOpponent(game);

        Assert.True(game.CanTakeDiscard(0));
        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.True(game.TryMeld(0, Card.Ace, game.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray(), out error), error);

        Assert.False(game.IsTakingDiscard);
        Assert.Equal(6, game.TeamMelds(0).Single().Cards.Count);
        Assert.Equal(0, game.DiscardCount);
        Assert.False(game.DiscardFrozen);
        Assert.True(game.HasMelded(0));
    }

    [Fact]
    public void A_player_cannot_meld_away_or_discard_their_last_cards_without_a_canasta()
    {
        var meldGame = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "Q♣#1", "Q♦#1", "Q♥#1", "J♣#1", "J♦#1"],
            "J♥#1");
        Assert.True(meldGame.TryDraw(0, out var error), error);
        foreach (var rank in new[] { Card.Ace, 13, 12 })
        {
            Assert.True(meldGame.TryMeld(0, rank, meldGame.Hand(0).Where(card => card.Card.Rank == rank).ToArray(), out error), error);
        }

        Assert.Equal(3, meldGame.Hand(0).Count);
        Assert.False(meldGame.TryMeld(0, 11, meldGame.Hand(0).ToArray(), out error));
        Assert.Equal("You need a canasta before going out", error);

        var discardGame = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "K♠#1", "Q♣#1", "Q♦#1", "Q♥#1", "Q♠#1"],
            "5♣#2");
        Assert.True(discardGame.TryDraw(0, out error), error);
        foreach (var (rank, count) in new[] { (Card.Ace, 3), (13, 4) })
        {
            Assert.True(discardGame.TryMeld(0, rank, discardGame.Hand(0).Where(card => card.Card.Rank == rank).Take(count).ToArray(), out error), error);
        }

        Assert.False(discardGame.TryMeld(0, 12, discardGame.Hand(0).Where(card => card.Card.Rank == 12).ToArray(), out error));
        Assert.Equal("You cannot meld down to one card unless you can go out", error);
        Assert.Equal(5, discardGame.Hand(0).Count);
    }

    [Fact]
    public void A_four_player_partner_may_go_out_without_asking()
    {
        var game = PreparedGoOutGame();
        SetUpGoOut(game, out var error);

        Assert.True(game.TryMeld(0, 13, game.Hand(0).Where(card => card.Card.Rank == 13).ToArray(), out error), error);
        Assert.True(game.TryDiscard(0, game.Hand(0).Single(), out error), error);
        Assert.Equal(CanastaPhase.RoundOver, game.Phase);
    }

    [Fact]
    public void A_partners_answer_binds_the_player_who_asked()
    {
        var declinedGame = PreparedGoOutGame();
        Assert.True(declinedGame.TryDraw(0, out var error), error);
        Assert.True(declinedGame.CanAskToGoOut(0));
        Assert.True(declinedGame.TryAskToGoOut(0, out error), error);
        Assert.True(declinedGame.CanAnswerGoOut(2));
        Assert.False(declinedGame.TryMeld(0, Card.Ace, declinedGame.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray(), out error));
        Assert.Equal("Wait for your partner's answer", error);
        Assert.True(declinedGame.TryAnswerGoOut(2, approve: false, out error), error);
        Assert.True(declinedGame.TryMeld(0, Card.Ace, declinedGame.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray(), out error), error);
        Assert.False(declinedGame.TryMeld(0, 13, declinedGame.Hand(0).Where(card => card.Card.Rank == 13).ToArray(), out error));
        Assert.Equal("You cannot meld down to one card unless you can go out", error);
        Assert.Equal(5, declinedGame.Hand(0).Count);

        var approvedGame = PreparedGoOutGame();
        Assert.True(approvedGame.TryDraw(0, out error), error);
        Assert.True(approvedGame.TryAskToGoOut(0, out error), error);
        Assert.True(approvedGame.TryAnswerGoOut(2, approve: true, out error), error);
        Assert.True(approvedGame.TryMeld(0, Card.Ace, approvedGame.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray(), out error), error);
        Assert.False(approvedGame.TryDiscard(0, approvedGame.Hand(0).First(card => card.Card.Rank == 13), out error));
        Assert.Equal("Your partner said yes, so go out this turn", error);
        Assert.True(approvedGame.TryMeld(0, 13, approvedGame.Hand(0).Where(card => card.Card.Rank == 13).ToArray(), out error), error);
        Assert.True(approvedGame.TryDiscard(0, approvedGame.Hand(0).Single(), out error), error);
        Assert.Equal(CanastaPhase.RoundOver, approvedGame.Phase);
        Assert.True(approvedGame.LastResult!.Concealed);

        Assert.False(approvedGame.TryNextRound(approvedGame.RoundNumber + 1, out error));
        Assert.True(approvedGame.TryNextRound(approvedGame.RoundNumber, out error), error);
        Assert.Equal(2, approvedGame.RoundNumber);
        Assert.Equal(CanastaPhase.Playing, approvedGame.Phase);
        Assert.Null(approvedGame.LastResult);
    }

    [Fact]
    public void Asking_to_go_out_is_only_offered_right_after_drawing_and_when_the_player_can_go_out()
    {
        var melded = PreparedGoOutGame();
        Assert.False(melded.CanAskToGoOut(0));
        SetUpGoOut(melded, out var error);
        Assert.True(melded.CanGoOutThisTurn(0));
        Assert.False(melded.CanAskToGoOut(0));
        Assert.False(melded.TryAskToGoOut(0, out error));
        Assert.Equal("You cannot ask to go out now", error);

        var noCanasta = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1", "Q♣#1", "Q♦#1", "Q♥#1", "J♣#1", "J♦#1"],
            "J♥#1");
        Assert.True(noCanasta.TryDraw(0, out error), error);
        Assert.False(noCanasta.CanGoOutThisTurn(0));
        Assert.False(noCanasta.CanAskToGoOut(0));
        Assert.False(noCanasta.TryAskToGoOut(0, out error));
        Assert.Equal("You cannot ask to go out now", error);

        var leftOver = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "A♦#2", "K♣#1", "K♦#1", "Q♥#1", "J♣#1", "9♣#1"],
            "A♥#2");
        Assert.True(leftOver.TryDraw(0, out error), error);
        Assert.False(leftOver.CanAskToGoOut(0));

        var withWilds = PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "2♣#1", "K♣#1", "K♦#1", "K♥#1", "JOKER#1", "9♣#1"],
            "2♦#1");
        Assert.True(withWilds.TryDraw(0, out error), error);
        Assert.True(withWilds.CanAskToGoOut(0));
    }

    [Fact]
    public void Asking_to_go_out_is_offered_after_melding_the_top_card_of_the_pile()
    {
        var game = PreparedGameWithDiscard("7♣#1",
            ["7♠#1", "7♥#1", "7♦#1", "A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "A♦#2", "A♥#2", "K♣#1"]);
        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.True(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank is 7 or Card.Ace).ToArray(), null, out error), error);

        Assert.False(game.IsTakingDiscard);
        Assert.True(game.CanAskToGoOut(0));
        Assert.True(game.TryAskToGoOut(0, out error), error);
        Assert.True(game.TryAnswerGoOut(2, approve: true, out error), error);
        Assert.True(game.TryDiscard(0, game.Hand(0).Single(), out error), error);
        Assert.Equal(CanastaPhase.RoundOver, game.Phase);
    }

    [Fact]
    public void Drawing_from_an_empty_stock_ends_the_round_unless_the_pile_can_be_taken()
    {
        var game = new CanastaGame(4, shuffle: _ => { });
        while (game.DeckCount > 0)
        {
            var player = game.Turn;
            if (game.CanPlayRedThree(player))
            {
                Assert.True(game.TryPlayRedThrees(player, out var redError), redError);
            }

            Assert.True(game.TryDraw(player, out var error), error);
            if (game.CanPlayRedThree(player))
            {
                Assert.True(game.TryPlayRedThrees(player, out error), error);
            }

            var discard = game.Hand(player).FirstOrDefault(card => card.IsJoker || card.Card.Rank == Card.Two)
                ?? game.Hand(player).First(card => !card.IsRedThree);
            Assert.True(game.TryDiscard(player, discard, out error), error);
        }

        Assert.True(game.TryDraw(game.Turn, out var drawError), drawError);
        Assert.Equal(CanastaPhase.RoundOver, game.Phase);
        Assert.NotNull(game.LastResult);
    }

    [Fact]
    public void Taking_the_pile_to_open_needs_the_minimum_in_one_meld_with_the_top_card()
    {
        var game = PreparedGameWithDiscard("7♣#1",
            ["7♠#1", "7♥#1", "K♣#1", "K♦#1", "K♥#1", "A♣#1", "A♦#1", "A♥#1", "Q♣#1", "J♣#1", "9♣#1"]);
        var faceDown = game.DiscardCount - 1;

        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.Equal(faceDown, game.FaceDownCount);
        var hand = game.Hand(0).ToArray();
        Assert.False(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank == 7).ToArray(), null, out error));
        Assert.Equal("Your first meld does not meet the minimum points", error);
        Assert.False(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank is 7 or 13).ToArray(), null, out error));
        Assert.Equal("Your first meld does not meet the minimum points", error);
        Assert.Equal(hand, game.Hand(0));
        Assert.Empty(game.TeamMelds(0));
        Assert.False(game.HasMelded(0));
        Assert.True(game.IsTakingDiscard);
        Assert.False(game.TryDiscard(0, game.Hand(0).First(card => card.Card.Rank == 12), out error));
        Assert.Equal("Meld the top card of the discard pile, or undo", error);

        Assert.True(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank is 7 or 13 or Card.Ace).ToArray(), null, out error), error);

        Assert.True(game.HasMelded(0));
        Assert.False(game.IsTakingDiscard);
        Assert.Equal(3 + faceDown, game.Hand(0).Count);
        Assert.Equal(CanastaActionKind.TookDiscard, game.LastAction!.Kind);
        Assert.True(game.TryDiscard(0, game.Hand(0).First(card => card.Card.Rank == 12), out error), error);
    }

    [Fact]
    public void Wild_cards_in_the_hand_help_reach_the_minimum_when_taking_the_pile()
    {
        var game = PreparedGameWithDiscard("7♠#1",
            ["JOKER#1", "2♥#1", "4♣#1", "4♣#2", "4♦#1", "4♦#2", "7♦#1", "7♥#1", "K♣#1", "K♦#1", "Q♦#1"]);

        Assert.True(game.TryTakeDiscard(0, out var error), error);
        var melds = Cards("7♠ 7♦ 7♥ K♣ K♦ JOKER").Concat(game.Hand(0).Where(card => card.Card.Rank == 4)).ToArray();
        Assert.True(game.TryMeldMultiple(0, melds, [13], out error), error);

        Assert.True(game.HasMelded(0));
        Assert.False(game.IsTakingDiscard);
        Assert.Equal(3, game.TeamMelds(0).Count);
    }

    [Fact]
    public void A_hand_that_cannot_reach_the_minimum_undoes_taking_the_pile_and_draws()
    {
        var game = PreparedGameWithDiscard("7♣#1",
            ["7♠#1", "7♥#1", "K♣#1", "K♦#1", "Q♥#1", "A♣#1", "A♦#1", "9♥#1", "Q♣#1", "J♣#1", "9♣#1"]);
        var hand = game.Hand(0).ToArray();
        var pile = game.DiscardCount;

        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.False(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank == 7).ToArray(), null, out error));
        Assert.Equal("Your first meld does not meet the minimum points", error);
        Assert.Empty(game.TeamMelds(0));
        Assert.False(game.HasMelded(0));
        Assert.True(game.IsTakingDiscard);
        Assert.False(game.TryDraw(0, out error));

        Assert.True(game.TryUndoTakingDiscard(0, out error), error);
        Assert.Equal(hand, game.Hand(0));
        Assert.Empty(game.TeamMelds(0));
        Assert.Equal(pile, game.DiscardCount);
        Assert.Equal(CanastaCard.Parse("7♣#1"), game.Discard);
        Assert.Equal(CanastaActionKind.UndidTakingDiscard, game.LastAction!.Kind);
        Assert.True(game.TryDraw(0, out error), error);
    }

    [Fact]
    public void Red_threes_in_the_pile_go_to_the_team_when_the_pile_is_shown()
    {
        var game = PreparedGameWithDiscard("7♣#1",
            ["7♠#1", "7♥#1", "K♣#1", "K♦#1", "K♥#1", "A♣#1", "A♦#1", "A♥#1", "Q♣#1", "J♣#1", "9♣#1"], [], "3♦#1");
        Assert.True(game.DiscardFrozen);
        Assert.Equal(2, game.DiscardCount);

        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.True(game.TryMeldMultiple(0, game.Hand(0).Where(card => card.Card.Rank is 7 or 13 or Card.Ace).ToArray(), null, out error), error);

        Assert.False(game.IsTakingDiscard);
        Assert.Equal([CanastaCard.Parse("3♦#1")], game.RedThrees(0));
        Assert.DoesNotContain(game.Hand(0), card => card.IsRedThree);
        Assert.False(game.DiscardFrozen);
    }

    [Fact]
    public void A_black_three_on_the_discard_pile_cannot_be_taken()
    {
        var game = PreparedGameWithDiscard("3♣#1",
            ["7♠#1", "7♥#1", "K♣#1", "K♦#1", "Q♥#1", "A♣#1", "A♦#1", "9♥#1", "Q♣#1", "J♣#1", "9♣#1"]);

        Assert.False(game.CanTakeDiscard(0));
        Assert.False(game.TryTakeDiscard(0, out var error));
        Assert.Equal("The top card of the discard pile cannot be melded", error);
    }

    [Fact]
    public void Two_players_cannot_take_the_pile_when_it_would_leave_one_card_they_cannot_discard()
    {
        var game = PreparedTwoPlayerGame(
            "9♣#1 9♦#1 K♣#1 K♦#1 K♥#1 K♠#1 K♣#2 K♦#2 K♥#2 Q♣#1 Q♦#1 Q♥#1 10♣#1 10♦#1 4♣#1",
            "10♠#1 3♠#1 3♣#1 4♦#1 5♦#1 6♦#1 7♦#1 8♦#1 J♦#1 J♥#1 J♠#1 A♠#1 A♣#1 7♣#1 8♣#1",
            "9♥#1",
            "5♠#1 6♠#1");

        Assert.True(game.TryTakeDiscard(0, out var error), error);
        Assert.True(game.TryMeld(0, 13, Cards("K♣ K♦ K♥ K♠").Concat(Cards("K♣ K♦ K♥").Select(card => card with { Copy = 2 })).ToArray(), out error), error);
        Assert.True(game.TryMeld(0, 9, Cards("9♥ 9♣ 9♦"), out error), error);
        Assert.False(game.IsTakingDiscard);
        Assert.True(game.TryMeld(0, 12, Cards("Q♣ Q♦ Q♥"), out error), error);
        Assert.True(game.TryDiscard(0, CanastaCard.Parse("4♣#1"), out error), error);
        Assert.True(game.TryDraw(1, out error), error);
        Assert.True(game.TryDiscard(1, CanastaCard.Parse("10♠#1"), out error), error);

        Assert.Equal(2, game.Hand(0).Count);
        Assert.True(game.TryTakeDiscard(0, out error), error);
        Assert.Equal(1, game.FaceDownCount);
        Assert.False(game.TryMeld(0, 10, Cards("10♠ 10♣ 10♦"), out error));
        Assert.Equal("You cannot meld down to one card unless you can go out", error);
        Assert.True(game.TryUndoTakingDiscard(0, out error), error);
        Assert.True(game.TryDraw(0, out error), error);
    }

    private static CanastaGame PreparedTwoPlayerGame(string firstHand, string secondHand, string flipped, string draws)
    {
        var deck = CanastaCard.Deck().ToList();
        var hands = new[] { firstHand, secondHand }.Select(hand => hand.Split(' ').Select(CanastaCard.Parse).ToArray()).ToArray();
        var flip = CanastaCard.Parse(flipped);
        var drawn = draws.Split(' ').Select(CanastaCard.Parse).ToArray();
        foreach (var card in hands.SelectMany(hand => hand).Append(flip).Concat(drawn))
        {
            Assert.True(deck.Remove(card), card.ToString());
        }

        var dealOrder = Enumerable.Range(0, 15).SelectMany(index => hands.Select(hand => hand[index])).ToArray();
        var arrangedDeck = deck.Concat(drawn.Reverse()).Append(flip).Concat(dealOrder.Reverse()).ToArray();
        return new CanastaGame(2, shuffle: cards => Array.Copy(arrangedDeck, cards, cards.Length));
    }

    private static CanastaGame PreparedGoOutGame() =>
        PreparedGame(
            ["A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "A♦#2",
                "K♣#1", "K♦#1", "K♥#1", "K♠#1", "Q♣#1"],
            "A♥#2");

    private static void SetUpGoOut(CanastaGame game, out string? error)
    {
        Assert.True(game.TryDraw(0, out error), error);
        Assert.True(game.TryMeld(0, Card.Ace, game.Hand(0).Where(card => card.Card.Rank == Card.Ace).ToArray(), out error), error);
    }

    private static CanastaGame PreparedAceMeldGame(int acesInFirstHand)
    {
        var deck = CanastaCard.Deck().ToList();
        var hands = Enumerable.Range(0, 4).Select(_ => new List<CanastaCard>()).ToArray();
        var aces = deck.Where(card => card.Card.Rank == Card.Ace).ToList();
        hands[0].AddRange(aces.Take(acesInFirstHand));
        hands[1].Add(aces[acesInFirstHand]);
        hands[2].Add(aces[acesInFirstHand + 1]);
        hands[3].Add(aces[acesInFirstHand + 2]);

        foreach (var card in hands.SelectMany(hand => hand))
        {
            deck.Remove(card);
        }

        var wild = deck.First(card => card.Card.Rank == Card.Two && card.Card.Suit == Suit.Clubs);
        hands[0].Add(wild);
        deck.Remove(wild);

        foreach (var hand in hands)
        {
            while (hand.Count < 11)
            {
                var card = deck.First(candidate => !candidate.IsRedThree);
                hand.Add(card);
                deck.Remove(card);
            }
        }

        var dealOrder = Enumerable.Range(0, 11)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return new CanastaGame(4, shuffle: cards => Array.Copy(arrangedDeck, cards, cards.Length));
    }

    private static CanastaGame PreparedGame(string[] firstHand, params string[] firstDraws) =>
        PreparedGameWithDiscard(null, firstHand, firstDraws);

    private static CanastaGame PreparedGameWithDiscard(string? discard, string[] firstHand, params string[] firstDraws) =>
        PreparedGameWithDiscard(discard, firstHand, firstDraws, null);

    // With `under`, a red three or wild card turned over before the discard, so it lies under it in the pile.
    private static CanastaGame PreparedGameWithDiscard(string? discard, string[] firstHand, string[] firstDraws, string? under)
    {
        var deck = CanastaCard.Deck().ToList();
        var underCard = under is null ? null : CanastaCard.Parse(under);
        if (underCard is not null)
        {
            deck.Remove(underCard);
        }

        var hands = Enumerable.Range(0, 4).Select(_ => new List<CanastaCard>()).ToArray();
        hands[0].AddRange(firstHand.Select(CanastaCard.Parse));
        var draws = firstDraws.Select(CanastaCard.Parse).ToArray();
        foreach (var draw in draws)
        {
            deck.Remove(draw);
        }
        foreach (var card in hands[0])
        {
            deck.Remove(card);
        }

        var fixedDiscard = discard is null ? null : CanastaCard.Parse(discard);
        if (fixedDiscard is not null)
        {
            deck.Remove(fixedDiscard);
        }

        foreach (var hand in hands)
        {
            while (hand.Count < 11)
            {
                var card = deck.First(candidate => !candidate.IsRedThree);
                hand.Add(card);
                deck.Remove(card);
            }
        }

        var openingDiscard = fixedDiscard
            ?? deck.First(card => !card.IsRedThree && !card.IsJoker && card.Card.Rank != Card.Two);
        deck.Remove(openingDiscard);
        deck.AddRange(draws.Reverse());
        deck.Add(openingDiscard);
        if (underCard is not null)
        {
            deck.Add(underCard);
        }

        var dealOrder = Enumerable.Range(0, 11)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return new CanastaGame(4, shuffle: cards => Array.Copy(arrangedDeck, cards, cards.Length));
    }

    private static void OpenAceMeldAndFreezePile(CanastaGame game)
    {
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.True(game.TryMeld(0, Card.Ace, game.Hand(0).Where(card => card.Card.Rank == Card.Ace).Take(3).ToArray(), out error), error);
        var wild = game.Hand(0).Single(card => card.Card.Rank == Card.Two && card.Card.Suit == Suit.Clubs);
        Assert.True(game.TryDiscard(0, wild, out error), error);
    }

    private static void DiscardAnAceForEachOpponent(CanastaGame game)
    {
        foreach (var player in Enumerable.Range(1, 3))
        {
            Assert.Equal(player, game.Turn);
            Assert.True(game.TryDraw(player, out var error), error);
            var ace = game.Hand(player).First(card => card.Card.Rank == Card.Ace);
            Assert.True(game.TryDiscard(player, ace, out error), error);
        }
    }

    private static CanastaCard[] Cards(string values) =>
        values.Split(' ').Select(value => CanastaCard.Parse($"{value}#1")).ToArray();
}
