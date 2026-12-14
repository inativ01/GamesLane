using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

public interface ICanastaSession : IRoundBasedSession
{
    bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryTakeDiscard(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryUndoTakingDiscard(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryMeld(string userKey, int seat, int rank, IReadOnlyList<string>? cards, [NotNullWhen(false)] out string? error);

    bool TryMeldMultiple(string userKey, int seat, IReadOnlyList<string>? cards, IReadOnlyList<int>? wildRanks, [NotNullWhen(false)] out string? error);

    bool TryDiscard(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error);

    bool TryPlayRedThree(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error);

    bool TryPlayRedThrees(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryDeclareSpecialHand(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryAskToGoOut(string userKey, int seat, [NotNullWhen(false)] out string? error);

    bool TryAnswerGoOut(string userKey, int seat, bool approve, [NotNullWhen(false)] out string? error);
}
