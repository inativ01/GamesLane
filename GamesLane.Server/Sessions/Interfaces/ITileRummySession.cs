using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Tile Rummy game for 2 to 4 seats, who play in seat order. The next round starts with
/// <see cref="IRoundBasedSession.TryNextRound"/>. Tiles are short text such as "R7-1" or "J-2".
/// </summary>
public interface ITileRummySession : IRoundBasedSession
{
    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, moves <paramref name="tile"/> on its turn (from
    /// its rack or the table) to the set at index <paramref name="target"/> on the table, to a new set (-1), or back to its
    /// rack (-2).
    /// </summary>
    bool TryMoveTile(string userKey, int seat, string? tile, int target, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> undoes its last change this turn.</summary>
    bool TryUndo(string userKey, int seat, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> puts the table and its rack back as they were when its turn started.</summary>
    bool TryReset(string userKey, int seat, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/>, with no changes, draws a tile (or passes when the pool is empty).</summary>
    bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error);

    /// <summary><paramref name="seat"/> ends its turn with the table as it changed it.</summary>
    bool TryEndTurn(string userKey, int seat, [NotNullWhen(false)] out string? error);
}
