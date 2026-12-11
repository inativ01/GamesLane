namespace GamesLane.Server.Games.Mancala;

public sealed class MancalaGame : IMancalaGame
{
    private const int PitCount = 6;
    private const int PlayerOneStore = PitCount;
    private const int PlayerTwoStore = PitCount * 2 + 1;
    private readonly int[] _bowls = new int[PitCount * 2 + 2];

    public MancalaGame()
    {
        for (var pit = 0; pit < PitCount; pit++)
        {
            _bowls[pit] = 4;
            _bowls[PitCount + 1 + pit] = 4;
        }
    }

    public IReadOnlyList<int> Bowls => _bowls;
    public int CurrentTurn { get; private set; }
    public int? Winner { get; private set; }
    public bool IsDraw { get; private set; }
    public bool IsOver => Winner.HasValue || IsDraw;

    public bool TrySow(int seat, int pit, out string? error)
    {
        if (IsOver)
        {
            error = "The game is over.";
            return false;
        }

        if (seat != CurrentTurn)
        {
            error = "It is not your turn.";
            return false;
        }

        if (pit is < 0 or >= PitCount)
        {
            error = "That pit is outside the board.";
            return false;
        }

        var bowl = seat == 0 ? pit : PitCount + 1 + pit;
        if (_bowls[bowl] == 0)
        {
            error = "That pit is empty.";
            return false;
        }

        var seeds = _bowls[bowl];
        _bowls[bowl] = 0;
        var index = bowl;
        while (seeds > 0)
        {
            index = (index + 1) % _bowls.Length;
            if (index == StoreFor(1 - seat))
            {
                continue;
            }

            _bowls[index]++;
            seeds--;
        }

        var ownStore = StoreFor(seat);
        if (index != ownStore && IsOwnPit(seat, index) && _bowls[index] == 1)
        {
            var opposite = PitCount * 2 - index;
            if (_bowls[opposite] > 0)
            {
                _bowls[ownStore] += _bowls[opposite] + 1;
                _bowls[opposite] = 0;
                _bowls[index] = 0;
            }
        }

        if (SideIsEmpty(seat) || SideIsEmpty(1 - seat))
        {
            Sweep();
        }
        else if (index != ownStore)
        {
            CurrentTurn = 1 - seat;
        }

        error = null;
        return true;
    }

    private bool SideIsEmpty(int seat)
    {
        var start = seat == 0 ? 0 : PitCount + 1;
        return Enumerable.Range(start, PitCount).All(pit => _bowls[pit] == 0);
    }

    private void Sweep()
    {
        for (var seat = 0; seat < 2; seat++)
        {
            var start = seat == 0 ? 0 : PitCount + 1;
            var store = StoreFor(seat);
            for (var pit = start; pit < start + PitCount; pit++)
            {
                _bowls[store] += _bowls[pit];
                _bowls[pit] = 0;
            }
        }

        if (_bowls[PlayerOneStore] == _bowls[PlayerTwoStore])
        {
            IsDraw = true;
        }
        else
        {
            Winner = _bowls[PlayerOneStore] > _bowls[PlayerTwoStore] ? 0 : 1;
        }
    }

    private static int StoreFor(int seat) => seat == 0 ? PlayerOneStore : PlayerTwoStore;

    private static bool IsOwnPit(int seat, int index) =>
        seat == 0 ? index is >= 0 and < PitCount : index is > PitCount and < PlayerTwoStore;
}
