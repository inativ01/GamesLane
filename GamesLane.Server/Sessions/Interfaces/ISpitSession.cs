using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Spit / Speed game for 2 seats, who play at the same time. Cards are short text such as "10♥" or "A♠"; centre piles
/// are 0 (left) and 1 (right), stock piles 0 to 4.
/// </summary>
public interface ISpitSession : IGameSession
{
    /// <summary>
    /// During a countdown, when the cards turn up (see <see cref="IGameSession.UpdateTimers"/>); otherwise null.
    /// </summary>
    DateTimeOffset? CountdownEndsAt { get; }

    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, calls Spit (Flip in Speed) at
    /// <paramref name="now"/>: to start the deal, or when stuck. Once both seats have called, the countdown starts.
    /// </summary>
    bool TryCall(string userKey, int seat, DateTimeOffset now, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> plays <paramref name="card"/> (in Spit from the top of a stock pile, in Speed from its hand)
    /// on centre pile <paramref name="pile"/>.
    /// </summary>
    bool TryPlay(string userKey, int seat, string? card, int pile, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// Spit: <paramref name="seat"/> moves the top card of its stock pile <paramref name="from"/> to its stock pile
    /// <paramref name="to"/> (empty, or with a card of the same rank on top).
    /// </summary>
    bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// Spit: <paramref name="seat"/> turns face up the face-down card on top of its stock pile <paramref name="pile"/>.
    /// </summary>
    bool TryTurnUp(string userKey, int seat, int pile, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// Spit, at the end of a deal: <paramref name="seat"/>, the one that chooses, takes centre pile <paramref name="pile"/>.
    /// </summary>
    bool TryTakePile(string userKey, int seat, int pile, [NotNullWhen(false)] out string? error);
}
