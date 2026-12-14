namespace GamesLane.Server.Games.Mancala;

public interface IMancalaGame
{
    IReadOnlyList<int> Bowls { get; }
    int CurrentTurn { get; }
    int? Winner { get; }
    bool IsDraw { get; }
    bool IsOver { get; }

    bool TrySow(int seat, int pit, out string? error);
}
