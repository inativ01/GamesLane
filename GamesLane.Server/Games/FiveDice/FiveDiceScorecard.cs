namespace GamesLane.Server.Games.FiveDice;

/// <summary>
/// One player's scorecard: the points scored in each box (null while open), and the FiveDice bonuses. The upper section
/// earns a bonus of 35 when its boxes add up to 63 or more; each extra FiveDice scored while the FiveDice box holds 50 earns
/// 100.
/// </summary>
public class FiveDiceScorecard
{
    /// <summary>The upper section total needed for the bonus.</summary>
    public const int UpperBonusThreshold = 63;

    /// <summary>The upper section bonus.</summary>
    public const int UpperBonusPoints = 35;

    /// <summary>The points of each extra FiveDice.</summary>
    public const int FiveDiceBonusPoints = 100;

    private readonly int?[] _scores = new int?[FiveDiceScoring.Categories];
    private int _fiveDiceBonuses;

    /// <summary>
    /// The points scored in <paramref name="category"/>, or null while it is open.
    /// </summary>
    public int? this[FiveDiceCategory category] => _scores[(int)category];

    /// <summary>
    /// The points of every box, in <see cref="FiveDiceCategory"/> order (null while open).
    /// </summary>
    public IReadOnlyList<int?> Scores => _scores;

    /// <summary>
    /// The number of extra FiveDices that earned a bonus.
    /// </summary>
    public int FiveDiceBonuses => _fiveDiceBonuses;

    /// <summary>
    /// The points of the upper section's boxes (Ones to Sixes).
    /// </summary>
    public int UpperTotal => Total(true);

    /// <summary>
    /// The upper section bonus: 35 once the upper section adds up to 63 or more, otherwise 0.
    /// </summary>
    public int UpperBonus => UpperTotal >= UpperBonusThreshold ? UpperBonusPoints : 0;

    /// <summary>
    /// The points of the lower section's boxes.
    /// </summary>
    public int LowerTotal => Total(false);

    /// <summary>
    /// The points of the FiveDice bonuses.
    /// </summary>
    public int FiveDiceBonus => _fiveDiceBonuses * FiveDiceBonusPoints;

    /// <summary>
    /// All the points: both sections, the upper section bonus and the FiveDice bonuses.
    /// </summary>
    public int GrandTotal => UpperTotal + UpperBonus + LowerTotal + FiveDiceBonus;

    /// <summary>
    /// Whether every box is filled.
    /// </summary>
    public bool IsComplete => _scores.All(s => s is not null);

    /// <summary>
    /// Fills <paramref name="category"/> with <paramref name="points"/>, plus a FiveDice bonus if <paramref name="bonus"/>.
    /// </summary>
    internal void Fill(FiveDiceCategory category, int points, bool bonus)
    {
        _scores[(int)category] = points;
        if (bonus)
        {
            _fiveDiceBonuses++;
        }
    }

    private int Total(bool upper) =>
        Enum.GetValues<FiveDiceCategory>().Where(c => FiveDiceScoring.IsUpper(c) == upper).Sum(c => _scores[(int)c] ?? 0);
}
