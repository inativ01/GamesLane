using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

public interface IWolfAndSheepSession : IRoundBasedSession
{
    bool TryMove(
        string userKey,
        int seat,
        int fromRow,
        int fromColumn,
        int toRow,
        int toColumn,
        [NotNullWhen(false)] out string? error);
}
