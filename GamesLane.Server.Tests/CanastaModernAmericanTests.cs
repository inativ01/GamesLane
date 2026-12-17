using GamesLane.Server.Games.Canasta;
using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Tests;

public class CanastaModernAmericanTests
{
    private static readonly CanastaRules Modern = new(CanastaRules.ModernTarget, CanastaVariant.ModernAmerican);

    [Fact]
    public void The_variant_needs_four_players_and_the_8500_target()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanastaGame(2, Modern));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CanastaGame(4, new CanastaRules(5000, CanastaVariant.ModernAmerican)));
        Assert.Equal([125, 125, 155, 180], new[] { -50, 2995, 4995, 5000 }.Select(CanastaGame.ModernMinimum));
    }

    [Fact]
    public void The_deal_is_13_cards_with_an_empty_discard_pile_and_a_stock_of_56()
    {
        var game = new CanastaGame(4, Modern, _ => { });

        Assert.All(Enumerable.Range(0, 4), player => Assert.Equal(13, game.Hand(player).Count));
        Assert.Equal(0, game.DiscardCount);
        Assert.False(game.DiscardFrozen);
        Assert.Equal(56, game.DeckCount);
    }

    [Fact]
    public void Straights_pairs_and_garbage_are_the_special_hands()
    {
        Assert.Equal(CanastaSpecialHand.Straight,
            CanastaGame.AnalyzeSpecialHand(Hand("2♣ 3♣ 4♣ 5♣ 6♣ 7♣ 8♣ 9♣ 10♣ J♣ Q♣ K♣ A♣ JOKER")));
        Assert.Equal(CanastaSpecialHand.Pairs,
            CanastaGame.AnalyzeSpecialHand(Hand("4♣ 4♦ 5♣ 5♦ 7♣ 7♦ 8♣ 8♦ 9♣ 9♦ 10♣ 10♦ Q♣ Q♦")));
        Assert.Equal(CanastaSpecialHand.PairsWithWilds,
            CanastaGame.AnalyzeSpecialHand(Hand("2♣ 2♦ 6♣ 6♦ 7♣ 7♦ 9♣ 9♦ J♣ J♦ K♣ K♦ A♣ A♦")));
        Assert.Null(CanastaGame.AnalyzeSpecialHand(Hand("2♣ 2♦ 6♣ 6♦ 8♣ 8♦ 9♣ 9♦ J♣ J♦ K♣ K♦ Q♣ Q♦")));
        Assert.Equal(CanastaSpecialHand.Garbage,
            CanastaGame.AnalyzeSpecialHand(Hand("4♣ 4♦ 4♥ 4♠ 5♣ 5♦ 5♥ 5♠ 9♣ 9♦ 9♥ J♣ J♦ J♥")));
        Assert.Null(CanastaGame.AnalyzeSpecialHand(Hand("4♣ 4♦ 4♥ 4♠ 5♣ 5♦ 5♥ 5♠ 9♣ 9♦ 9♥ J♣ J♦ JOKER")));
    }

    [Fact]
    public void A_team_that_has_not_melded_goes_out_at_once_with_a_straight_for_3000()
    {
        var game = PreparedGame(["2♣", "3♣", "4♣", "5♣", "6♣", "7♣", "8♣", "10♣", "J♣", "Q♣", "K♣", "A♣", "JOKER"], null, null, null,
            "9♣");

        Assert.False(game.CanDeclareSpecialHand(0));
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.True(game.CanDeclareSpecialHand(0));
        Assert.True(game.TryDeclareSpecialHand(0, out error), error);

        Assert.Equal(CanastaPhase.RoundOver, game.Phase);
        Assert.Equal("Straight", game.LastResult!.SpecialHand);
        Assert.Equal(3000, game.LastResult.Points[0]);
        Assert.Equal(3000, game.Scores[0]);
        Assert.True(game.LastResult.Points[1] < 0);
    }

    [Fact]
    public void The_first_meld_needs_the_minimum_from_the_hand_and_a_pure_meld()
    {
        var game = PreparedGame(["A♣", "A♦", "A♥", "K♣", "K♦", "K♥", "Q♣", "Q♦", "Q♥", "J♣", "J♦", "J♥", "9♣"], null, null, null,
            "4♣");
        Assert.True(game.TryDraw(0, out var error), error);

        Assert.False(game.TryMeldMultiple(0, Hand("A♣ A♦ A♥ K♣ K♦ K♥"), null, out error));
        Assert.Equal("Your first meld does not meet the minimum points", error);
        Assert.True(game.TryMeldMultiple(0, Hand("A♣ A♦ A♥ K♣ K♦ K♥ Q♣ Q♦ Q♥ J♣ J♦ J♥"), null, out error), error);
        Assert.True(game.HasMelded(0));
        Assert.Equal(4, game.TeamMelds(0).Count);
    }

    [Fact]
    public void Wild_cards_only_join_a_meld_that_has_five_natural_cards_and_never_sevens()
    {
        var game = PreparedGame(["A♣", "A♦", "A♥", "K♣", "K♦", "K♥", "Q♣", "Q♦", "Q♥", "J♣", "J♦", "J♥", "2♣"], null, null, null,
            "7♣");
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.True(game.TryMeldMultiple(0, Hand("A♣ A♦ A♥ K♣ K♦ K♥ Q♣ Q♦ Q♥ J♣ J♦ J♥"), null, out error), error);

        Assert.False(game.TryMeldMultiple(0, Hand("2♣"), [13], out error));
        Assert.Equal("Wild cards can only join a meld that already has five natural cards", error);
    }

    [Fact]
    public void Two_threes_must_be_replaced_but_one_may_be_kept_before_the_team_melds()
    {
        var one = PreparedGame(["3♣", "4♣", "5♣", "6♣", "8♣", "9♣", "10♣", "J♣", "Q♣", "K♣", "A♦", "5♦", "6♦"], null, null, null,
            "9♦");
        Assert.False(one.CanPlayRedThree(0));
        Assert.True(one.CanLayThree(0));
        Assert.True(one.TryDraw(0, out var error), error);

        var two = PreparedGame(["3♣", "3♦", "5♣", "6♣", "8♣", "9♣", "10♣", "J♣", "Q♣", "K♣", "A♦", "5♦", "6♦"], null, null, null,
            "9♦", "4♦");
        Assert.True(two.CanPlayRedThree(0));
        Assert.False(two.TryDraw(0, out error));
        Assert.Equal("Play your red threes before continuing", error);
        Assert.True(two.TryPlayRedThrees(0, out error), error);
        Assert.Equal([CanastaCard.Parse("3♣#1"), CanastaCard.Parse("3♦#1")], two.RedThrees(0));
        Assert.Equal(13, two.Hand(0).Count);
    }

    [Fact]
    public void An_ace_cannot_be_discarded_on_an_empty_pile_while_other_naturals_remain()
    {
        var game = PreparedGame(["A♣", "4♣", "5♣", "6♣", "8♣", "9♣", "10♣", "J♣", "Q♣", "K♣", "K♦", "5♦", "6♦"], null, null, null,
            "9♦");
        Assert.True(game.TryDraw(0, out var error), error);

        Assert.False(game.TryDiscard(0, Hand("A♣")[0], out error));
        Assert.Equal("You cannot discard that card on an empty discard pile", error);
        Assert.True(game.TryDiscard(0, Hand("9♦")[0], out error), error);
    }

    [Fact]
    public void Taking_the_pile_opens_from_the_hand_first_then_melds_the_top_card_with_a_natural_pair()
    {
        var game = PreparedGame(
            ["JOKER", "JOKER", "JOKER", "K♠", "K♠", "Q♣", "Q♦", "J♣", "J♦", "10♣", "10♦", "9♣", "9♦"],
            null, null, ["K♥", "5♣", "5♦", "6♣", "6♦", "8♣", "8♦", "9♥", "9♠", "10♥", "10♠", "Q♥", "Q♠"],
            "4♣");
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.True(game.TryDiscard(0, Hand("4♣")[0], out error), error);
        foreach (var player in new[] { 1, 2, 3 })
        {
            Assert.True(game.TryDraw(player, out error), error);
            var card = player == 3 ? Hand("K♥")[0] : game.Hand(player).First(c => !c.IsJoker && c.Card.Rank is >= 4 and <= 13 && c.Card.Rank != 7);
            Assert.True(game.TryDiscard(player, card, out error), error);
        }

        Assert.False(game.CanMeldNow(0));
        Assert.True(game.CanTakeDiscard(0));
        var pileBefore = game.DiscardCount;
        Assert.True(game.TryTakeDiscard(0, out error), error);
        var top = Hand("K♥")[0];
        Assert.Equal(top, game.TakingDiscardCard);
        Assert.Contains(top, game.Hand(0));
        Assert.Equal(pileBefore - 1, game.FaceDownCount);
        Assert.False(game.TryDraw(0, out error));
        Assert.Equal("Meld the top card of the discard pile, or undo", error);

        Assert.False(game.TryMeldMultiple(0, [top, .. Hand("K♠ K♠")], null, out error));
        Assert.Equal("Open with cards from your hand before melding the top card of the discard pile", error);
        Assert.True(game.TryMeldMultiple(0, Hand("JOKER JOKER JOKER"), null, out error), error);
        Assert.True(game.IsTakingDiscard);
        Assert.True(game.TryMeldMultiple(0, [top, .. Hand("K♠ K♠")], null, out error), error);

        Assert.False(game.IsTakingDiscard);
        Assert.Equal(3, game.TeamMelds(0).Single(m => m.Rank == 13).Cards.Count);
        Assert.Equal(CanastaGame.WildRank, game.TeamMelds(0)[0].Rank);
        Assert.Equal(0, game.DiscardCount);
        Assert.Equal(13 + 1 - 6 + pileBefore - 1, game.Hand(0).Count);
    }

    [Fact]
    public void Undoing_the_pile_puts_back_the_opening_melds_the_hand_and_the_pile()
    {
        var game = PreparedGame(
            ["JOKER", "JOKER", "JOKER", "K♠", "Q♣", "Q♦", "Q♥", "J♣", "J♦", "10♣", "10♦", "9♣", "9♦"],
            null, null, ["K♥", "5♣", "5♦", "6♣", "6♦", "8♣", "8♦", "9♥", "9♠", "10♥", "10♠", "Q♠", "4♦"],
            "4♣");
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.True(game.TryDiscard(0, Hand("4♣")[0], out error), error);
        foreach (var player in new[] { 1, 2, 3 })
        {
            Assert.True(game.TryDraw(player, out error), error);
            var card = player == 3 ? Hand("K♥")[0] : game.Hand(player).First(c => !c.IsJoker && c.Card.Rank is >= 4 and <= 13 && c.Card.Rank != 7);
            Assert.True(game.TryDiscard(player, card, out error), error);
        }

        var hand = game.Hand(0).ToArray();
        var pile = game.DiscardCount;
        Assert.True(game.TryTakeDiscard(0, out error), error);
        Assert.True(game.TryMeldMultiple(0, Hand("JOKER JOKER JOKER"), null, out error), error);
        Assert.False(game.TryMeldMultiple(0, [Hand("K♥")[0], Hand("K♠")[0]], null, out error));

        Assert.True(game.TryUndoTakingDiscard(0, out error), error);
        Assert.Equal(hand, game.Hand(0));
        Assert.Empty(game.TeamMelds(0));
        Assert.False(game.HasMelded(0));
        Assert.Equal(pile, game.DiscardCount);
        Assert.Equal(Hand("K♥")[0], game.Discard);
        Assert.True(game.TryDraw(0, out error), error);
    }

    [Fact]
    public void Asking_to_go_out_is_offered_once_the_team_has_opened_and_the_player_can_go_out()
    {
        var game = PreparedGame(["K♣", "K♣", "K♦", "K♦", "K♥", "K♥", "K♠", "J♣", "J♣", "J♦", "J♦", "Q♣", "Q♣"],
            ["J♥", "J♥"], ["J♠", "Q♠"], ["Q♥", "Q♥"], "Q♦", "5♣", "5♦", "5♥", "Q♦", "6♣", "6♦", "6♥");
        Assert.True(game.TryDraw(0, out var error), error);
        Assert.False(game.CanAskToGoOut(0));
        Assert.True(game.TryMeldMultiple(0, Hand("K♣ K♣ K♦ K♦ K♥ K♥ K♠ J♣ J♣ J♦ J♦"), null, out error), error);
        Assert.True(game.TryDiscard(0, Hand("Q♦")[0], out error), error);
        PlayOthers(game, Hand("J♥")[0], Hand("J♠")[0], Hand("Q♥")[0]);

        Assert.True(game.TryDraw(0, out error), error);
        Assert.False(game.CanGoOutThisTurn(0));
        Assert.False(game.CanAskToGoOut(0));
        Assert.True(game.TryDiscard(0, Hand("Q♦ Q♦")[1], out error), error);
        PlayOthers(game, Hand("J♥ J♥")[1], Hand("Q♠")[0], Hand("Q♥ Q♥")[1]);

        Assert.True(game.TryTakeDiscard(0, out error), error);
        Assert.True(game.TryMeld(0, 12, [Hand("Q♥ Q♥")[1], .. Hand("Q♣ Q♣")], out error), error);
        Assert.False(game.IsTakingDiscard);
        Assert.True(game.CanAskToGoOut(0));
        Assert.True(game.TryAskToGoOut(0, out error), error);
        Assert.False(game.CanAskToGoOut(0));
        Assert.True(game.TryAnswerGoOut(2, approve: true, out error), error);
        Assert.False(game.TryDiscard(0, Hand("J♥")[0], out error));
        Assert.Equal("Your partner said yes, so go out this turn", error);
        Assert.True(game.TryMeld(0, 11, Hand("J♥ J♠ J♥"), out error), error);
        Assert.True(game.TryMeld(0, 12, Hand("Q♦ Q♥ Q♦"), out error), error);
        Assert.True(game.TryDiscard(0, Hand("Q♠")[0], out error), error);
        Assert.Equal(CanastaPhase.RoundOver, game.Phase);
    }

    private static void PlayOthers(CanastaGame game, params CanastaCard[] discards)
    {
        foreach (var (player, card) in new[] { 1, 2, 3 }.Zip(discards))
        {
            Assert.True(game.TryDraw(player, out var error), error);
            Assert.True(game.TryDiscard(player, card, out error), error);
        }
    }

    private static CanastaCard[] Hand(string values) =>
        values.Split(' ').Select((value, index) => CanastaCard.Parse($"{value}#{1 + Count(values, value, index)}")).ToArray();

    private static int Count(string values, string value, int index) =>
        values.Split(' ').Take(index).Count(v => v == value);

    private static CanastaGame PreparedGame(string[] first, string[]? second, string[]? third, string[]? fourth, params string[] draws) =>
        PreparedGame(first, second, third, fourth, draws, null);

    private static CanastaGame PreparedGame(string[] first, string[]? second, string[]? third, string[]? fourth, string[] draws, object? _)
    {
        var deck = CanastaCard.Deck().ToList();
        var specified = new[] { first, second, third, fourth };
        var hands = specified.Select(cards => cards is null ? new List<CanastaCard>() : Parse(cards)).ToArray();
        var drawn = Parse(draws);
        foreach (var card in hands.SelectMany(hand => hand).Concat(drawn))
        {
            Assert.True(deck.Remove(card), card.ToString());
        }

        foreach (var hand in hands)
        {
            while (hand.Count < 13)
            {
                var card = deck.First(candidate => candidate.Card.Rank != 3 && !candidate.IsJoker && candidate.Card.Rank != 2);
                hand.Add(card);
                deck.Remove(card);
            }
        }

        deck.AddRange(drawn.AsEnumerable().Reverse());
        var dealOrder = Enumerable.Range(0, 13)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return new CanastaGame(4, Modern, cards => Array.Copy(arrangedDeck, cards, cards.Length));
    }

    private static List<CanastaCard> Parse(string[] cards)
    {
        var copies = new Dictionary<string, int>();
        return [.. cards.Select(card =>
        {
            copies[card] = copies.GetValueOrDefault(card) + 1;
            return CanastaCard.Parse($"{card}#{copies[card]}");
        })];
    }
}
