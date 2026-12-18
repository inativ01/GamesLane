using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Speed game for 2 seats, who play at the same time. Cards are short text such as "10♥" or "A♠"; centre piles are 0
/// (left) and 1 (right).
/// </summary>
public interface ISpeedSession : IRoundBasedSession
{
    /// <summary>
    /// During a countdown, when the cards turn up (see <see cref="IGameSession.UpdateTimers"/>); otherwise null.
    /// </summary>
    DateTimeOffset? CountdownEndsAt { get; }

    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, calls Flip at <paramref name="now"/>: to
    /// start, or when stuck. Once both seats have called, the countdown starts.
    /// </summary>
    bool TryCall(string userKey, int seat, DateTimeOffset now, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> plays <paramref name="card"/> from its hand on centre pile <paramref name="pile"/>.
    /// </summary>
    bool TryPlay(string userKey, int seat, string? card, int pile, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/> draws a card from its draw pile into its hand (when players draw by hand, and its hand has
    /// fewer than 5 cards).
    /// </summary>
    bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error);
}
