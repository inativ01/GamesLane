using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Rummy game for 2 to 4 seats in Tile style or 2 to 6 in Classic, who play in seat order. The next round starts with
/// <see cref="IRoundBasedSession.TryNextRound"/>. Cards are short text such as "7♥#2" or "JOKER#1" (a card and its copy).
/// </summary>
public interface IRummySession : IRoundBasedSession
{
    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, moves <paramref name="card"/> on its turn
    /// (from its hand or the table) to the set at index <paramref name="target"/> on the table, to a new set (-1), or
    /// back to its hand (-2).
    /// </summary>
    bool TryMoveCard(string userKey, int seat, string? card, int target, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> undoes its last change this turn.</summary>
    bool TryUndo(string userKey, int seat, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> puts the table and its hand back as they were when its turn started.</summary>
    bool TryReset(string userKey, int seat, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> draws a card: in Tile style with no changes, ending its turn (or passes when the deck is
    /// empty); in Classic from the deck or (<paramref name="fromDiscard"/>) the discard pile's top card.
    /// </summary>
    bool TryDraw(string userKey, int seat, bool fromDiscard, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> discards <paramref name="card"/> (Classic), ending its turn.</summary>
    bool TryDiscard(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> ends its turn with the table as it changed it.</summary>
    bool TryEndTurn(string userKey, int seat, [NotNullWhen(false)] out string? error);
}
