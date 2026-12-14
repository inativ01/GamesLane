using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Canasta;

/// <summary>
/// The hands that let a Modern American team go out at once, when it has not melded.
/// </summary>
public enum CanastaSpecialHand
{
    Straight,
    Pairs,
    PairsWithWilds,
    Garbage,
}

public partial class CanastaGame
{
    /// <summary>The rank of a meld made only of wild cards (twos and jokers) in Modern American Canasta.</summary>
    public const int WildRank = 2;

    private const int MeldLimit = 7;
    private const string MeldShapeError =
        "A meld needs at least three cards, with at least two natural cards, and no more than two wild cards.";

    private bool _goOutAskedThisHand;
    private CanastaSpecialHand? _special;
    private int _specialTeam;

    public bool IsModern => Rules.Variant == CanastaVariant.ModernAmerican;
    public bool TurnCardDrawn { get; private set; }
    public CanastaSpecialHand? SpecialHand => _special;

    public static int ModernMinimum(int score) => score < 3000 ? 125 : score < 5000 ? 155 : 180;

    public bool CanMeldNow(int player) =>
        Phase == CanastaPhase.Playing && player == Turn && (_hasDrawn || CanMeldBeforePickup(player));

    public bool MustTakePile(int player) => IsModern && !_hasDrawn && _meldedThisTurn[player];

    public bool CanDeclareSpecialHand(int player) =>
        IsModern && Phase == CanastaPhase.Playing && player == Turn && _hasDrawn && GoOutRequest is null
        && !HasRedThree(player) && _melds[TeamOf(player)].Count == 0 && AnalyzeSpecialHand(_hands[player]) is not null;

    public bool CanLayThree(int player) =>
        Phase == CanastaPhase.Playing && player == Turn && GoOutRequest?.Player != player
        && !HasRedThree(player) && _hands[player].Any(IsThree);

    private bool IsThree(CanastaCard card) => IsModern ? card.Card.Rank == 3 : card.IsRedThree;

    private int KeepableThrees(int player) => IsModern && !_opened[TeamOf(player)] ? 1 : 0;

    private CanastaCard DrawFromStock(int player)
    {
        var card = _stock[^1];
        _stock.RemoveAt(_stock.Count - 1);
        _hands[player].Add(card);
        if (IsModern && _stock.Count <= 8)
        {
            TurnCardDrawn = true;
        }

        return card;
    }

    private bool IsDeadRank(int rank) =>
        _melds.Any(melds => melds.Any(m => m.Rank == rank && m.Cards.Count >= MeldLimit && m.Cards.All(c => !IsWild(c))));

    private bool CanMeldBeforePickup(int player)
    {
        var team = TeamOf(player);
        return IsModern && !_opened[team] && !_hasDrawn && Discard is { } top && !IsWild(top)
            && _hands[player].Count(c => !IsWild(c) && c.Card.Rank == top.Card.Rank) >= 2;
    }

    private bool PickupPossible(IReadOnlyList<CanastaCard> hand, IReadOnlyList<CanastaMeld> melds, bool opened, CanastaCard top)
    {
        if (!opened || IsWild(top) || top.Card.Rank is < 4 or > Card.Ace || IsDeadRank(top.Card.Rank)
            || hand.Count(c => !IsWild(c) && c.Card.Rank == top.Card.Rank) < 2)
        {
            return false;
        }

        var meld = melds.FirstOrDefault(m => m.Rank == top.Card.Rank);
        if (meld is not null && meld.Cards.Count > 4)
        {
            return false;
        }

        var remaining = hand.Count - 2 + _discardPile.Count - 1;
        return remaining >= 2 || remaining == 1 && CanDiscardLast(Turn, CanastaCount(melds));
    }

    private static int CanastaCount(IEnumerable<CanastaMeld> melds) => melds.Count(m => m.Cards.Count >= MeldLimit);

    private bool CanTakeDiscardModern(int player)
    {
        if (Phase != CanastaPhase.Playing || player != Turn || _hasDrawn || Discard is not { } top || HasRedThree(player))
        {
            return false;
        }

        var team = TeamOf(player);
        return PickupPossible(_hands[player], _melds[team], _opened[team], top);
    }

