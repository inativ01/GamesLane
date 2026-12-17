using GamesLane.Server.Games.Canasta;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class CanastaSessionTests
{
    private const string Alice = "user:alice";
    private const string Bob = "user:bob";
    private const string Carol = "user:carol";
    private const string Dave = "user:dave";
    private const string Watcher = "user:watcher";
    private static readonly PlayerProfile AliceProfile = new("Alice", "🦊");
    private static readonly PlayerProfile BobProfile = new("Bob", "🐼");
    private static readonly PlayerProfile CarolProfile = new("Carol", "🐨");
    private static readonly PlayerProfile DaveProfile = new("Dave", "🐸");

    [Fact]
    public void Modern_American_Canasta_needs_four_players_and_survives_a_save()
    {
        var session = new CanastaSession("ABC123");
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        Assert.True(session.TrySetOptions(Alice, new Dictionary<string, string>
        {
            [CanastaOptions.Variant] = "ModernAmerican", [CanastaOptions.Players] = "2",
        }, out var error), error);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);
        session.TryTakeSeat(Carol, CarolProfile, "conn-c", 2, out _);
        session.TryTakeSeat(Dave, DaveProfile, "conn-d", 3, out _);
        Assert.True(session.TryNewGame(Alice, 0, out error), error);

        var state = Assert.IsType<CanastaState>(session.GetPublicState().Game);
        Assert.Equal((CanastaVariant.ModernAmerican, 4, 8500), (state.Variant, state.Players, state.Target));
        Assert.Equal(0, state.DiscardCount);
        var restored = new CanastaSession("ABC123");
        restored.Restore(session.Save(), DateTimeOffset.UtcNow);
        Assert.Equal(CanastaVariant.ModernAmerican, Assert.IsType<CanastaState>(restored.GetPublicState().Game).Variant);
    }

    [Fact]
    public void The_player_option_sets_the_seat_requirement_and_private_hands_are_saved()
    {
        var session = new CanastaSession("ABC123");
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);

        var lobby = session.GetPublicState();
        Assert.Equal((4, 4), (lobby.MinSeats, lobby.MaxSeats));
        Assert.False(session.TryNewGame(Alice, 0, out var error));
        Assert.Equal("At least 4 players must be seated", error);

        var options = new Dictionary<string, string>
        {
            [CanastaOptions.Players] = "2",
        };
        Assert.True(session.TrySetOptions(Alice, options, out error), error);
        Assert.True(session.TryNewGame(Alice, 0, out error), error);

        var state = session.GetPublicState();
        Assert.Equal((2, 2), (state.MinSeats, state.MaxSeats));
        var game = Assert.IsType<CanastaState>(state.Game);
        Assert.Equal((2, 5000), (game.Players, game.Target));
        Assert.Equal(15, game.PlayersState[0].CardCount);

        var aliceHand = Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single();
        Assert.Equal(15, aliceHand.Cards.Count);
        Assert.Null(session.GetPrivateState(Watcher));

        var restored = new CanastaSession("ABC123");
        restored.Restore(session.Save(), DateTimeOffset.UtcNow);
        restored.Enter(Alice, AliceProfile, "conn-a2");
        restored.Enter(Bob, BobProfile, "conn-b2");
        Assert.Equal(aliceHand.Cards, Assert.IsType<CanastaPrivateState>(restored.GetPrivateState(Alice)).Hands.Single().Cards);
    }

    [Fact]
    public void The_private_hand_requires_the_current_player_to_play_red_threes_before_other_actions()
    {
        var session = new CanastaSession("ABC123", PrepareRedThreeShuffle());
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);
        session.TryTakeSeat(Carol, CarolProfile, "conn-c", 2, out _);
        session.TryTakeSeat(Dave, DaveProfile, "conn-d", 3, out _);
        Assert.True(session.TryNewGame(Alice, 0, out var error), error);

        var hand = Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single();

        Assert.Contains(hand.Cards, card => CanastaCard.Parse(card).IsRedThree);
        Assert.True(hand.CanPlayRedThree);
        Assert.False(hand.CanDraw);
        Assert.False(hand.CanTakeDiscard);
        Assert.False(hand.CanMeld);
        Assert.False(hand.CanDiscard);
        Assert.False(session.TryPlayRedThrees(Bob, 0, out error));
        Assert.True(session.TryPlayRedThrees(Alice, 0, out error), error);
        hand = Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single();
        Assert.DoesNotContain(hand.Cards, card => CanastaCard.Parse(card).IsRedThree);
        Assert.True(hand.CanDraw);
        var team = Assert.IsType<CanastaState>(session.GetPublicState().Game).Teams[0];
        Assert.NotEmpty(team.RedThrees);
        Assert.All(team.RedThrees, card => Assert.True(CanastaCard.Parse(card).IsRedThree));
    }

    [Fact]
    public void A_partner_receives_the_go_out_request_and_can_answer_after_session_restore()
    {
        var session = new CanastaSession("ABC123", PrepareGoOutShuffle());
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);
        session.TryTakeSeat(Carol, CarolProfile, "conn-c", 2, out _);
        session.TryTakeSeat(Dave, DaveProfile, "conn-d", 3, out _);
        Assert.True(session.TryNewGame(Alice, 0, out var error), error);
        Assert.True(session.TryDraw(Alice, 0, out error), error);
        Assert.True(Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single().CanAskToGoOut);
        Assert.True(session.TryAskToGoOut(Alice, 0, out error), error);

        Assert.Equal(Carol, session.GetAwaitedPlayers().Single().UserKey);
        Assert.True(Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single().WaitingForPartner);
        Assert.True(Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Carol)).Hands.Single().CanAnswerGoOut);

        var restored = new CanastaSession("ABC123", PrepareGoOutShuffle());
        restored.Restore(session.Save(), DateTimeOffset.UtcNow);
        restored.Enter(Alice, AliceProfile, "conn-a2");
        restored.Enter(Bob, BobProfile, "conn-b2");
        restored.Enter(Carol, CarolProfile, "conn-c2");
        restored.Enter(Dave, DaveProfile, "conn-d2");

        Assert.Equal(Carol, restored.GetAwaitedPlayers().Single().UserKey);
        Assert.True(restored.TryAnswerGoOut(Carol, 2, approve: true, out error), error);
        Assert.True(restored.TryMeld(Alice, 0, Card.Ace,
            ["A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "A♦#2", "A♥#2"], out error), error);
        Assert.True(restored.TryMeld(Alice, 0, 13, ["K♣#1", "K♦#1", "K♥#1", "K♠#1"], out error), error);
        Assert.True(restored.TryDiscard(Alice, 0, "Q♣#1", out error), error);
        Assert.Equal(CanastaPhase.RoundOver, Assert.IsType<CanastaState>(restored.GetPublicState().Game).Phase);
    }

    [Fact]
    public void Multiple_melds_require_the_seat_holder_and_update_the_public_state()
    {
        var session = new CanastaSession("ABC123", PrepareGoOutShuffle());
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);
        session.TryTakeSeat(Carol, CarolProfile, "conn-c", 2, out _);
        session.TryTakeSeat(Dave, DaveProfile, "conn-d", 3, out _);
        Assert.True(session.TryNewGame(Alice, 0, out var error), error);
        Assert.True(session.TryDraw(Alice, 0, out error), error);
        string[] cards = ["A♣#1", "A♦#1", "A♥#1", "K♣#1", "K♦#1", "K♥#1"];

        Assert.False(session.TryMeldMultiple(Bob, 0, cards, null, out error));
        Assert.True(session.TryMeldMultiple(Alice, 0, cards, null, out error), error);
        var game = Assert.IsType<CanastaState>(session.GetPublicState().Game);
        Assert.Equal([13, Card.Ace], game.Teams[0].Melds.Select(meld => meld.Rank).Order());
        var hand = Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single();
        Assert.DoesNotContain(hand.Cards, cards.Contains);
    }

    [Fact]
    public void Taking_the_pile_shows_its_top_card_in_the_hand_is_saved_and_is_undone_when_the_player_leaves()
    {
        var session = new CanastaSession("ABC123", PreparePickupShuffle());
        session.TryTakeSeat(Alice, AliceProfile, "conn-a", 0, out _);
        session.TryTakeSeat(Bob, BobProfile, "conn-b", 1, out _);
        session.TryTakeSeat(Carol, CarolProfile, "conn-c", 2, out _);
        session.TryTakeSeat(Dave, DaveProfile, "conn-d", 3, out _);
        Assert.True(session.TryNewGame(Alice, 0, out var error), error);
        Assert.True(Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single().CanTakeDiscard);

        Assert.True(session.TryTakeDiscard(Alice, 0, out error), error);

        var hand = Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Alice)).Hands.Single();
        Assert.Equal("7♣#1", hand.TakingDiscardCard);
        Assert.Contains("7♣#1", hand.Cards);
        Assert.Equal(0, hand.FaceDownCards);
        Assert.True(hand.CanUndoTakingDiscard);
        Assert.True(hand.CanMeld);
        Assert.False(hand.CanDiscard);
        Assert.False(hand.CanDraw);
        var game = Assert.IsType<CanastaState>(session.GetPublicState().Game);
        Assert.Equal((0, null, 0), (game.TakingDiscardSeat, game.Discard, game.DiscardCount));
        Assert.Null(Assert.IsType<CanastaPrivateState>(session.GetPrivateState(Bob)).Hands.Single().TakingDiscardCard);

        var restored = new CanastaSession("ABC123");
        restored.Restore(session.Save(), DateTimeOffset.UtcNow);
        restored.Enter(Alice, AliceProfile, "conn-a2");
        Assert.Equal("7♣#1", Assert.IsType<CanastaPrivateState>(restored.GetPrivateState(Alice)).Hands.Single().TakingDiscardCard);

        Assert.True(session.TryLeaveSeat(Alice, 0, out error), error);
        game = Assert.IsType<CanastaState>(session.GetPublicState().Game);
        Assert.Null(game.TakingDiscardSeat);
        Assert.Equal(("7♣#1", 1), (game.Discard, game.DiscardCount));
        Assert.Equal(11, game.PlayersState[0].CardCount);
    }

    private static Action<CanastaCard[]> PreparePickupShuffle()
    {
        var deck = CanastaCard.Deck().ToList();
        var hands = Enumerable.Range(0, 4).Select(_ => new List<CanastaCard>()).ToArray();
        hands[0].AddRange(new[] { "7♠#1", "7♥#1", "K♣#1", "K♦#1", "K♥#1", "A♣#1", "A♦#1", "A♥#1", "Q♣#1", "J♣#1",
            "9♣#1" }.Select(CanastaCard.Parse));
        var openingDiscard = CanastaCard.Parse("7♣#1");
        foreach (var card in hands[0].Append(openingDiscard))
        {
            deck.Remove(card);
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

        deck.Add(openingDiscard);
        var dealOrder = Enumerable.Range(0, 11)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return cards => Array.Copy(arrangedDeck, cards, cards.Length);
    }

    private static Action<CanastaCard[]> PrepareGoOutShuffle()
    {
        var deck = CanastaCard.Deck().ToList();
        var hands = Enumerable.Range(0, 4).Select(_ => new List<CanastaCard>()).ToArray();
        hands[0].AddRange(new[] { "A♣#1", "A♦#1", "A♥#1", "A♠#1", "A♣#2", "A♦#2",
            "K♣#1", "K♦#1", "K♥#1", "K♠#1", "Q♣#1" }.Select(CanastaCard.Parse));
        foreach (var card in hands.SelectMany(hand => hand))
        {
            deck.Remove(card);
        }

        var draw = CanastaCard.Parse("A♥#2");
        deck.Remove(draw);
        foreach (var hand in hands)
        {
            while (hand.Count < 11)
            {
                var card = deck.First(candidate => !candidate.IsRedThree);
                hand.Add(card);
                deck.Remove(card);
            }
        }

        var openingDiscard = deck.First(card => !card.IsRedThree && !card.IsJoker
            && card.Card.Rank is not (Card.Two or Card.Ace or 13 or 12 or 11 or 10));
        deck.Remove(openingDiscard);
        deck.Add(draw);
        deck.Add(openingDiscard);
        var dealOrder = Enumerable.Range(0, 11)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return cards => Array.Copy(arrangedDeck, cards, cards.Length);
    }

    private static Action<CanastaCard[]> PrepareRedThreeShuffle()
    {
        var deck = CanastaCard.Deck().ToList();
        var hands = Enumerable.Range(0, 4).Select(_ => new List<CanastaCard>()).ToArray();
        hands[0].Add(CanastaCard.Parse("3♦#1"));
        deck.Remove(hands[0][0]);

        foreach (var hand in hands)
        {
            while (hand.Count < 11)
            {
                var card = deck.First(candidate => !candidate.IsRedThree);
                hand.Add(card);
                deck.Remove(card);
            }
        }

        var draw = deck.First(candidate => !candidate.IsRedThree && !candidate.IsJoker
            && candidate.Card.Rank is not (Card.Two or Card.Ace or 13 or 12 or 11 or 10));
        deck.Remove(draw);
        var openingDiscard = deck.First(candidate => !candidate.IsRedThree && !candidate.IsJoker
            && candidate.Card.Rank is not (Card.Two or Card.Ace or 13 or 12 or 11 or 10));
        deck.Remove(openingDiscard);
        deck.Add(draw);
        deck.Add(openingDiscard);

        var dealOrder = Enumerable.Range(0, 11)
            .SelectMany(index => Enumerable.Range(0, 4).Select(player => hands[player][index]))
            .ToArray();
        var arrangedDeck = deck.Concat(dealOrder.Reverse()).ToArray();
        return cards => Array.Copy(arrangedDeck, cards, cards.Length);
    }
}
