using GamesLane.Server.Games.Spades;
using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Tests;

public class SpadesGameTests
{
    // Unshuffled, player 0 holds the clubs, 1 the diamonds, 2 the spades and 3 the hearts.
    private static SpadesGame Unshuffled(SpadesRules? rules = null) => new(rules, _ => { });

    [Fact]
    public void Players_bid_in_turn_from_the_dealers_left_who_then_leads()
    {
        var game = Unshuffled();
        Assert.Equal((SpadesPhase.Bidding, 3, 0), (game.Phase, game.Dealer, game.Bidder));
        Assert.Equal([0], game.AwaitedPlayers);
        AssertRefused(game.TryBid(1, 3, false, out var error), error, "It is not your turn to bid");
        AssertRefused(game.TryBid(0, 14, false, out error), error, "Bid 1 to 13 tricks");
        AssertRefused(game.TryPlay(0, Card("2♣"), out error), error, "Wait until it is time to play a card");

        Bid(game, 1, 1, 13, 0);
        Assert.Equal((SpadesPhase.Playing, 0), (game.Phase, game.Turn));
        Assert.Equal(new SpadesBid(0), game.BidOf(3));
        AssertRefused(game.TryBid(0, 3, false, out error), error, "The bidding is over");
    }

    [Fact]
    public void Without_the_nil_option_every_player_bids_at_least_one_and_blind_nil_needs_its_option()
    {
        var game = Unshuffled(new SpadesRules(Nil: false));
        AssertRefused(game.TryBid(0, 0, false, out var error), error, "Bid 1 to 13 tricks");
        AssertRefused(game.TryBid(0, 0, true, out error), error, "Bid 1 to 13 tricks");

        game = Unshuffled();
        Assert.All(Enumerable.Range(0, 4), p => Assert.True(game.HasLooked(p)));
        AssertRefused(game.TryBid(0, 0, true, out error), error, "Only Nil can be bid blind");
    }

    [Fact]
    public void Blind_nil_is_bid_before_looking_at_the_cards()
    {
        var game = Unshuffled(new SpadesRules(BlindNil: true));
        Assert.All(Enumerable.Range(0, 4), p => Assert.False(game.HasLooked(p)));
        AssertRefused(game.TryBid(0, 3, true, out var error), error, "Only Nil can be bid blind");
        Assert.True(game.TryBid(0, 0, true, out error), error);
        Assert.True(game.HasLooked(0));

        Assert.True(game.TryLook(1, out error), error);
        Assert.True(game.TryLook(1, out error), error);
        AssertRefused(game.TryBid(1, 0, true, out error), error, "You have looked at your cards: Blind Nil is no longer possible");
    }

    [Fact]
    public void Spades_are_trumps_and_cannot_be_led_before_they_are_broken()
    {
        var game = Unshuffled();
        Bid(game, 4, 4, 4, 1);
        // Player 0 (all clubs) leads; player 2 (all spades) trumps; player 2 may then lead spades.
        Assert.True(game.TryPlay(0, Card("A♣"), out var error), error);
        Assert.True(game.TryPlay(1, Card("A♦"), out error), error);
        Assert.True(game.TryPlay(2, Card("2♠"), out error), error);
        Assert.True(game.SpadesBroken);
        Assert.True(game.TryPlay(3, Card("A♥"), out error), error);
        Assert.Equal((2, 1), (game.Turn, game.TricksWon[2]));
        Assert.True(game.TryPlay(2, Card("3♠"), out error), error);
    }