    private bool TakeDiscardModern(int player)
    {
        var team = TeamOf(player);
        var top = _discardPile[^1];
        var pair = _hands[player].Where(c => !IsWild(c) && c.Card.Rank == top.Card.Rank).Take(2).ToList();
        _discardPile.RemoveAt(_discardPile.Count - 1);
        foreach (var card in pair)
        {
            _hands[player].Remove(card);
        }

        var meld = _melds[team].FirstOrDefault(m => m.Rank == top.Card.Rank);
        if (meld is null)
        {
            _melds[team].Add(new CanastaMeld(top.Card.Rank, [top, .. pair]));
        }
        else
        {
            meld.Cards.AddRange([top, .. pair]);
        }

        _meldedThisTurn[player] = true;
        _tookDiscardThisTurn = true;
        var taken = _discardPile.ToArray();
        _discardPile.Clear();
        _hands[player].AddRange(taken);
        _hasDrawn = true;
        LastAction = new CanastaAction(player, CanastaActionKind.TookDiscard, taken.Length + 1);
        Actions++;
        return true;
    }

    private bool TryMeldModern(int player, IReadOnlyList<CanastaCard> cards, int? wildRank, int? singleRank, out string? error)
    {
        var team = TeamOf(player);
        var hand = _hands[player];
        if (cards.Count == 0 || cards.Distinct().Count() != cards.Count || !cards.All(hand.Contains)
            || cards.Any(c => c.Card.Rank == 3))
        {
            error = "Choose cards from your hand for a valid meld.";
            return false;
        }

        var preDraw = !_hasDrawn;
        if (preDraw && _opened[team])
        {
            error = "Draw a card before melding.";
            return false;
        }

        var groups = cards.Where(c => !IsWild(c)).GroupBy(c => c.Card.Rank).ToDictionary(g => g.Key, g => g.ToList());
        var wilds = cards.Where(IsWild).ToList();
        if (singleRank is { } single && groups.Keys.Any(rank => rank != single))
        {
            error = "Choose cards from your hand for a valid meld.";
            return false;
        }

        if (wilds.Count > 0)
        {
            var target = singleRank ?? wildRank ?? (groups.Count == 0 ? WildRank : null);
            if (target is not { } rank || rank == WildRank && groups.Count > 0 || rank != WildRank && rank is < 4 or > Card.Ace)
            {
                error = "Choose cards from your hand for a valid meld.";
                return false;
            }

            if (!groups.TryAdd(rank, [.. wilds]))
            {
                groups[rank].AddRange(wilds);
            }
        }

        var initial = !_opened[team];
        foreach (var (rank, group) in groups)
        {
            error = ModernGroupError(team, rank, group, _melds[team].FirstOrDefault(m => m.Rank == rank), initial);
            if (error is not null)
            {
                return false;
            }
        }

        if (initial)
        {
            var splash = groups.Any(kv => kv.Value.Count == MeldLimit && kv.Value.All(c => IsWild(c) == (kv.Key == WildRank)));
            var pure = groups.Any(kv => kv.Value.Count >= 3 && kv.Value.All(c => IsWild(c) == (kv.Key == WildRank)));
            if (!splash && !pure)
            {
                error = "Your first meld needs three natural cards of one rank, or three wild cards.";
                return false;
            }

            if (!splash && cards.Sum(CardValue) < ModernMinimum(_scores[team]))
            {
                error = "Your first meld does not meet the minimum points.";
                return false;
            }
        }

        var canastas = CanastaCount(_melds[team]) + groups.Count(kv =>
            (_melds[team].FirstOrDefault(m => m.Rank == kv.Key)?.Cards.Count ?? 0) + kv.Value.Count == MeldLimit);
        var remaining = hand.Count - cards.Count;
        if (remaining == 0)
        {
            error = "Keep a card to discard when you go out.";
            return false;
        }

        if (remaining == 1 && !CanDiscardLast(player, canastas))
        {
            error = "You cannot meld down to one card unless you can go out.";
            return false;
        }

        if (preDraw)
        {
            var melds = _melds[team].Select(m => new CanastaMeld(m.Rank, [.. m.Cards])).ToList();
            foreach (var (rank, group) in groups)
            {
                if (melds.FirstOrDefault(m => m.Rank == rank) is { } meld)
                {
                    meld.Cards.AddRange(group);
                }
                else
                {
                    melds.Add(new CanastaMeld(rank, [.. group]));
                }
            }

            if (Discard is not { } top || !PickupPossible([.. hand.Except(cards)], melds, true, top))
            {
                error = "Before drawing, you can only meld to take the discard pile.";
                return false;
            }
        }

        foreach (var (rank, group) in groups)
        {
            if (_melds[team].FirstOrDefault(m => m.Rank == rank) is { } meld)
            {
                meld.Cards.AddRange(group);
            }
            else
            {
                _melds[team].Add(new CanastaMeld(rank, [.. group]));
            }
        }

        CompleteMeld(player, team, cards);
        error = null;
        return true;
    }

