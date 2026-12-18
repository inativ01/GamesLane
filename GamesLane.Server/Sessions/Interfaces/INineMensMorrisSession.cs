using System.Diagnostics.CodeAnalysis;

namespace GamesLane.Server.Sessions;

public interface INineMensMorrisSession : IRoundBasedSession
{
    bool TryPlace(string userKey, int seat, int point, [NotNullWhen(false)] out string? error);
    bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error);
    bool TryRemove(string userKey, int seat, int point, [NotNullWhen(false)] out string? error);
}
