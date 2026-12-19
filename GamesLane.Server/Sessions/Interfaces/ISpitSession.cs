using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Spit game for 2 seats, who play at the same time. Cards are short text such as "10♥" or "A♠"; centre piles
/// are 0 (left) and 1 (right), stock piles 0 to 4.
/// </summary>
public interface ISpitSession : IGameSession
{
    /// <summary>
    /// During a countdown, when the cards turn up, or after the first tap on a centre pile, when the piles go to their
    /// players (see <see cref="IGameSession.UpdateTimers"/>); otherwise null.
    /// </summary>
    DateTimeOffset? CountdownEndsAt { get; }

    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, calls Spit at
    /// <paramref name="now"/>: to start the deal, or when stuck. Once both seats have called, the countdown starts.
    /// </summary>
    bool TryCall(string userKey, int seat, DateTimeOffset now, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> plays <paramref name="card"/> from the top of one of its stock piles on centre pile
    /// <paramref name="pile"/>.
    /// </summary>
    bool TryPlay(string userKey, int seat, string? card, int pile, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> moves the top card of its stock pile <paramref name="from"/> to its stock pile
    /// <paramref name="to"/> (empty, or with a card of the same rank on top).
    /// </summary>
    bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> turns face up the face-down card on top of its stock pile <paramref name="pile"/>.
    /// </summary>
    bool TryTurnUp(string userKey, int seat, int pile, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// At the end of a deal: <paramref name="seat"/>, the one that chooses, takes centre pile <paramref name="pile"/>; or,
    /// when both players tap a pile, <paramref name="seat"/> taps it at <paramref name="now"/> (refused when the other
    /// seat has). The countdown of <see cref="CountdownEndsAt"/> then runs until the piles go to their players.
    /// </summary>
    bool TryTakePile(string userKey, int seat, int pile, DateTimeOffset now, [NotNullWhen(false)] out string? error);
}