    private string? ModernGroupError(int team, int rank, List<CanastaCard> group, CanastaMeld? existing, bool initial)
    {
        if ((existing?.Cards.Count ?? 0) + group.Count > MeldLimit)
        {
            return "A meld can never contain more than seven cards.";
        }

        if (rank == WildRank)
        {
            return (existing?.Cards.Count ?? 0) + group.Count < 3 ? "A wild-card meld needs at least three wild cards." : null;
        }

        if (IsDeadRank(rank))
        {
            return "That rank is closed: a natural canasta of it is complete.";
        }

        var wilds = group.Count(IsWild);
        var naturals = group.Count - wilds;
        if (wilds > 0)
        {
            if (rank == 7 || rank == Card.Ace && existing is not null && !existing.Cards.Any(IsWild))
            {
                return "Sevens never take wild cards, and a pure ace meld stays pure.";
            }

            if (_melds[team].Any(m => m.Rank == WildRank && m.Cards.Count < MeldLimit))
            {
                return "Finish your wild-card meld before adding wild cards to other melds.";
            }

            if (existing is null)
            {
                if (!initial)
                {
                    return "Wild cards can only join a meld that already has five natural cards.";
                }

                if (naturals < 2 || wilds > 2)
                {
                    return MeldShapeError;
                }
            }
            else if (existing.Cards.Count(c => !IsWild(c)) < 5 || existing.Cards.Count(IsWild) + wilds > 2)
            {
                return "Wild cards can only join a meld that already has five natural cards.";
            }
        }

        return existing is null && (group.Count < 3 || naturals < 2) ? MeldShapeError : null;
    }

    private string? ModernDiscardError(int player, CanastaCard card)
    {
        var hand = _hands[player];
        if (card.Card.Rank == 3)
        {
            return "Threes can never be discarded.";
        }

        if (IsWild(card))
        {
            return hand.Count == 1 || hand.All(IsWild) ? null : "A wild card can only be the last card you discard when going out.";
        }

        if (_discardPile.Count == 0)
        {
            var others = hand.Where(c => c != card && !IsWild(c) && c.Card.Rank != 3).ToList();
            if ((card.Card.Rank is 7 or Card.Ace) && others.Any(c => c.Card.Rank is not (7 or Card.Ace))
                || IsDeadRank(card.Card.Rank) && others.Any(c => !IsDeadRank(c.Card.Rank)))
            {
                return "You cannot discard that card on an empty discard pile.";
            }
        }

        return null;
    }

    public bool TryDeclareSpecialHand(int player, out string? error)
    {
        error = TurnError(player) ?? RedThreeError(player);
        if (error is null && !IsModern)
        {
            error = "Special hands are only played in Modern American Canasta.";
        }
        else if (error is null && !_hasDrawn)
        {
            error = "Draw a card first.";
        }
        else if (error is null && _melds[TeamOf(player)].Count > 0)
        {
            error = "A special hand is only allowed before your team has melded.";
        }
        else if (error is null && AnalyzeSpecialHand(_hands[player]) is not { } kind)
        {
            error = "Your hand is not a special hand.";
        }
        else if (error is null)
        {
            _special = AnalyzeSpecialHand(_hands[player]);
            _specialTeam = TeamOf(player);
            LastAction = new CanastaAction(player, CanastaActionKind.DeclaredSpecialHand, _hands[player].Count);
            Actions++;
            EndRound(player, concealed: false);
        }

        return error is null;
    }

