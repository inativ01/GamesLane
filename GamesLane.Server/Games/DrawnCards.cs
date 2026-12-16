namespace GamesLane.Server.Games;

/// <summary>
/// The cards (or tiles) each player has drawn, taken or been given during play, which the pages mark with a star. They
/// stay marked until the player's first action after another player has acted (<see cref="Acting"/>), so a player sees
/// what they got through the others' turns and until they act on their own; cards that come during the player's own
/// actions are kept with the earlier ones. Cards another player's action gives them (<see cref="Give"/>) go at their
/// next action. Players are known by their number in the game.
/// </summary>
public sealed class DrawnCards<T> where T : notnull
{
    private readonly Dictionary<int, List<T>> _cards = [];

    // The players with marked cards that another player has acted since.
    private readonly HashSet<int> _othersActed = [];

    /// <summary>The cards marked for <paramref name="player"/>, in the order they came.</summary>
    public IReadOnlyList<T> Of(int player) => _cards.TryGetValue(player, out var cards) ? cards : [];

    /// <summary>
    /// The cards marked for <paramref name="player"/> that are still in <paramref name="hand"/> (each copy of identical
    /// cards counted once).
    /// </summary>
    public IReadOnlyList<T> In(int player, IEnumerable<T> hand)
    {
        var left = hand.ToList();
        return [.. Of(player).Where(left.Remove)];
    }

    /// <summary>
    /// <paramref name="player"/> acts: if another player has acted since their cards were marked, the marks go; and every
    /// other player's marks now go at that player's next action.
    /// </summary>
    public void Acting(int player)
    {
        Forget(player);
        _othersActed.UnionWith(_cards.Keys.Where(p => p != player));
    }

    /// <summary>Marks <paramref name="card"/>, which <paramref name="player"/> has just got.</summary>
    public void Add(int player, T card)
    {
        Forget(player);
        if (!_cards.TryGetValue(player, out var cards))
        {
            _cards[player] = cards = [];
        }

        cards.Add(card);
    }

    /// <summary>
    /// Marks <paramref name="cards"/>, which another player's action has given <paramref name="player"/> (a pass or an
    /// exchange): they go at <paramref name="player"/>'s next action.
    /// </summary>
    public void Give(int player, IEnumerable<T> cards)
    {
        foreach (var card in cards)
        {
            Add(player, card);
        }

        _othersActed.Add(player);
    }

    /// <summary>Unmarks one copy of <paramref name="card"/> for <paramref name="player"/> (once played, for example).</summary>
    public void Remove(int player, T card)
    {
        if (_cards.TryGetValue(player, out var cards))
        {
            cards.Remove(card);
        }
    }

    /// <summary>Unmarks every card of <paramref name="player"/> (once they play, in a game where playing ends drawing).</summary>
    public void Clear(int player)
    {
        _cards.Remove(player);
        _othersActed.Remove(player);
    }

    /// <summary>Unmarks every card, for a new deal.</summary>
    public void Clear()
    {
        _cards.Clear();
        _othersActed.Clear();
    }

    // Unmarks the player's cards if another player has acted since they were marked.
    private void Forget(int player)
    {
        if (_othersActed.Remove(player))
        {
            _cards.Remove(player);
        }
    }
}
