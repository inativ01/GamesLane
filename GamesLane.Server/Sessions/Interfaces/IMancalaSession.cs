using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

public interface IMancalaSession : IGameSession
{
    bool TrySow(string userKey, int seat, int pit, [NotNullWhen(false)] out string? error);
}