    [Fact]
    public void A_team_that_makes_its_bid_scores_10_a_trick_and_a_bag_for_each_trick_over()
    {
        var game = Unshuffled();
        // Team 0 (0 and 2) bids 5 and takes 13; team 1 bids 2 and takes 0. Each player plays their lowest card: player 2
        // trumps every trick.
        Bid(game, 4, 1, 1, 1);
        PlayOut(game);

        var result = game.LastResult!;
        Assert.Equal(new SpadesTeamResult(0, 5, 13, true, 58, 8, false, 58, 8), result.Teams[0]);
        Assert.Equal(new SpadesTeamResult(1, 2, 0, false, -20, 0, false, -20, 0), result.Teams[1]);
        Assert.Equal([58, -20], game.Scores);
        Assert.Equal((SpadesPhase.HandOver, null), (game.Phase, game.Winner));

        Assert.True(game.TryNextHand(1, out var error), error);
        Assert.Equal((0, 1, SpadesPhase.Bidding, 2), (game.Dealer, game.Bidder, game.Phase, game.Shuffles));
    }

    [Fact]
    public void A_nil_bid_scores_100_if_it_takes_no_trick_and_10_bags_cost_100()
    {
        var game = Unshuffled();
        // Player 3 bids Nil and takes no trick; player 0 (Nil) takes none either; player 2 takes all 13.
        Bid(game, 0, 1, 3, 0);
        PlayOut(game);

        var teams = game.LastResult!.Teams;
        Assert.Equal([new SpadesNilResult(0, false, true), new SpadesNilResult(3, false, true)], game.LastResult.Nils);
        Assert.Equal(new SpadesTeamResult(0, 3, 13, true, 30 + 10 + 100 - 100, 10, true, 40, 0), teams[0]);
        Assert.Equal(new SpadesTeamResult(1, 1, 0, false, -10 + 100, 0, false, 90, 0), teams[1]);
    }

    [Fact]
    public void A_blind_nil_bidder_may_give_their_partner_2_cards_and_gets_2_back()
    {
        var game = Unshuffled(new SpadesRules(BlindNil: true));
        Assert.True(game.TryBid(0, 0, true, out var error), error);
        Bid(game, 3, 4, 3);
        Assert.Equal((SpadesPhase.Exchanging, false), (game.Phase, game.IsPlaying));
        Assert.Equal([0], game.AwaitedPlayers);
        Assert.Equal([2, 0, 0, 0], Enumerable.Range(0, 4).Select(game.ToGive));
        AssertRefused(game.TryExchange(2, [Card("2♠"), Card("3♠")], out error), error, "You have no cards to give now");
        AssertRefused(game.TryExchange(0, [Card("2♣")], out error), error, "Choose 2 cards to give");
        AssertRefused(game.TryExchange(0, [Card("2♣"), Card("2♦")], out error), error, "You do not have those cards");
        AssertRefused(game.TryPlay(0, Card("2♣"), out error), error, "Wait until it is time to play a card");

        Assert.True(game.TryExchange(0, [Card("2♣"), Card("3♣")], out error), error);
        Assert.Equal([2], game.AwaitedPlayers);
        Assert.Equal((11, 15), (game.Hand(0).Count, game.Hand(2).Count));
        Assert.Equal([Card("2♣"), Card("3♣")], game.DrawnCards(2));
        AssertRefused(game.TryExchange(2, [], out error), error, "Choose 2 cards to give");

        Assert.True(game.TryExchange(2, [Card("2♣"), Card("A♠")], out error), error);
        Assert.Equal((SpadesPhase.Playing, 0), (game.Phase, game.Turn));
        Assert.Equal((13, 13), (game.Hand(0).Count, game.Hand(2).Count));
        Assert.Contains(Card("A♠"), game.Hand(0));
        Assert.Equal([Card("2♣"), Card("A♠")], game.DrawnCards(0));
        Assert.Equal([Card("3♣")], game.DrawnCards(2));
    }

