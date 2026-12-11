namespace GamesLane.Server.Games.WolfAndSheep;

public interface IWolfAndSheepGame
{
    IReadOnlyList<WolfSheepPiece> Board { get; }
    WolfSheepSide CurrentTurn { get; }
    WolfSheepSide? Winner { get; }
    bool IsOver { get; }

    bool TryMove(WolfSheepSide side, int fromRow, int fromColumn, int toRow, int toColumn, out string? error);
}
