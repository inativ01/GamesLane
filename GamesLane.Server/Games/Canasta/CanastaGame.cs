using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Canasta;

public enum CanastaPhase
{
    Playing,
    RoundOver,
    GameOver,
}

public enum CanastaActionKind
{
    Drew,
    TookDiscard,
    Melded,
    Discarded,
    AskedToGoOut,
    ApprovedGoOut,
    DeclinedGoOut,
    PlayedRedThree,
    DrewTurnCard,
    DeclaredSpecialHand,
    TakingDiscard,
    UndidTakingDiscard,
}

public record CanastaMeld(int Rank, List<CanastaCard> Cards);

public record CanastaAction(int Player, CanastaActionKind Kind, int Cards = 0, CanastaCard? Card = null);

public record CanastaGoOutRequest(int Player, int Partner);

public record CanastaRoundResult(
    int Round,
    int? OutPlayer,
    bool Concealed,
    int[] Points,
    int[] Scores,
    int[] CardsLeft,
    string? SpecialHand = null);

/// <summary>
/// Classic Canasta for two players or four players in partnerships. The four-player teams are seats 0 and 2, and seats
/// 1 and 3. Every round uses two decks and four jokers.
/// <para>
/// Taking the discard pile is done in two steps, as at the table: the top card goes into the player's hand and the rest
/// of the pile waits face down, while the player melds the top card with cards from their own hand. Every meld must be
/// legal on its own: a team that has not opened meets the minimum in one meld action (in Modern American, from its hand
/// before the top card is melded). Once the top card is melded, the rest of the pile joins the hand. Until then the
/// player can undo, which puts back the hand, the team's melds and the pile as they were.
/// </para>
/// </summary>
public partial class CanastaGame
{
    private readonly List<CanastaCard>[] _hands;
    private readonly List<CanastaCard> _stock = [];
    private readonly List<CanastaCard> _discardPile = [];
    private readonly List<CanastaMeld>[] _melds = [[], []];
    private readonly int[] _scores = new int[2];
    private readonly List<CanastaCard>[] _redThrees = [[], []];
    private readonly bool[] _opened;
    private readonly bool[] _meldedThisTurn;
    private readonly bool[] _hadMeldedAtTurnStart;
    private readonly List<int> _winners = [];
    private readonly DrawnCards<CanastaCard> _drawnCards = new();
    private Action<CanastaCard[]> _shuffle;
    private bool _hasDrawn;
    private bool _discardFrozen;
    private bool _goOutAskedThisTurn;
    private bool _goOutApprovedThisTurn;
    private bool _meldedSinceDrawing;
    private bool _tookDiscardThisTurn;
    private readonly List<CanastaCard> _pickupCards = [];
    private readonly List<CanastaCard> _pickupUndoHand = [];
    private readonly List<CanastaMeld> _pickupUndoMelds = [];
    private CanastaCard? _pickupTop;
    private bool _pickupNeedsPair;
    private bool _pickupUndoOpened;
    private bool _pickupUndoFrozen;

    private const string TakingDiscardError = "Meld the top card of the discard pile, or undo";

    public CanastaGame(int players, CanastaRules? rules = null, Action<CanastaCard[]>? shuffle = null)
    {
        if (players is not (2 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(players), "Canasta needs 2 or 4 players.");
        }

        Rules = rules ?? new CanastaRules();
        if (Rules.Variant == CanastaVariant.ModernAmerican)
        {
            if (players != 4 || Rules.Target != CanastaRules.ModernTarget)
            {
                throw new ArgumentOutOfRangeException(nameof(rules), "Modern American Canasta needs 4 players and 8,500 points.");
            }
        }
        else if (Rules.Target is not (3000 or 5000 or 7000))
        {
            throw new ArgumentOutOfRangeException(nameof(rules), "The game target must be 3,000, 5,000 or 7,000.");
        }

        Players = players;
        _hands = [.. Enumerable.Range(0, players).Select(_ => new List<CanastaCard>())];
        _opened = new bool[2];
        _meldedThisTurn = new bool[players];
        _hadMeldedAtTurnStart = new bool[players];
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        Dealer = players - 1;
        StartRound();
    }

