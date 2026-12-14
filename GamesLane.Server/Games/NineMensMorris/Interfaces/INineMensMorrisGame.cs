namespace GamesLane.Server.Games.NineMensMorris;

public interface INineMensMorrisGame
{
    int CurrentTurn { get; }
    MorrisPhase Phase { get; }
    IReadOnlyList<int> PiecesToPlace { get; }
    IReadOnlyList<MorrisPiece> Board { get; }
    int? Winner { get; }
    bool IsDraw { get; }
    bool IsOver { get; }
    bool MustRemove { get; }
    int QuietMoves { get; }

    bool TryPlace(int seat, int point, out string? error);
    bool TryMove(int seat, int from, int to, out string? error);
    bool TryRemove(int seat, int point, out string? error);
}