    public static CanastaSpecialHand? AnalyzeSpecialHand(IReadOnlyList<CanastaCard> hand)
    {
        if (hand.Count != 14)
        {
            return null;
        }

        var jokers = hand.Count(c => c.IsJoker);
        var counts = hand.Where(c => !c.IsJoker).GroupBy(c => c.Card.Rank).ToDictionary(g => g.Key, g => g.Count());
        if (jokers == 1 && counts.Count == 13 && counts.Values.All(n => n == 1))
        {
            return CanastaSpecialHand.Straight;
        }

        if (jokers > 0 || counts.ContainsKey(3))
        {
            return null;
        }

        if (counts.Count == 7 && counts.Values.All(n => n == 2))
        {
            return !counts.ContainsKey(2) ? CanastaSpecialHand.Pairs
                : counts.ContainsKey(7) && counts.ContainsKey(Card.Ace) ? CanastaSpecialHand.PairsWithWilds : null;
        }

        return !counts.ContainsKey(2) && counts.Values.OrderBy(n => n).SequenceEqual([3, 3, 4, 4])
            ? CanastaSpecialHand.Garbage
            : null;
    }

    private static int SpecialPoints(CanastaSpecialHand kind) => kind switch
    {
        CanastaSpecialHand.Straight => 3000,
        CanastaSpecialHand.Pairs => 2500,
        _ => 2000,
    };

    private static int ThreesPoints(int count) => count switch { 0 => 0, 1 => 100, 2 => 300, 3 => 500, _ => 1000 };

    private static int ModernCanastaBonus(CanastaMeld meld)
    {
        if (meld.Rank == WildRank)
        {
            var jokers = meld.Cards.Count(c => c.IsJoker);
            return jokers == 4 ? 2500 : jokers == 0 ? 3000 : 2000;
        }

        return meld.Cards.Any(IsWild) ? 300 : meld.Rank is 7 or Card.Ace ? 2500 : 500;
    }

    private int[] ModernPoints(int? outPlayer)
    {
        var points = new int[2];
        for (var team = 0; team < 2; team++)
        {
            var melds = _melds[team];
            var canastas = melds.Where(m => m.Cards.Count >= MeldLimit).ToList();
            var total = canastas.Sum(ModernCanastaBonus);
            if (outPlayer is { } winner && TeamOf(winner) == team)
            {
                total += 100;
            }

            foreach (var meld in melds.Where(m => m.Cards.Count < MeldLimit))
            {
                if (meld.Rank == 7 || meld.Rank == Card.Ace && !meld.Cards.Any(IsWild))
                {
                    total -= 2500;
                }
                else if (meld.Rank == WildRank)
                {
                    total -= meld.Cards.Count(c => c.IsJoker) == 4 ? 2500 : 2000;
                }
            }

            foreach (var player in Enumerable.Range(0, Players).Where(p => TeamOf(p) == team))
            {
                foreach (var rank in new[] { 7, Card.Ace })
                {
                    if (_hands[player].Count(c => !IsWild(c) && c.Card.Rank == rank) >= 3)
                    {
                        total -= 1500;
                    }
                }

                total -= _hands[player].Sum(CardValue);
            }

            var threes = ThreesPoints(_redThrees[team]);
            total += canastas.Count == 0 ? -threes : canastas.Count == 1 ? 0 : threes;
            var melded = melds.SelectMany(m => m.Cards).Sum(CardValue);
            total += canastas.Count > 0 ? melded : -melded;
            points[team] = total;
        }

        if (_special is { } kind)
        {
            points[_specialTeam] = SpecialPoints(kind);
        }

        return points;
    }
}