    public CanastaRules Rules { get; }
    public int Players { get; }
    public int RoundNumber { get; private set; }
    public CanastaPhase Phase { get; private set; }
    public int Dealer { get; private set; }
    public int Turn { get; private set; }
    public int DeckCount => _stock.Count;
    public int DiscardCount => _discardPile.Count;
    public CanastaCard? Discard => _discardPile.Count == 0 ? null : _discardPile[^1];
    public bool DiscardFrozen => _discardFrozen;
    public bool HasDrawn => _hasDrawn;

    /// <summary>The top card of the discard pile while the player to play is taking it, until the pile joins their hand
    /// or they undo.</summary>
    public CanastaCard? TakingDiscardCard => _pickupTop;

    /// <summary>The cards of the discard pile under its top card, face down while the player is taking it.</summary>
    public int FaceDownCount => _pickupCards.Count;

    public bool IsTakingDiscard => _pickupTop is not null;
    public CanastaAction? LastAction { get; private set; }
    public CanastaRoundResult? LastResult { get; private set; }
    public CanastaGoOutRequest? GoOutRequest { get; private set; }
    public int Actions { get; private set; }
    public IReadOnlyList<int> Winners => _winners;
    public IReadOnlyList<int> Scores => _scores;
    public IReadOnlyList<CanastaMeld> TeamMelds(int team) => _melds[team];
    public IReadOnlyList<CanastaCard> RedThrees(int team) => _redThrees[team];
    public bool HasMelded(int team) => _opened[team];
    public IReadOnlyList<CanastaCard> Hand(int player) => _hands[player];

    /// <summary>
    /// The cards in <paramref name="player"/>'s hand that they drew or took (see <see cref="DrawnCards{T}"/>).
    /// </summary>
    public IReadOnlyList<CanastaCard> DrawnCards(int player) => _drawnCards.In(player, _hands[player]);
    public bool IsOver => Phase == CanastaPhase.GameOver;
    public int TeamOf(int player) => Players == 2 ? player : player % 2;

    public bool CanAskToGoOut(int player) =>
        Players == 4 && Phase == CanastaPhase.Playing && player == Turn && _hasDrawn && !IsTakingDiscard
        && !(IsModern ? _goOutAskedThisHand : _goOutAskedThisTurn) && GoOutRequest is null && !HasRedThree(player)
        && !_meldedSinceDrawing && CanGoOutThisTurn(player);

    public bool CanPlayRedThree(int player) =>
        Phase == CanastaPhase.Playing && player == Turn && GoOutRequest?.Player != player && HasRedThree(player);

    public bool CanAnswerGoOut(int player) => GoOutRequest?.Partner == player;

    public bool IsWaitingForGoOutAnswer(int player) => GoOutRequest?.Player == player;

