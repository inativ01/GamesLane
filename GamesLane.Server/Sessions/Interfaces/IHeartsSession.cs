using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Hearts game for 4 seats, who play in seat order. Cards are short text such as "10♥" or "Q♠".
/// </summary>
public interface IHeartsSession : ITrickTakingSession
{
    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold, passes <paramref name="cards"/> (3 of its
    /// cards) before the hand's play.
    /// </summary>
    bool TryPass(string userKey, int seat, IReadOnlyList<string>? cards, [NotNullWhen(false)] out string? error);

    /// <summary>
    /// <paramref name="seat"/>, which <paramref name="userKey"/> must hold and which shot the moon, chooses how it scores:
    /// 26 for every other seat (<paramref name="addToOthers"/>), or 26 off its own score.
    /// </summary>
    bool TryChooseMoon(string userKey, int seat, bool addToOthers, [NotNullWhen(false)] out string? error);
}