    [Fact]
    public void A_blind_nil_bidder_may_keep_their_cards_and_there_is_no_exchange_without_its_option_or_between_two_blind_nils()
    {
        var game = Unshuffled(new SpadesRules(BlindNil: true));
        Assert.True(game.TryBid(0, 0, true, out var error), error);
        Bid(game, 3, 4, 3);
        Assert.True(game.TryExchange(0, [], out error), error);
        Assert.Equal((SpadesPhase.Playing, 13, 13), (game.Phase, game.Hand(0).Count, game.Hand(2).Count));

        game = Unshuffled(new SpadesRules(BlindNil: true, BlindNilExchange: false));
        Assert.True(game.TryBid(0, 0, true, out error), error);
        Bid(game, 3, 4, 3);
        Assert.Equal(SpadesPhase.Playing, game.Phase);

        game = Unshuffled(new SpadesRules(BlindNil: true));
        Assert.True(game.TryBid(0, 0, true, out error), error);
        Bid(game, 3);
        Assert.True(game.TryBid(2, 0, true, out error), error);
        Bid(game, 3);
        Assert.Equal(SpadesPhase.Playing, game.Phase);
    }

    [Fact]
    public void With_the_option_blind_nil_is_only_for_a_team_100_or_more_points_behind()
    {
        var game = Unshuffled(new SpadesRules(BlindNil: true, BlindNilOnlyBehind: true));
        Assert.All(Enumerable.Range(0, 4), p => Assert.True(game.HasLooked(p)));
        Assert.All(Enumerable.Range(0, 4), p => Assert.False(game.CanBidBlind(p)));
        AssertRefused(game.TryBid(0, 0, true, out var error), error, "Blind Nil only when your team is 100 or more points behind");

        // Team 0 bids 5 and takes 13 (58); team 1 bids 8 and takes none (-80).
        Bid(game, 4, 4, 1, 4);
        PlayOut(game);
        Assert.Equal([58, -80], game.Scores);
        Assert.True(game.TryNextHand(1, out error), error);
        Assert.Equal([false, true, false, true], Enumerable.Range(0, 4).Select(game.CanBidBlind));
        Assert.Equal([true, false, true, false], Enumerable.Range(0, 4).Select(game.HasLooked));
        Assert.True(game.TryBid(1, 0, true, out error), error);
    }

    [Fact]
    public void Without_a_losing_score_a_team_below_minus_200_plays_on_and_with_one_the_higher_score_wins()
    {
        // Team 1 bids 26 and takes no trick (-260); team 0 bids 2 and takes 13 (31, less 100 for 10 bags).
        var game = Unshuffled();
        Bid(game, 1, 13, 1, 13);
        PlayOut(game);
        Assert.Equal([-69, -260], game.Scores);
        Assert.Equal((SpadesPhase.HandOver, null), (game.Phase, game.Winner));

        game = Unshuffled(new SpadesRules(LosingScore: -200));
        Bid(game, 1, 13, 1, 13);
        PlayOut(game);
        Assert.Equal((SpadesPhase.GameOver, 0), (game.Phase, game.Winner));
    }

    [Fact]
    public void The_first_team_to_500_wins_and_with_the_option_a_team_at_minus_200_loses()
    {
        var game = new SpadesGame(new SpadesRules(LosingScore: -200), new Random(4).Shuffle);
        while (!game.IsOver)
        {
            for (var i = 0; i < 4; i++)
            {
                Assert.True(game.TryBid(game.Bidder, 3, false, out var error), error);
            }

            PlayOut(game);
            game.TryNextHand(game.HandNumber, out _);
        }

        Assert.True(game.Scores.Max() >= SpadesRules.Target || game.Scores.Min() <= -200);
        Assert.Equal(game.Scores[0] > game.Scores[1] ? 0 : 1, game.Winner);
    }

    // The players bid in turn from the bidder.
    private static void Bid(SpadesGame game, params int[] bids)
    {
        foreach (var bid in bids)
        {
            Assert.True(game.TryBid(game.Bidder, bid, false, out var error), error);
        }
    }

    // Plays the first card each player may play until the hand is over.
    private static void PlayOut(SpadesGame game)
    {
        while (game.IsPlaying)
        {
            Assert.True(game.TryPlay(game.Turn, game.Playable(game.Turn)[0], out var error), error);
        }
    }

    private static Card Card(string text) => GamesLane.Server.Games.PlayingCards.Card.Parse(text);

    private static void AssertRefused(bool done, string? error, string expected)
    {
        Assert.False(done);
        Assert.Equal(expected, error);
    }
}