    public void Reattach(Action<CanastaCard[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <summary>
    /// Whether the player may start taking the discard pile: at the start of their turn, when its top card can be melded.
    /// Whether they get the pile depends on the melds they then make with it.
    /// </summary>
    public bool CanTakeDiscard(int player) =>
        Phase == CanastaPhase.Playing && player == Turn && !_hasDrawn && GoOutRequest is null && !HasRedThree(player)
        && Discard is { } top && CanMeldTop(top);

    private bool CanMeldTop(CanastaCard top) =>
        !IsWild(top) && top.Card.Rank is >= 4 and <= Card.Ace && !(IsModern && IsDeadRank(top.Card.Rank));

    // When the stock is empty, the player must take the discard pile if they can: in Classic, when its top card fits one
    // of the team's melds and the pile is not frozen; in Modern American, when they hold a natural pair for it.
    private bool MustTakeDiscard(int player)
    {
        var team = TeamOf(player);
        return Discard is { } top && CanMeldTop(top) && (IsModern
            ? PickupPossible(_hands[player], _melds[team], _opened[team], top)
            : !_discardFrozen && _melds[team].Any(m => m.Rank == top.Card.Rank));
    }

    // The player's cards once a discard pile being taken joins the hand (the red threes in it go to the team in Classic).
    private int HandCountAfterPickup(int player) =>
        _hands[player].Count + (IsTakingDiscard ? _pickupCards.Count(c => IsModern || !c.IsRedThree) : 0);

    public bool TryDraw(int player, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        error = RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (_hasDrawn)
        {
            error = IsTakingDiscard ? TakingDiscardError : "You already drew this turn";
            return false;
        }

        _drawnCards.Acting(player);
        if (_stock.Count == 0)
        {
            if (MustTakeDiscard(player))
            {
                error = "The stock is empty: take the discard pile";
                return false;
            }

            EndRound(null, concealed: false);
            return true;
        }

        var count = Players == 2 ? 2 : 1;
        var turnCardBefore = TurnCardDrawn;
        CanastaCard? drawn = null;
        for (var i = 0; i < count && _stock.Count > 0; i++)
        {
            drawn = DrawFromStock(player);
        }

        _hasDrawn = true;
        ResetTurnMeldState(player);
        LastAction = new CanastaAction(player,
            TurnCardDrawn && !turnCardBefore ? CanastaActionKind.DrewTurnCard : CanastaActionKind.Drew, count);
        Actions++;
        if (IsModern && _stock.Count == 0 && drawn is not null && IsThree(drawn))
        {
            EndRound(null, concealed: false);
        }

        return true;
    }

    public bool TryPlayRedThree(int player, CanastaCard card, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        if (IsTakingDiscard)
        {
            error = TakingDiscardError;
            return false;
        }

        if (!IsThree(card) || !_hands[player].Contains(card))
        {
            error = "Choose a red three from your hand";
            return false;
        }

        PlayRedThree(player, card);
        return true;
    }

    public bool TryPlayRedThrees(int player, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        if (IsTakingDiscard)
        {
            error = TakingDiscardError;
            return false;
        }

        if (!_hands[player].Any(IsThree))
        {
            error = "Choose a red three from your hand";
            return false;
        }

        while (Phase == CanastaPhase.Playing && _hands[player].FirstOrDefault(IsThree) is { } card)
        {
            PlayRedThree(player, card);
        }

        return true;
    }

    private void PlayRedThree(int player, CanastaCard card)
    {
        _drawnCards.Acting(player);
        _hands[player].Remove(card);
        _redThrees[TeamOf(player)].Add(card);
        CanastaCard? replacement = null;
        if (_stock.Count > 0)
        {
            replacement = DrawFromStock(player);
        }

        LastAction = new CanastaAction(player, CanastaActionKind.PlayedRedThree, 1, card);
        Actions++;
        if (IsModern && _stock.Count == 0 && replacement is not null && IsThree(replacement))
        {
            EndRound(null, concealed: false);
        }
    }

    /// <summary>
    /// Starts taking the discard pile: its top card goes into the player's hand and the rest waits face down until the
    /// top card is melded (see <see cref="RevealPickup"/>) or the player undoes (<see cref="TryUndoTakingDiscard"/>).
    /// </summary>
    public bool TryTakeDiscard(int player, out string? error)
    {
        error = TurnError(player) ?? RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (_hasDrawn)
        {
            error = IsTakingDiscard ? "You are already taking the discard pile" : "You already drew this turn";
            return false;
        }

        if (Discard is not { } top)
        {
            error = "The discard pile is empty";
            return false;
        }

        if (!CanMeldTop(top))
        {
            error = "The top card of the discard pile cannot be melded";
            return false;
        }

        _drawnCards.Acting(player);
        var team = TeamOf(player);
        _pickupUndoHand.AddRange(_hands[player]);
        _pickupUndoMelds.AddRange(_melds[team].Select(m => new CanastaMeld(m.Rank, [.. m.Cards])));
        _pickupUndoOpened = _opened[team];
        _pickupUndoFrozen = _discardFrozen;
        _pickupNeedsPair = IsModern || _discardFrozen || !_opened[team];
        _pickupTop = top;
        _discardPile.RemoveAt(_discardPile.Count - 1);
        _pickupCards.AddRange(_discardPile);
        _discardPile.Clear();
        _hands[player].Add(top);
        _drawnCards.Add(player, top);
        _hasDrawn = true;
        _tookDiscardThisTurn = true;
        LastAction = new CanastaAction(player, CanastaActionKind.TakingDiscard, _pickupCards.Count + 1, top);
        Actions++;
        return true;
    }

    /// <summary>
    /// Gives up taking the discard pile: the player's hand, the team's melds and whether it has opened, and the pile are
    /// put back as they were before it was taken, and the player draws again.
    /// </summary>
    public bool TryUndoTakingDiscard(int player, out string? error)
    {
        error = TurnError(player);
        if (error is null && _pickupTop is null)
        {
            error = "You are not taking the discard pile";
        }

        if (error is not null)
        {
            return false;
        }

        var team = TeamOf(player);
        _hands[player].Clear();
        _hands[player].AddRange(_pickupUndoHand);
        _melds[team].Clear();
        _melds[team].AddRange(_pickupUndoMelds);
        _opened[team] = _pickupUndoOpened;
        _discardPile.AddRange(_pickupCards);
        _discardPile.Add(_pickupTop!);
        _discardFrozen = _pickupUndoFrozen;
        _hasDrawn = false;
        _meldedThisTurn[player] = false;
        _meldedSinceDrawing = false;
        _tookDiscardThisTurn = false;
        ClearPickup();
        LastAction = new CanastaAction(player, CanastaActionKind.UndidTakingDiscard);
        Actions++;
        return true;
    }

    // Once the top card is melded and the team has opened: the rest of the pile joins the hand (in Classic, its red
    // threes go to the team).
    private void RevealPickup(int player, int team)
    {
        var taken = _pickupCards.ToArray();
        foreach (var card in taken)
        {
            if (!IsModern && card.IsRedThree)
            {
                _redThrees[team].Add(card);
            }
            else
            {
                _hands[player].Add(card);
                _drawnCards.Add(player, card);
            }
        }

        ClearPickup();
        _discardFrozen = false;
        LastAction = new CanastaAction(player, CanastaActionKind.TookDiscard, taken.Length + 1);
        Actions++;
    }

    private void ClearPickup()
    {
        _pickupTop = null;
        _pickupCards.Clear();
        _pickupUndoHand.Clear();
        _pickupUndoMelds.Clear();
    }

    // A meld with the top card of the discard pile being taken: in Modern American only once the team has opened with
    // cards from the hand; with a natural pair of its rank from the hand when the pile was frozen, when the team had not
    // opened, and always in Modern American.
    private string? TakingDiscardMeldError(int player, int team, IEnumerable<IReadOnlyCollection<CanastaCard>> groups)
    {
        if (_pickupTop is not { } top || !_hands[player].Contains(top)
            || groups.FirstOrDefault(group => group.Contains(top)) is not { } withTop)
        {
            return null;
        }

        if (IsModern && !_opened[team])
        {
            return "Open with cards from your hand before melding the top card of the discard pile";
        }

        return _pickupNeedsPair && withTop.Count(card => card != top && !IsWild(card)) < 2
            ? "Meld the top card of the discard pile with a natural pair of its rank from your hand"
            : null;
    }

    public bool TryAskToGoOut(int player, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        error = RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (Players != 4 || !_hasDrawn || IsTakingDiscard)
        {
            error = "You cannot ask to go out now";
            return false;
        }

        if (IsModern ? _goOutAskedThisHand : _goOutAskedThisTurn)
        {
            error = IsModern ? "You already asked your partner this hand" : "You already asked your partner this turn";
            return false;
        }

        if (_meldedSinceDrawing || !CanGoOutThisTurn(player))
        {
            error = "You cannot ask to go out now";
            return false;
        }

        _goOutAskedThisTurn = true;
        _goOutAskedThisHand = true;
        GoOutRequest = new CanastaGoOutRequest(player, (player + 2) % Players);
        LastAction = new CanastaAction(player, CanastaActionKind.AskedToGoOut);
        Actions++;
        return true;
    }

    public bool TryAnswerGoOut(int player, bool approve, out string? error)
    {
        error = Phase == CanastaPhase.GameOver ? "The game is over"
            : Phase != CanastaPhase.Playing ? "The round is over"
            : GoOutRequest?.Partner != player ? "No partner request is waiting for your answer"
            : null;
        if (error is not null)
        {
            return false;
        }

        GoOutRequest = null;
        _goOutApprovedThisTurn = approve;
        LastAction = new CanastaAction(player,
            approve ? CanastaActionKind.ApprovedGoOut : CanastaActionKind.DeclinedGoOut);
        Actions++;
        return true;
    }

    public bool TryMeld(int player, int rank, IReadOnlyList<CanastaCard> cards, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        error = RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (IsModern)
        {
            return TryMeldModern(player, cards, null, rank, out error);
        }

        if (!_hasDrawn)
        {
            error = "Draw a card before melding";
            return false;
        }

        if (rank is < 3 or > Card.Ace || cards.Count == 0 || cards.Distinct().Count() != cards.Count
            || !cards.All(_hands[player].Contains))
        {
            error = "Choose cards from your hand for a valid meld";
            return false;
        }

        var team = TeamOf(player);
        if (rank == 3)
        {
            if (cards.Count is < 3 or > 4 || cards.Any(c => !c.IsBlackThree)
                || _hands[player].Except(cards).Any() || IsTakingDiscard)
            {
                error = "Black threes can only be melded when going out";
                return false;
            }

            if (_melds[team].Count(m => m.Cards.Count >= 7) < CanastasNeeded)
            {
                error = "You need a canasta before going out";
                return false;
            }

            if (!HasGoOutPermission(player, out error))
            {
                return false;
            }

            _melds[team].Add(new CanastaMeld(rank, [.. cards]));
        }
        else
        {
            var meld = _melds[team].FirstOrDefault(m => m.Rank == rank);
            error = MeldError(rank, cards, meld);
            if (error is not null)
            {
                return false;
            }

            error = TakingDiscardMeldError(player, team, [cards]);
            if (error is not null)
            {
                return false;
            }

            var initialPoints = cards.Sum(CardValue);
            var handCount = HandCountAfterPickup(player);
            var completesHand = cards.Count == handCount;
            var canGoOutAfterMeld = completesHand
                && _melds[team].Count(m => m.Cards.Count >= 7) + (meld is null
                    ? (cards.Count >= 7 ? 1 : 0)
                    : (meld.Cards.Count + cards.Count >= 7 && meld.Cards.Count < 7 ? 1 : 0)) >= CanastasNeeded;
            if (completesHand && !canGoOutAfterMeld)
            {
                error = "You need a canasta before going out";
                return false;
            }

            if (completesHand && !HasGoOutPermission(player, out error))
            {
                return false;
            }

            if (handCount - cards.Count == 1 && !CanDiscardLast(player, canastasAfter: CanastasAfter(team, meld, cards.Count)))
            {
                error = "You cannot meld down to one card unless you can go out";
                return false;
            }

            var opens = _opened[team] || initialPoints >= InitialMeldRequirement(_scores[team]) || canGoOutAfterMeld;
            if (!opens)
            {
                error = "Your first meld does not meet the minimum points";
                return false;
            }

            if (meld is null)
            {
                _melds[team].Add(new CanastaMeld(rank, [.. cards]));
            }
            else
            {
                meld.Cards.AddRange(cards);
            }
        }

        CompleteMeld(player, team, cards);
        return true;
    }

    /// <summary>
    /// Melds cards of one or more ranks. <paramref name="wildRanks"/> gives, for each wild card in
    /// <paramref name="cards"/> in order, the rank of the meld it joins; in Modern American it may be left out for a
    /// wild-card meld.
    /// </summary>
    public bool TryMeldMultiple(int player, IReadOnlyList<CanastaCard> cards, IReadOnlyList<int>? wildRanks, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        error = RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (IsModern)
        {
            return TryMeldModern(player, cards, wildRanks, null, out error);
        }

        if (!_hasDrawn)
        {
            error = "Draw a card before melding";
            return false;
        }

        var wilds = cards.Where(IsWild).ToArray();
        wildRanks ??= [];
        if (cards.Count == 0 || cards.Distinct().Count() != cards.Count || !cards.All(_hands[player].Contains)
            || wildRanks.Count != wilds.Length || wildRanks.Any(rank => rank is < 4 or > Card.Ace))
        {
            error = "Choose cards from your hand for a valid meld";
            return false;
        }

        var team = TeamOf(player);
        var groups = cards.Where(card => !IsWild(card)).GroupBy(card => card.Card.Rank)
            .ToDictionary(group => group.Key, group => group.ToList());
        for (var i = 0; i < wilds.Length; i++)
        {
            if (!groups.TryGetValue(wildRanks[i], out var group))
            {
                group = [];
                groups.Add(wildRanks[i], group);
            }
            group.Add(wilds[i]);
        }

        var handCount = HandCountAfterPickup(player);
        var completesHand = cards.Count == handCount;
        foreach (var (rank, group) in groups)
        {
            if (rank == 3)
            {
                if (group.Count is < 3 or > 4 || group.Any(card => !card.IsBlackThree) || !completesHand)
                {
                    error = "Black threes can only be melded when going out";
                    return false;
                }
            }
            else
            {
                var existing = _melds[team].FirstOrDefault(meld => meld.Rank == rank);
                error = MeldError(rank, group, existing);
                if (error is not null)
                {
                    return false;
                }
            }
        }

        error = TakingDiscardMeldError(player, team, groups.Values);
        if (error is not null)
        {
            return false;
        }

        var canastas = _melds[team].Count(meld => meld.Cards.Count >= 7);
        foreach (var (rank, group) in groups.Where(group => group.Key != 3))
        {
            var existing = _melds[team].FirstOrDefault(meld => meld.Rank == rank);
            if ((existing?.Cards.Count ?? 0) < 7 && (existing?.Cards.Count ?? 0) + group.Count >= 7)
            {
                canastas++;
            }
        }

        var canGoOut = completesHand && canastas >= CanastasNeeded;
        if (completesHand && !canGoOut)
        {
            error = "You need a canasta before going out";
            return false;
        }
        if (completesHand && !HasGoOutPermission(player, out error))
        {
            return false;
        }
        if (handCount - cards.Count == 1 && !CanDiscardLast(player, canastas))
        {
            error = "You cannot meld down to one card unless you can go out";
            return false;
        }
        var opens = _opened[team] || cards.Sum(CardValue) >= InitialMeldRequirement(_scores[team]) || canGoOut;
        if (!opens)
        {
            error = "Your first meld does not meet the minimum points";
            return false;
        }

        foreach (var (rank, group) in groups)
        {
            var meld = _melds[team].FirstOrDefault(existing => existing.Rank == rank);
            if (meld is null)
            {
                _melds[team].Add(new CanastaMeld(rank, group));
            }
            else
            {
                meld.Cards.AddRange(group);
            }
        }
        CompleteMeld(player, team, cards);
        return true;
    }

    private bool IsConcealed(int player) =>
        !IsModern && !_hadMeldedAtTurnStart[player] && _meldedThisTurn[player] && !_tookDiscardThisTurn;

    private int CanastasAfter(int team, CanastaMeld? meld, int added) =>
        _melds[team].Count(m => m.Cards.Count >= 7)
        + ((meld?.Cards.Count ?? 0) < 7 && (meld?.Cards.Count ?? 0) + added >= 7 ? 1 : 0);

    private bool CanDiscardLast(int player, int canastasAfter) =>
        canastasAfter >= CanastasNeeded && (!_goOutAskedThisTurn || _goOutApprovedThisTurn);

    private static string? MeldError(int rank, IReadOnlyList<CanastaCard> cards, CanastaMeld? meld)
    {
        var naturalCards = cards.Where(card => !IsWild(card)).ToArray();
        var wildCount = cards.Count - naturalCards.Length;
        return rank is < 4 or > Card.Ace || naturalCards.Any(card => card.Card.Rank != rank) || wildCount > 3
            || naturalCards.Length + (meld?.Cards.Count ?? 0) < 2
            || meld is null && cards.Count < 3
            || (meld?.Cards.Count(IsWild) ?? 0) + wildCount > 3
            ? "A meld needs at least two matching cards and no more than three wild cards"
            : null;
    }

    // Takes the melded cards from the hand; every meld is legal on its own, so the team has opened. The pile being taken
    // joins the hand once its top card is melded.
    private void CompleteMeld(int player, int team, IReadOnlyList<CanastaCard> cards)
    {
        _meldedSinceDrawing |= _pickupTop is not { } pickupTop || !cards.Contains(pickupTop);
        foreach (var card in cards)
        {
            _hands[player].Remove(card);
        }

        _opened[team] = true;
        _meldedThisTurn[player] = true;
        LastAction = new CanastaAction(player, CanastaActionKind.Melded, cards.Count);
        Actions++;
        if (_pickupTop is { } top && !_hands[player].Contains(top))
        {
            RevealPickup(player, team);
        }

        if (_hands[player].Count == 0 && _melds[team].Count(m => m.Cards.Count >= 7) >= CanastasNeeded)
        {
            EndRound(player, IsConcealed(player));
        }
    }

    public bool TryDiscard(int player, CanastaCard card, out string? error)
    {
        error = TurnError(player);
        if (error is not null)
        {
            return false;
        }

        error = RedThreeError(player);
        if (error is not null)
        {
            return false;
        }

        if (!_hasDrawn)
        {
            error = "Draw before discarding";
            return false;
        }

        if (IsTakingDiscard)
        {
            error = TakingDiscardError;
            return false;
        }

        if (_goOutApprovedThisTurn && _hands[player].Count > 1 && CanGoOutThisTurn(player))
        {
            error = "Your partner said yes, so go out this turn";
            return false;
        }

        if (IsModern && _hands[player].Contains(card))
        {
            error = ModernDiscardError(player, card);
            if (error is not null)
            {
                return false;
            }
        }

        if (_hands[player].Count == 1
            && _melds[TeamOf(player)].Count(m => m.Cards.Count >= 7) < CanastasNeeded)
        {
            error = IsModern ? "You need two canastas before going out" : "You need a canasta before going out";
            return false;
        }

        if (_hands[player].Count == 1 && !HasGoOutPermission(player, out error))
        {
            return false;
        }

        if (!_hands[player].Remove(card))
        {
            error = "You do not have that card";
            return false;
        }

        _discardPile.Add(card);
        _discardFrozen |= IsWild(card);
        LastAction = new CanastaAction(player, CanastaActionKind.Discarded, 1, card);
        Actions++;
        if (_hands[player].Count == 0 && _melds[TeamOf(player)].Count(m => m.Cards.Count >= 7) >= CanastasNeeded)
        {
            EndRound(player, IsConcealed(player));
            return true;
        }

        NextTurn();
        return true;
    }

    public bool TryNextRound(int round, out string? error)
    {
        error = Phase == CanastaPhase.GameOver ? "The game is over"
            : Phase != CanastaPhase.RoundOver ? "The round is still in progress"
            : round != RoundNumber ? "The next round cannot start yet"
            : null;
        if (error is not null)
        {
            return false;
        }

        Dealer = (Dealer + 1) % Players;
        StartRound();
        return true;
    }

    public static int InitialMeldRequirement(int score) =>
        score < 0 ? 15 : score < 1500 ? 50 : score < 3000 ? 90 : 120;

    public static int CardValue(CanastaCard card) => card.IsJoker ? 50
        : card.Card.Rank is 2 or Card.Ace ? 20
        : card.Card.Rank is >= 8 and <= 13 ? 10
        : 5;

    private int CanastasNeeded => IsModern || Players == 2 ? 2 : 1;

    private string? TurnError(int player) => Phase == CanastaPhase.GameOver ? "The game is over"
        : Phase != CanastaPhase.Playing ? "The round is over"
        : player < 0 || player >= Players ? "Unknown player"
        : player != Turn ? "It is not your turn"
        : GoOutRequest?.Player == player ? "Wait for your partner's answer"
        : null;

    private static bool IsWild(CanastaCard card) => card.IsJoker || card.Card.Rank == 2;

    private bool HasRedThree(int player) => _hands[player].Count(IsThree) > KeepableThrees(player);

    private string? RedThreeError(int player) =>
        HasRedThree(player) ? "Play your red threes before continuing" : null;

    private bool HasGoOutPermission(int player, out string? error)
    {
        error = !_goOutAskedThisTurn || _goOutApprovedThisTurn ? null : "Your partner did not approve going out";
        return error is null;
    }

    private void StartRound()
    {
        RoundNumber++;
        Phase = CanastaPhase.Playing;
        Array.Clear(_opened);
        foreach (var threes in _redThrees)
        {
            threes.Clear();
        }
        Array.Clear(_meldedThisTurn);
        Array.Clear(_hadMeldedAtTurnStart);
        Array.ForEach(_hands, hand => hand.Clear());
        _drawnCards.Clear();
        Array.ForEach(_melds, melds => melds.Clear());
        _discardPile.Clear();
        _stock.Clear();
        _winners.Clear();
        ClearPickup();
        _hasDrawn = false;
        _discardFrozen = false;
        _goOutAskedThisTurn = false;
        _goOutAskedThisHand = false;
        _goOutApprovedThisTurn = false;
        _meldedSinceDrawing = false;
        _special = null;
        TurnCardDrawn = false;
        GoOutRequest = null;
        LastAction = null;
        LastResult = null;

        var deck = CanastaCard.Deck().ToArray();
        _shuffle(deck);
        var handSize = IsModern ? 13 : Players == 2 ? 15 : 11;
        var first = (Dealer + 1) % Players;
        for (var card = 0; card < handSize; card++)
        {
            for (var offset = 0; offset < Players; offset++)
            {
                var player = (first + offset) % Players;
                _hands[player].Add(deck[^1]);
                Array.Resize(ref deck, deck.Length - 1);
            }
        }

        _stock.AddRange(deck);

        while (!IsModern && _stock.Count > 0)
        {
            var card = _stock[^1];
            _stock.RemoveAt(_stock.Count - 1);
            _discardPile.Add(card);
            if (IsWild(card) || card.IsRedThree)
            {
                _discardFrozen = true;
                continue;
            }

            break;
        }

        Turn = first;
        _hadMeldedAtTurnStart[Turn] = _melds[TeamOf(Turn)].Count > 0;
    }

    private void ResetTurnMeldState(int player)
    {
        _meldedThisTurn[player] = false;
        _hadMeldedAtTurnStart[player] = _melds[TeamOf(player)].Count > 0;
        _tookDiscardThisTurn = false;
        _goOutAskedThisTurn = false;
        _goOutApprovedThisTurn = false;
        _meldedSinceDrawing = false;
        GoOutRequest = null;
    }

    private void NextTurn()
    {
        Turn = (Turn + 1) % Players;
        _hasDrawn = false;
        ResetTurnMeldState(Turn);
    }

    private int[] ClassicPoints(int? outPlayer, bool concealed)
    {
        var points = new int[2];
        for (var team = 0; team < 2; team++)
        {
            points[team] += _melds[team].SelectMany(m => m.Cards).Sum(CardValue);
            points[team] += _melds[team].Sum(m => m.Cards.Count >= 7
                ? m.Cards.Any(IsWild) ? 300 : 500
                : 0);
            points[team] += _redThrees[team].Count * (_opened[team] ? 100 : -100);
            if (_redThrees[team].Count == 4)
            {
                points[team] += _opened[team] ? 400 : -400;
            }
        }

        foreach (var player in Enumerable.Range(0, Players))
        {
            var team = TeamOf(player);
            points[team] -= _hands[player].Sum(CardValue);
        }

        if (outPlayer is { } winner)
        {
            points[TeamOf(winner)] += concealed ? 200 : 100;
        }

        return points;
    }

    private void EndRound(int? outPlayer, bool concealed)
    {
        var points = IsModern ? ModernPoints(outPlayer) : ClassicPoints(outPlayer, concealed);

        for (var team = 0; team < 2; team++)
        {
            _scores[team] += points[team];
        }

        LastResult = new CanastaRoundResult(
            RoundNumber,
            outPlayer,
            concealed,
            points,
            [.. _scores],
            [.. Enumerable.Range(0, Players).Select(player => _hands[player].Count)],
            _special?.ToString());
        Actions++;
        if (_scores.Max() >= Rules.Target)
        {
            var top = _scores.Max();
            if (_scores[0] != _scores[1])
            {
                var team = _scores[0] == top ? 0 : 1;
                _winners.AddRange(Enumerable.Range(0, Players).Where(p => TeamOf(p) == team));
                Phase = CanastaPhase.GameOver;
                return;
            }
        }

        Phase = CanastaPhase.RoundOver;
    }
}
